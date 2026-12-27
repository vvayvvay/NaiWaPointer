import Foundation

// Raw values are the on-disk order in the NAI2 atlas.
enum Action: Int, CaseIterable {
    case idle, kungfu, run, laughDown, love, laugh, phone, boxing

    var seconds: Double {
        switch self {
        case .idle: return 3.8
        case .kungfu: return 0.9
        case .run: return 14.0 / 30
        case .laugh, .laughDown: return 4
        case .love: return 2.1
        case .phone: return 2.7
        case .boxing: return 6
        }
    }
}

struct LaughCue: Equatable {
    enum Source: String { case wheel = "wheelSound", standby = "standbySound" }
    static let defaults = [Source.standby.rawValue: true, Source.wheel.rawValue: true]
    let source: Source
    let start: Double

    func isEnabled(in settings: UserDefaults) -> Bool {
        settings.bool(forKey: source.rawValue)
    }
}

struct Pose {
    let action: Action
    let phase: Double
    var heading = 0.0
    var cue: LaughCue? = nil
}

// The renderer uses Cocoa points (+Y up). Only the heading calculation uses
// the atlas's +Y down convention, where view zero faces the viewer.
private struct Bearing {
    private var samples: [(x: Double, y: Double, time: Double)] = []
    private var x = 0.0
    private var y = 0.0
    private(set) var angle = 0.0

    mutating func push(dx: Double, dy: Double, now: Double, fresh: Bool) {
        let length = hypot(dx, dy)
        let forward = dx * sin(angle) + dy * cos(angle)
        let reversal = forward < -0.72 * length && (length >= 3 || samples.count <= 1)
        if fresh || reversal || (length >= 7 && forward < 0.48 * length) {
            samples.removeAll(keepingCapacity: true)
            x = 0
            y = 0
        }
        while let first = samples.first {
            let age = now - first.time
            let fast = samples.count >= 3 && x*x + y*y > 120*120
            if !fast && samples.count < 24 && age <= 0.16 && (age <= 0.088 || samples.count < 6) {
                break
            }
            samples.removeFirst()
            x -= first.x
            y -= first.y
        }
        samples.append((dx, dy, now))
        x += dx
        y += dy
        let span = hypot(x, y)
        guard span >= 0.5 else { return }
        let target = atan2(x, y)
        let step = 2 * Double.pi / 64
        let center = (angle / step).rounded(.toNearestOrEven) * step
        let change = abs((target - center).remainder(dividingBy: 2 * Double.pi))
        if samples.count == 1 || change > max(0.81 * step, atan2(1.1, span)) {
            angle = target
        }
    }
}

struct Motion {
    private static let runGrace = 0.085
    private static let wheelGrace = 0.26
    private static let epsilon = 1e-9

    private let delay: Double
    private let chooseRoutine: () -> Action
    private var previous: CGPoint
    private var lastTick: Double
    private var lastInput: Double
    private var lastMovement = -Double.infinity
    private var lastWheel = -Double.infinity
    private var speed = 0.0
    private var stride = 0.0
    private var bearing = Bearing()
    private var held = 0
    private var clickStart: Double?
    private var wheelStart: Double?
    private var wheelAction = Action.laugh
    private var routine: Action?
    private var nextSequence: Double
    private(set) var press: CGPoint

    init(point: CGPoint, now: Double, delay: Double = 8,
         chooseRoutine: @escaping () -> Action = { [Action.love, .phone, .boxing].randomElement() ?? .phone }) {
        self.delay = min(300, max(4, delay))
        self.chooseRoutine = chooseRoutine
        previous = point
        press = point
        lastTick = now
        lastInput = now
        nextSequence = now + self.delay
    }

    private mutating func active(_ now: Double) {
        lastInput = now
        nextSequence = now + delay
        routine = nil
    }

    private func nearPress(_ point: CGPoint) -> Bool {
        abs(point.x - press.x) <= 2 && abs(point.y - press.y) <= 2
    }

