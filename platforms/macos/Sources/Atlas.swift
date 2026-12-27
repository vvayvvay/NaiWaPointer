import Foundation

enum AtlasError: LocalizedError {
    case missing, malformed
    var errorDescription: String? {
        switch self {
        case .missing: return "找不到动画图集，请从项目根目录重新构建。"
        case .malformed: return "动画数据损坏或版本不符，请重新下载应用或检查 shared/poses.bin。"
        }
    }
}

private struct Reader {
    let bytes: Data
    var offset = 0

    mutating func take(_ count: Int) throws -> Range<Int> {
        guard count > 0, count <= bytes.count - offset else { throw AtlasError.malformed }
        defer { offset += count }
        return offset..<(offset + count)
    }

    mutating func word() throws -> UInt32 {
        let range = try take(4)
        // Neither PNG lengths nor the TIP1 coordinates are necessarily aligned.
        return bytes[range].reversed().reduce(UInt32(0)) { ($0 << 8) | UInt32($1) }
    }
}

struct Atlas {
    struct Clip {
        let views: Int
        let steps: Int
        let frames: [Range<Int>]
    }

    let bytes: Data
    let clips: [Clip]
    let fingertips: [CGPoint]

    init(_ bytes: Data) throws {
        self.bytes = bytes
        var input = Reader(bytes: bytes)
        guard try input.word() == 0x3249414e, try input.word() == UInt32(Action.allCases.count) else {
            throw AtlasError.malformed
        }
        var clips: [Clip] = []
        let expectedSteps = [36, 27, 24, 120, 54, 120, 46, 180]
        for action in Action.allCases {
            let views = Int(try input.word())
            let steps = Int(try input.word())
            let expectedViews = action == .run ? 64 : (action == .idle ? 5 : 1)
            guard views == expectedViews, steps == expectedSteps[action.rawValue] else {
                throw AtlasError.malformed
            }
            var frames: [Range<Int>] = []
            for _ in 0..<(views * steps) {
                let length = Int(try input.word())
                let range = try input.take(length)
                guard length >= 33, bytes[range].starts(with: [137, 80, 78, 71, 13, 10, 26, 10]) else {
                    throw AtlasError.malformed
                }
                frames.append(range)
            }
            clips.append(Clip(views: views, steps: steps, frames: frames))
        }
        self.clips = clips
        let count = clips[Action.kungfu.rawValue].steps
        guard try input.word() == 0x31504954, try input.word() == UInt32(count) else {
            throw AtlasError.malformed
        }
        var tips: [CGPoint] = []
        for _ in 0..<count {
            let x = Float(bitPattern: try input.word())
            let y = Float(bitPattern: try input.word())
            guard x > 0, x < 60, y < 0, y > -60 else { throw AtlasError.malformed }
            tips.append(CGPoint(x: CGFloat(x), y: CGFloat(y)))
        }
        guard input.offset == bytes.count else { throw AtlasError.malformed }
        fingertips = tips
    }

    func step(_ pose: Pose) -> Int {
        let steps = clips[pose.action.rawValue].steps
        return max(0, min(Int(pose.phase * Double(steps) + 1e-9), steps - 1))
    }

    func frame(_ pose: Pose) -> Range<Int> {
        let clip = clips[pose.action.rawValue]
        let raw = -pose.heading * Double(clip.views) / (2 * Double.pi)
        let view = (Int(raw.rounded(.toNearestOrEven)) % clip.views + clip.views) % clip.views
        return clip.frames[view * clip.steps + step(pose)]
    }
}

struct Placement {
    let frame: CGRect
    let mirrored: Bool

    static func contains(_ point: CGPoint, in screen: CGRect) -> Bool {
        // AppKit reports the top row at maxY. Adjacent displays share an edge.
        point.x >= screen.minX && point.x < screen.maxX && point.y > screen.minY && point.y <= screen.maxY
    }

    // A normal pose stays inside the current display. During a press the
    // fingertip must remain at the actual click, even at the lower edge.
    init(anchor: CGPoint, screen: CGRect, width: CGFloat, fingertip: CGPoint?) {
        let scale = width / 80
        let side = scale * 124
        var center = anchor
        if let tip = fingertip {
            mirrored = screen.maxX - anchor.x > ceil(60 * scale)
            center.x -= (mirrored ? -tip.x : tip.x) * scale
            center.y += tip.y * scale
        } else {
            mirrored = false
            center.x = max(screen.minX + 0.55 * width, min(screen.maxX - 0.55 * width, anchor.x + 0.36 * width))
            center.y = max(screen.minY + 0.55 * width, min(screen.maxY - 0.72 * width, anchor.y - 0.60 * width))
        }
        frame = CGRect(x: center.x - side / 2, y: center.y - side / 2, width: side, height: side)
    }
}
