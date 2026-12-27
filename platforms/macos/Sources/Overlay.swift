import AppKit
import ImageIO

@MainActor
private final class Sprite: NSView {
    private let cache = NSCache<NSNumber, NSImage>()
    private var lastOffset: Int?
    private var mirrored = false
    private var image: NSImage?
    private var pose = Pose(action: .idle, phase: 0)

    func update(_ pose: Pose, mirrored: Bool, atlas: Atlas) throws {
        let range = atlas.frame(pose)
        if lastOffset == range.lowerBound && self.mirrored == mirrored { return }
        let key = NSNumber(value: range.lowerBound)
        if let cached = cache.object(forKey: key) {
            image = cached
        } else {
            let data = atlas.bytes.subdata(in: range)
            guard let source = CGImageSourceCreateWithData(data as CFData, nil),
                  let decoded = CGImageSourceCreateImageAtIndex(source, 0, nil),
                  decoded.width == decoded.height else { throw AtlasError.malformed }
            let frame = NSImage(cgImage: decoded, size: NSSize(width: 124, height: 124))
            cache.countLimit = 64
            cache.setObject(frame, forKey: key)
            image = frame
        }
        self.pose = pose
        self.mirrored = mirrored
        lastOffset = range.lowerBound
        needsDisplay = true
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let context = NSGraphicsContext.current?.cgContext else { return }
        context.clear(bounds)
        context.saveGState()
        defer { context.restoreGState() }
        let scale = bounds.width / 124
        context.translateBy(x: bounds.midX, y: bounds.midY)
        context.scaleBy(x: mirrored ? -scale : scale, y: scale)
        context.setFillColor(NSColor.black.withAlphaComponent(0.09).cgColor)
        context.fillEllipse(in: CGRect(x: -26, y: -41, width: 52, height: 9))
        image?.draw(in: NSRect(x: -62, y: -62, width: 124, height: 124))

        if pose.action == .love && pose.phase > 0.1 && pose.phase < 0.9 {
            caption("…", x: -9, y: 42, size: 20)
        }
        if (pose.action == .laugh || pose.action == .laughDown) && pose.phase > 0.03 && pose.phase < 0.97 {
            for offset in [0.0, 0.5] {
                let t = (pose.phase * 4 + offset).truncatingRemainder(dividingBy: 1)
                let size = CGFloat(11 * min(1, 6 * min(t, 1 - t)))
                if size > 2 { caption("哈", x: 22 + 15 * CGFloat(t), y: 22 + 31 * CGFloat(t), size: size) }
            }
        }
    }

    private func caption(_ text: String, x: CGFloat, y: CGFloat, size: CGFloat) {
        (text as NSString).draw(at: NSPoint(x: x, y: y), withAttributes: [
            .font: NSFont.systemFont(ofSize: size, weight: .bold),
            .foregroundColor: NSColor.black, .strokeColor: NSColor.white, .strokeWidth: -5
        ])
    }
}

@MainActor
final class Overlay: NSPanel {
    private let sprite = Sprite(frame: .zero)

    convenience init(size: CGFloat) {
        self.init(contentRect: NSRect(x: 0, y: 0, width: size, height: size),
                  styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        contentView = sprite
        level = .floating
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        hidesOnDeactivate = false
        ignoresMouseEvents = true
        isReleasedWhenClosed = false
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle, .stationary]
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    // Transparent margins may cross the Dock, menu bar, or a display boundary.
    override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect { frameRect }

    func show(_ pose: Pose, at anchor: CGPoint, width: CGFloat, atlas: Atlas) throws {
        let screens = NSScreen.screens
        guard let screen = screens.first(where: { Placement.contains(anchor, in: $0.frame) }) ?? screens.first else {
            orderOut(nil)
            return
        }
        let tip = pose.action == .kungfu ? atlas.fingertips[atlas.step(pose)] : nil
        let target = Placement(anchor: anchor, screen: screen.frame, width: width, fingertip: tip)
        try sprite.update(pose, mirrored: target.mirrored, atlas: atlas)
        if frame.size != target.frame.size {
            setFrame(target.frame, display: true)
        } else if frame.origin != target.frame.origin {
            setFrameOrigin(target.frame.origin)
        }
        if !isVisible { orderFrontRegardless() }
    }
}
