import Foundation
import AVFoundation
import ImageIO

func check(_ condition: Bool, _ message: String, line: UInt = #line) {
    if !condition { fatalError("Test failure at line \(line): \(message)") }
}

func expect(_ pose: Pose, _ action: Action, _ phase: Double? = nil, line: UInt = #line) {
    check(pose.action == action, "expected \(action), got \(pose.action)", line: line)
    if let phase = phase { check(abs(pose.phase - phase) < 1e-7, "phase \(pose.phase)", line: line) }
    if action != .laugh && action != .laughDown { check(pose.cue == nil, "unexpected audio", line: line) }
}

func testSoundPreferences() {
    let suite = "NaiWaPointer.Tests.\(UUID().uuidString)"
    let settings = UserDefaults(suiteName: suite)!
    defer { settings.removePersistentDomain(forName: suite) }
    let standby = LaughCue(source: .standby, start: 0)
    let wheel = LaughCue(source: .wheel, start: 0)
    settings.register(defaults: LaughCue.defaults)
    check(standby.isEnabled(in: settings) && wheel.isEnabled(in: settings), "both laughs enabled by default")
    settings.set(false, forKey: "standbySound")
    settings.register(defaults: LaughCue.defaults)
    check(!standby.isEnabled(in: settings) && wheel.isEnabled(in: settings), "preserve muted standby")
    settings.set(false, forKey: "wheelSound")
    settings.register(defaults: LaughCue.defaults)
    check(!standby.isEnabled(in: settings) && !wheel.isEnabled(in: settings), "preserve both mute settings")
}

func testIdle() {
    for intro in [Action.love, .phone] {
        var motion = Motion(point: .zero, now: 0, chooseRoutine: { intro })
        expect(motion.frame(at: .zero, now: 7.99), .idle)
        expect(motion.frame(at: .zero, now: 8), intro, 0)
        expect(motion.frame(at: .zero, now: 8 + intro.seconds / 2), intro, 0.5)
        let start = 8 + intro.seconds
        let up = motion.frame(at: .zero, now: start)
        let down = motion.frame(at: .zero, now: start + 2)
        expect(up, .laugh, 0)
        expect(down, .laughDown, 0.5)
        check(up.cue == LaughCue(source: .standby, start: start) && down.cue == up.cue, "one laugh per routine")
        expect(motion.frame(at: .zero, now: start + 4), .idle)
        expect(motion.frame(at: .zero, now: start + 7.79), .idle)
        expect(motion.frame(at: .zero, now: start + 7.8), intro, 0)
    }
    var late = Motion(point: .zero, now: 0, delay: 30, chooseRoutine: { .boxing })
    expect(late.frame(at: .zero, now: 30), .phone, 0)
    var stalled = Motion(point: .zero, now: 0, chooseRoutine: { .love })
    expect(stalled.frame(at: .zero, now: 8), .love, 0)
    expect(stalled.frame(at: .zero, now: 40), .phone, 0)
    var motion = Motion(point: .zero, now: 0, delay: 4, chooseRoutine: { .love })
    expect(motion.frame(at: .zero, now: 4), .love)
    expect(motion.frame(at: .zero, now: 7), .laugh)
    let point = CGPoint(x: -1, y: 0)
    expect(motion.frame(at: point, now: 7.01), .run)
    expect(motion.frame(at: point, now: 11), .idle)
    expect(motion.frame(at: point, now: 11.01), .love)
    motion.button(1, down: true, point: point, now: 12)
    expect(motion.frame(at: point, now: 42), .idle)
    motion.button(1, down: false, point: point, now: 43)
    expect(motion.frame(at: point, now: 47), .love)
    motion.scroll(-1, now: 47.5)
    let wheel = motion.frame(at: point, now: 47.51)
    expect(wheel, .laughDown)
    check(wheel.cue?.source == .wheel, "wheel interrupted standby")
}

func testBoxing(_ atlas: Atlas) {
    let clip = atlas.clips[Action.boxing.rawValue]
    check(clip.views == 1 && clip.steps == 180, "single six-second boxing sequence")
    var choices = 0
    var motion = Motion(point: .zero, now: 0, chooseRoutine: {
        choices += 1
        return .boxing
    })
    for step in 0..<180 {
        let pose = motion.frame(at: .zero, now: 8 + Double(step) / 30)
        expect(pose, .boxing, Double(step) / 180)
        check(atlas.frame(pose) == clip.frames[step], "boxing frame order")
    }
    check(choices == 1, "draw one choice per routine")
    expect(motion.frame(at: .zero, now: 14), .idle)
    expect(motion.frame(at: .zero, now: 17.799), .idle)
    expect(motion.frame(at: .zero, now: 17.8), .boxing, 0)
    expect(motion.frame(at: .zero, now: 27.6), .boxing, 0)
    expect(motion.frame(at: .zero, now: 30.6), .boxing, 0.5)
    expect(motion.frame(at: .zero, now: 37.4), .phone, 0)
    check(choices == 3, "finish current sequence before long-idle phone mode")

    var interrupted = Motion(point: .zero, now: 0, chooseRoutine: { .boxing })
    expect(interrupted.frame(at: .zero, now: 8), .boxing)
    let moved = CGPoint(x: 4, y: 0)
    expect(interrupted.frame(at: moved, now: 9), .run)
    expect(interrupted.frame(at: moved, now: 16.99), .idle)
    expect(interrupted.frame(at: moved, now: 17), .boxing, 0)
    interrupted.button(0, down: true, point: moved, now: 18)
    expect(interrupted.frame(at: moved, now: 18), .kungfu, 0)
    interrupted.button(0, down: false, point: moved, now: 19)
    expect(interrupted.frame(at: moved, now: 27), .boxing, 0)
    interrupted.scroll(-1, now: 28)
    let wheel = interrupted.frame(at: moved, now: 28)
    expect(wheel, .laughDown, 0)
    check(wheel.cue == LaughCue(source: .wheel, start: 28), "wheel replaces boxing")
}

