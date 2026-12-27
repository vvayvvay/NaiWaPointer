import AppKit
import AVFoundation

@main
@MainActor
final class App: NSObject, NSApplicationDelegate {
    static func main() {
        let application = NSApplication.shared
        let delegate = App()
        application.delegate = delegate
        application.setActivationPolicy(.accessory)
        withExtendedLifetime(delegate) { application.run() }
    }

    private let settings = UserDefaults.standard
    private let status = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
    private let overlay = Overlay(size: 96)
    private var atlas: Atlas?
    private var player: AVAudioPlayer?
    private var currentCue: LaughCue?
    private var motion = Motion(point: .zero, now: 0)
    private var timer: Timer?
    private var monitor: Any?
    private var paused = false
    private var sessionActive = true
    private var displayAwake = true
    private var machineAwake = true
    private var now: Double { ProcessInfo.processInfo.systemUptime }
    private var width: Int { min(88, max(32, settings.integer(forKey: "width"))) }
    private var delay: Int { min(300, max(4, settings.integer(forKey: "delay"))) }

    func applicationDidFinishLaunching(_ notification: Notification) {
        settings.register(defaults: ["width": 60, "delay": 8])
        settings.register(defaults: LaughCue.defaults)
        do {
            guard let url = Bundle.main.url(forResource: "poses", withExtension: "bin") else {
                throw AtlasError.missing
            }
            atlas = try Atlas(Data(contentsOf: url, options: .mappedIfSafe))
        } catch {
            fail(error)
            return
        }
        if let url = Bundle.main.url(forResource: "laugh-full", withExtension: "wav") {
            player = try? AVAudioPlayer(contentsOf: url)
        }

        if let image = NSApp.applicationIconImage?.copy() as? NSImage {
            image.size = NSSize(width: 20, height: 20)
            status.button?.image = image
        } else {
            status.button?.title = "蛙"
        }
        status.button?.toolTip = "奶蛙跟班 · NaiWaPointer"
        let center = NSWorkspace.shared.notificationCenter
        let events = [NSWorkspace.sessionDidResignActiveNotification, NSWorkspace.sessionDidBecomeActiveNotification,
                      NSWorkspace.screensDidSleepNotification, NSWorkspace.screensDidWakeNotification,
                      NSWorkspace.willSleepNotification, NSWorkspace.didWakeNotification]
        for name in events {
            center.addObserver(self, selector: #selector(workspaceChanged(_:)), name: name, object: nil)
        }
        refresh()
    }

    func applicationWillTerminate(_ notification: Notification) {
        NSWorkspace.shared.notificationCenter.removeObserver(self)
        stop()
        NSStatusBar.system.removeStatusItem(status)
    }

    private func fail(_ error: Error) {
        stop()
        let alert = NSAlert(error: error)
        alert.messageText = "无法显示奶蛙跟班"
        alert.informativeText = error.localizedDescription
        alert.runModal()
        NSApp.terminate(nil)
    }

    @objc private func workspaceChanged(_ note: Notification) {
        switch note.name {
        case NSWorkspace.sessionDidResignActiveNotification: sessionActive = false
        case NSWorkspace.sessionDidBecomeActiveNotification: sessionActive = true
        case NSWorkspace.screensDidSleepNotification: displayAwake = false
        case NSWorkspace.screensDidWakeNotification: displayAwake = true
        case NSWorkspace.willSleepNotification: machineAwake = false
        case NSWorkspace.didWakeNotification: machineAwake = true
        default: return
        }
        refresh()
    }

    private func stop() {
        timer?.invalidate()
        timer = nil
        if let token = monitor { NSEvent.removeMonitor(token) }
        monitor = nil
        overlay.orderOut(nil)
        player?.stop()
        currentCue = nil
    }

    private func refresh() {
        stop()
        if !paused && sessionActive && displayAwake && machineAwake {
            motion = Motion(point: NSEvent.mouseLocation, now: now, delay: Double(delay))
            let mask: NSEvent.EventTypeMask = [.leftMouseDown, .leftMouseUp, .rightMouseDown, .rightMouseUp,
                                                .otherMouseDown, .otherMouseUp, .scrollWheel]
            monitor = NSEvent.addGlobalMonitorForEvents(matching: mask) { [weak self] event in
                self?.receive(event)
            }
            let clock = Timer(timeInterval: 1.0 / 60, target: self, selector: #selector(tick(_:)),
                              userInfo: nil, repeats: true)
            timer = clock
            RunLoop.main.add(clock, forMode: .common)
        }
        updateMenu()
    }

    private func receive(_ event: NSEvent) {
        guard timer != nil else { return }
        let time = now
        if event.type == .scrollWheel {
            let delta = event.scrollingDeltaY == 0 ? event.scrollingDeltaX : event.scrollingDeltaY
            motion.scroll(Double(delta), now: time)
        } else {
            let down = event.type == .leftMouseDown || event.type == .rightMouseDown || event.type == .otherMouseDown
            var point = NSEvent.mouseLocation
            // Quartz reports the event position relative to the main display's
            // top left. Keep the actual button-down point even on fast clicks.
            if let location = event.cgEvent?.location, let primary = NSScreen.screens.first {
                point = CGPoint(x: location.x, y: primary.frame.maxY - location.y)
            }
            motion.button(event.buttonNumber, down: down, point: point, now: time)
        }
    }

    @objc private func tick(_ sender: Timer) {
        guard let atlas = atlas else { return }
        let time = now
        let point = NSEvent.mouseLocation
        // The global monitor excludes this app's own menu. Reconcile button
        // state to avoid sticking on a held pose if a release is missed.
        let buttons = NSEvent.pressedMouseButtons
        for index in 0...2 {
            motion.button(index, down: buttons & (1 << index) != 0, point: point, now: time)
        }
        let pose = motion.frame(at: point, now: time)
        let anchor = pose.action == .kungfu ? motion.press : point
        do {
            try overlay.show(pose, at: anchor, width: CGFloat(width), atlas: atlas)
            syncAudio(pose)
        } catch {
            fail(error)
        }
    }

    private func syncAudio(_ pose: Pose) {
        guard let player = player else { return }
        let desired = pose.cue.flatMap { $0.isEnabled(in: settings) ? $0 : nil }
        guard currentCue != desired else { return }
        player.stop()
        currentCue = desired
        if desired != nil {
            player.currentTime = pose.phase * player.duration
            player.play()
        }
    }

    private func updateMenu() {
        let menu = NSMenu()
        menu.autoenablesItems = false
        func add(_ title: String, _ selector: Selector?) -> NSMenuItem {
            let item = menu.addItem(withTitle: title, action: selector, keyEquivalent: "")
            item.target = self
            return item
        }
        func choices(_ title: String, values: [Int], selected: Int, unit: String, key: String) {
            let sub = NSMenu()
            for value in values {
                let item = sub.addItem(withTitle: "\(value) \(unit)", action: #selector(selectValue(_:)), keyEquivalent: "")
                item.target = self
                item.tag = value
                item.representedObject = key
                item.state = value == selected ? .on : .off
            }
            add("\(title) · \(selected) \(unit)", nil).submenu = sub
        }
        add("奶蛙跟班", nil).isEnabled = false
        if !paused && monitor == nil && timer != nil {
            add("滚轮监听暂不可用", nil).isEnabled = false
        }
        menu.addItem(.separator())
        _ = add(paused ? "继续" : "暂停", #selector(togglePause))
        choices("奶蛙大小", values: Array(stride(from: 32, through: 88, by: 4)), selected: width, unit: "pt", key: "width")
        choices("开始待机", values: [4, 8, 18, 30, 60, 120, 300], selected: delay, unit: "秒", key: "delay")
        menu.addItem(.separator())
        for (title, source) in [("待机笑声", LaughCue.Source.standby), ("滚轮笑声", LaughCue.Source.wheel)] {
            let item = add(title, #selector(toggleSound(_:)))
            item.representedObject = source.rawValue
            item.isEnabled = player != nil
            item.state = player != nil && settings.bool(forKey: source.rawValue) ? .on : .off
        }
        if player == nil { add("未载入笑声音频", nil).isEnabled = false }
        menu.addItem(.separator())
        add("退出奶蛙跟班", #selector(quit)).keyEquivalent = "q"
        status.menu = menu
    }

    @objc private func selectValue(_ item: NSMenuItem) {
        guard let key = item.representedObject as? String else { return }
        settings.set(item.tag, forKey: key)
        refresh()
    }

    @objc private func toggleSound(_ item: NSMenuItem) {
        guard let key = item.representedObject as? String else { return }
        settings.set(!settings.bool(forKey: key), forKey: key)
        updateMenu()
    }

    @objc private func togglePause() { paused.toggle(); refresh() }
    @objc private func quit() { NSApp.terminate(nil) }
}
