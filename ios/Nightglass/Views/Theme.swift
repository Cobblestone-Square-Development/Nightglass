// Colours, type and controls, following src/Nightglass.Web/wwwroot/css/app.css.

import SwiftUI

extension Color {
    init(hex: UInt32) {
        self.init(.sRGB, red: Double((hex >> 16) & 0xff) / 255, green: Double((hex >> 8) & 0xff) / 255, blue: Double(hex & 0xff) / 255)
    }
    static let ink0 = Color(hex: 0x07080f)
    static let ink1 = Color(hex: 0x0b0d17)
    static let ink2 = Color(hex: 0x141827)
    static let ink3 = Color(hex: 0x1d2236)
    static let ink4 = Color(hex: 0x2a304a)
    static let line = Color(red: 220 / 255, green: 226 / 255, blue: 1).opacity(0.12)
    static let text = Color(hex: 0xe8e6df)
    static let textDim = Color(hex: 0xa19fae)
    static let textFaint = Color(hex: 0x6c6b7d)
    static let moon = Color(hex: 0xf3ecd6)
    static let village = Color(hex: 0xe8a94f)
    static let wolves = Color(hex: 0xd9475a)
    static let solo = Color(hex: 0xa678e8)
    static let good = Color(hex: 0x6fcf97)

    static func team(_ t: Team) -> Color {
        switch t {
        case .wolves: return .wolves
        case .solo: return .solo
        default: return .village
        }
    }
}

extension Font {
    static func serif(_ size: CGFloat, _ weight: Font.Weight = .medium) -> Font {
        .custom("Iowan Old Style", size: size).weight(weight)
    }
    static let eyebrow = Font.system(size: 12, weight: .semibold)
}

struct Eyebrow: View {
    let text: String
    var color: Color = .village
    init(_ text: String, color: Color = .village) { self.text = text; self.color = color }
    var body: some View {
        Text(text.uppercased()).font(.eyebrow).tracking(2).foregroundStyle(color)
    }
}

struct PrimaryButton: ButtonStyle {
    @Environment(\.isEnabled) private var enabled
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: 17, weight: .semibold))
            .frame(maxWidth: .infinity, minHeight: 52)
            .foregroundStyle(Color.ink1)
            .background(Color.village.opacity(enabled ? (configuration.isPressed ? 0.8 : 1) : 0.35), in: RoundedRectangle(cornerRadius: 14))
    }
}

struct QuietButton: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: 16, weight: .semibold))
            .frame(maxWidth: .infinity, minHeight: 48)
            .foregroundStyle(Color.text)
            .background(Color.ink3.opacity(configuration.isPressed ? 0.7 : 1), in: RoundedRectangle(cornerRadius: 14))
            .overlay(RoundedRectangle(cornerRadius: 14).stroke(Color.line))
    }
}

/// A selectable tile for players, center cards and vote choices.
struct ChoiceButton: View {
    let title: String
    let selected: Bool
    var disabled = false
    var tint: Color = .village
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            Text(title)
                .font(.system(size: 16, weight: .semibold))
                .lineLimit(1)
                .frame(maxWidth: .infinity, minHeight: 48)
                .foregroundStyle(selected ? Color.ink1 : Color.text)
                .background(selected ? tint : Color.ink3, in: RoundedRectangle(cornerRadius: 12))
                .overlay(RoundedRectangle(cornerRadius: 12).stroke(selected ? tint : Color.line))
        }
        .buttonStyle(.plain)
        .disabled(disabled)
        .opacity(disabled && !selected ? 0.5 : 1)
    }
}

/// Classic: the choosing Werewolf confirms the kill with this. It can't be taken back.
struct KillButton: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: 17, weight: .bold))
            .frame(maxWidth: .infinity, minHeight: 52)
            .foregroundStyle(.white)
            .background(Color.wolves.opacity(configuration.isPressed ? 0.8 : 1), in: RoundedRectangle(cornerRadius: 14))
    }
}

struct Panel<Content: View>: View {
    @ViewBuilder var content: Content
    var body: some View {
        VStack(alignment: .leading, spacing: 12) { content }
            .padding(18)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(Color.ink2, in: RoundedRectangle(cornerRadius: 18))
            .overlay(RoundedRectangle(cornerRadius: 18).stroke(Color.line))
    }
}

/// Role chips for "in this game" and the night order.
struct RoleChips: View {
    let roles: [RoleId]
    var body: some View {
        FlowLayout(spacing: 6) {
            ForEach(Array(roles.enumerated()), id: \.offset) { _, role in
                Text(role.name)
                    .font(.system(size: 13, weight: .semibold))
                    .padding(.horizontal, 10).padding(.vertical, 5)
                    .foregroundStyle(Color.team(role.team))
                    .background(Color.team(role.team).opacity(0.14), in: Capsule())
            }
        }
    }
}

/// Wraps children onto new lines, like CSS flex-wrap.
struct FlowLayout: Layout {
    var spacing: CGFloat = 8
    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let width = proposal.width ?? .infinity
        var x: CGFloat = 0, y: CGFloat = 0, row: CGFloat = 0, widest: CGFloat = 0
        for v in subviews {
            let s = v.sizeThatFits(.unspecified)
            if x > 0, x + s.width > width { y += row + spacing; x = 0; row = 0 }
            x += s.width + spacing; row = max(row, s.height); widest = max(widest, x - spacing)
        }
        return CGSize(width: min(widest, width), height: y + row)
    }
    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        var x = bounds.minX, y = bounds.minY, row: CGFloat = 0
        for v in subviews {
            let s = v.sizeThatFits(.unspecified)
            if x > bounds.minX, x + s.width > bounds.maxX { y += row + spacing; x = bounds.minX; row = 0 }
            v.place(at: CGPoint(x: x, y: y), proposal: ProposedViewSize(s))
            x += s.width + spacing; row = max(row, s.height)
        }
    }
}

/// Counts down to a server deadline (or shows the paused time left).
struct CountdownText: View {
    @EnvironmentObject private var client: GameClient
    let countdown: Countdown?
    var size: CGFloat = 56
    var urgentMs: Int64 = 30_000

    var body: some View {
        TimelineView(.periodic(from: .now, by: 0.25)) { _ in
            let left = remaining
            Text(Words.clock(ms: left))
                .font(.serif(size))
                .monospacedDigit()
                .foregroundStyle(left < urgentMs ? Color(hex: 0xff8a7a) : Color.moon)
        }
    }

    private var remaining: Int64 {
        guard let c = countdown else { return 0 }
        if let paused = c.pausedRemainingMs { return paused }
        guard let deadline = c.deadlineMs else { return 0 }
        return deadline - client.serverNowMs
    }
}

/// Night progress dots.
struct StepDots: View {
    let index: Int
    let count: Int
    var body: some View {
        HStack(spacing: 6) {
            ForEach(0..<count, id: \.self) { i in
                Circle()
                    .fill(i < index ? Color.village.opacity(0.5) : i == index ? Color.village : Color.line)
                    .frame(width: 8, height: 8)
            }
        }
        .accessibilityHidden(true)
    }
}