    mutating func button(_ index: Int, down: Bool, point: CGPoint, now: Double) {
        guard (0...2).contains(index) else { return }
        let mask = 1 << index
        guard (held & mask != 0) != down else { return }
        active(now)
        held = down ? held | mask : held & ~mask
        if down {
            wheelStart = nil
            if index == 0 {
                clickStart = now
                previous = point
                press = point
                lastMovement = -.infinity
            }
        } else if index == 0 {
            if clickStart != nil && nearPress(point) { previous = point }
            if held == 0 && clickStart == nil { lastMovement = -.infinity }
        }
    }

    private mutating func finishWheel(_ now: Double) {
        guard let start = wheelStart, now + Self.epsilon >= start + Action.laugh.seconds else { return }
        if now - lastWheel <= Self.wheelGrace {
            wheelStart = start + Action.laugh.seconds
        } else {
            wheelStart = nil
            active(now)
        }
    }

    mutating func scroll(_ delta: Double, now: Double) {
        guard delta != 0 else { return }
        finishWheel(now)
        active(now)
        lastWheel = now
        if wheelStart == nil { wheelStart = now }
        wheelAction = delta > 0 ? .laugh : .laughDown
    }

    mutating func frame(at point: CGPoint, now: Double) -> Pose {
        var dt = max(0, now - lastTick)
        if dt > 0.25 { dt = 0.016; speed = 0 }
        let dx = Double(point.x - previous.x)
        let dy = Double(previous.y - point.y)
        previous = point
        lastTick = now
        speed += (hypot(dx, dy) / max(0.001, dt) - speed) * (1 - exp(-16 * dt))
        finishWheel(now)
        let jitter = clickStart.map { (held & 1 != 0 || now - $0 < 0.09) && nearPress(point) } ?? false
        if !jitter && (dx != 0 || dy != 0) {
            bearing.push(dx: dx, dy: dy, now: now, fresh: now - lastMovement >= Self.runGrace)
            clickStart = nil
            if now - lastWheel > Self.wheelGrace { wheelStart = nil }
            lastMovement = now
            active(now)
        }
        if held != 0 { active(now) }
        if let start = wheelStart {
            return Pose(action: wheelAction, phase: (now - start) / Action.laugh.seconds,
                        cue: LaughCue(source: .wheel, start: start))
        }
        if now - lastMovement < Self.runGrace {
            let extra = 0.25 * max(0, min(1, (speed - 180) / 1300))
            stride = (stride + dt * (1 + extra) / Action.run.seconds).truncatingRemainder(dividingBy: 1)
            return Pose(action: .run, phase: stride, heading: bearing.angle)
        }
        if let start = clickStart {
            let phase = (now - start) / Action.kungfu.seconds
            if held & 1 != 0 || phase < 1 {
                return Pose(action: .kungfu, phase: min(1, phase))
            }
            clickStart = nil
        }
        return standby(now)
    }

    private mutating func standby(_ now: Double) -> Pose {
        let neutral = Pose(action: .idle, phase: (now / Action.idle.seconds).truncatingRemainder(dividingBy: 1))
        // A delayed timer may have skipped both the routine and the pause.
        // Boxing ends at its last punch, without a follow-up laugh or cue.
        if let lead = routine {
            let end = nextSequence + lead.seconds + (lead == .boxing ? 0 : Action.laugh.seconds)
            if now + Self.epsilon >= end {
                routine = nil
                nextSequence = end + Action.idle.seconds
            }
        }
        guard now + Self.epsilon >= nextSequence else { return neutral }
        if routine == nil {
            routine = now - lastInput + Self.epsilon >= 30 ? .phone : chooseRoutine()
            nextSequence = now
        }
        guard let lead = routine else { return neutral }
        let start = nextSequence + lead.seconds
        if now + Self.epsilon < start {
            return Pose(action: lead, phase: (now - nextSequence) / lead.seconds)
        }
        let elapsed = max(0, now - start)
        return Pose(action: elapsed + Self.epsilon < 2 ? .laugh : .laughDown,
                    phase: elapsed / Action.laugh.seconds,
                    cue: LaughCue(source: .standby, start: start))
    }
}