func testInput(_ atlas: Atlas) {
    var motion = Motion(point: .zero, now: 0)
    motion.button(0, down: true, point: .zero, now: 1)
    expect(motion.frame(at: CGPoint(x: 1, y: -1), now: 1.45), .kungfu, 0.5)
    expect(motion.frame(at: .zero, now: 15), .kungfu, 1)
    let right = CGPoint(x: 8, y: 0)
    let run = motion.frame(at: right, now: 15.01)
    expect(run, .run)
    let running = atlas.clips[Action.run.rawValue]
    check(atlas.frame(run) == running.frames[48 * running.steps + atlas.step(run)], "right-facing view")
    expect(motion.frame(at: right, now: 16), .idle)
    motion.button(0, down: false, point: right, now: 17)
    let up = motion.frame(at: CGPoint(x: 8, y: 10), now: 17.01)
    check(atlas.frame(up) == running.frames[32 * running.steps + atlas.step(up)], "Cocoa up maps to back view")
    motion.scroll(1, now: 18)
    let first = motion.frame(at: .zero, now: 18)
    motion.scroll(-1, now: 19)
    let changed = motion.frame(at: .zero, now: 19)
    expect(first, .laugh, 0)
    expect(changed, .laughDown, 0.25)
    check(first.cue?.source == .wheel && first.cue == changed.cue, "wheel reversal should preserve audio")
    motion.scroll(1, now: 21.9)
    let repeated = motion.frame(at: .zero, now: 22)
    expect(repeated, .laugh, 0)
    check(repeated.cue?.start == 22, "wheel loop")
    expect(motion.frame(at: .zero, now: 26), .idle)
    expect(motion.frame(at: .zero, now: 33.99), .idle)
}

func testPlacement(_ atlas: Atlas) {
    let screen = CGRect(x: -1440, y: -120, width: 1440, height: 900)
    check(Placement.contains(CGPoint(x: -1440, y: 780), in: screen), "top row on second display")
    check(!Placement.contains(CGPoint(x: -1440, y: -120), in: screen), "bottom seam")
    check(!Placement.contains(CGPoint(x: 0, y: 0), in: screen), "right seam")
    for x: CGFloat in [-1439, -720, -1] {
        for width: CGFloat in [32, 60, 88] {
            let click = CGPoint(x: x, y: -119)
            let idle = Placement(anchor: click, screen: screen, width: width, fingertip: nil)
            check(screen.contains(CGPoint(x: idle.frame.midX, y: idle.frame.midY)), "on-screen body")
            for tip in atlas.fingertips {
                let pose = Placement(anchor: click, screen: screen, width: width, fingertip: tip)
                check(pose.mirrored == (x != -1), "edge orientation")
                let targetX = pose.frame.midX + (pose.mirrored ? -tip.x : tip.x) * width / 80
                let targetY = pose.frame.midY - tip.y * width / 80
                check(abs(targetX - click.x) < 0.001 && abs(targetY - click.y) < 0.001, "finger alignment")
            }
        }
    }
}

func testResources(_ directory: URL) throws -> Atlas {
    let bytes = try Data(contentsOf: directory.appendingPathComponent("poses.bin"), options: .mappedIfSafe)
    let atlas = try Atlas(bytes)
    for broken in [Data(), Data(bytes.prefix(128)), Data(bytes.dropLast())] {
        do {
            _ = try Atlas(broken)
            fatalError("Truncated atlas accepted")
        } catch AtlasError.malformed { }
    }
    var count = 0
    for clip in atlas.clips {
        for range in clip.frames {
            autoreleasepool {
                let png = bytes.subdata(in: range)
                guard let source = CGImageSourceCreateWithData(png as CFData, nil),
                      let image = CGImageSourceCreateImageAtIndex(source, 0, nil) else {
                    fatalError("Unreadable PNG at \(range.lowerBound)")
                }
                check(image.width == image.height, "square PNG")
            }
            count += 1
        }
    }
    print("Read \(count) PNG frames and \(atlas.fingertips.count) finger positions.")
    for name in ["laugh-full.wav", "LICENCE", "laugh-source.txt"] {
        let path = directory.appendingPathComponent(name).path
        check(FileManager.default.fileExists(atPath: path), "missing audio resource: \(name)")
    }
    let audio = try AVAudioPlayer(contentsOf: directory.appendingPathComponent("laugh-full.wav"))
    check(abs(audio.duration - Action.laugh.seconds) < 0.001, "laugh duration")
    return atlas
}

let atlas = try testResources(URL(fileURLWithPath: CommandLine.arguments[1]))
testSoundPreferences()
testIdle()
testBoxing(atlas)
testInput(atlas)
testPlacement(atlas)
