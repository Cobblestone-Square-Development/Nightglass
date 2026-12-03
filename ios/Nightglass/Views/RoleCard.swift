// Your card, face down until you press and hold it, like checking it under the table.

import SwiftUI

struct RoleCard<Extra: View>: View {
    let role: RoleId
    /// Your seat, so the Villager shows the look your seat has at the table.
    var seat = 0
    let hint: String
    let extra: Extra
    /// The deal: a big card, the same size face down and face up.
    var large = false
    @State private var showing = false

    init(role: RoleId, seat: Int = 0, hint: String = "Hold to see your card", large: Bool = false, @ViewBuilder extra: () -> Extra) {
        self.role = role
        self.seat = seat
        self.hint = hint
        self.large = large
        self.extra = extra()
    }

    var body: some View {
        VStack(spacing: 12) {
            ZStack {
                RoundedRectangle(cornerRadius: 18)
                    .fill(Color.ink2)
                    .overlay(RoundedRectangle(cornerRadius: 18).stroke(showing ? Color.team(role.team) : Color.line, lineWidth: showing ? 2 : 1))
                if showing {
                    // One centred column: the character, then its team, name and what it does.
                    VStack(spacing: 6) {
                        RoleArt(role: role, seat: seat)
                            .frame(maxWidth: .infinity, maxHeight: large ? 250 : 150)
                            .padding(.bottom, 4)
                        // Letter spacing leaves a gap after the last letter; the same gap before keeps it centred.
                        Eyebrow(teamName, color: Color.team(role.team)).padding(.leading, 2)
                        Text(role.name).font(.serif(30)).foregroundStyle(Color.moon).multilineTextAlignment(.center)
                        Text(role.summary).font(.system(size: 15)).foregroundStyle(Color.textDim)
                            .multilineTextAlignment(.center).fixedSize(horizontal: false, vertical: true)
                    }
                    .frame(maxWidth: .infinity)
                    .padding(16)
                    .transition(.opacity)
                } else {
                    VStack(spacing: 8) {
                        Image(systemName: "moon.stars.fill").font(.system(size: 34)).foregroundStyle(Color.village.opacity(0.8))
                        Text(hint).font(.system(size: 15, weight: .semibold)).foregroundStyle(Color.textDim)
                    }
                    .padding(16)
                }
            }
            .frame(height: large ? 460 : showing ? 310 : 120)
            .contentShape(Rectangle())
            .gesture(DragGesture(minimumDistance: 0)
                .onChanged { _ in if !showing { withAnimation(.easeOut(duration: 0.15)) { showing = true } } }
                .onEnded { _ in withAnimation(.easeIn(duration: 0.15)) { showing = false } })
            .accessibilityElement(children: .combine)
            .accessibilityLabel(showing ? "\(role.name). \(role.summary)" : hint)
            .accessibilityAddTraits(.isButton)

            if showing { extra }
        }
    }

    private var teamName: String {
        switch role.team {
        case .wolves: return "Werewolves"
        case .solo: return "Solo"
        default: return "Village"
        }
    }
}

extension RoleCard where Extra == EmptyView {
    init(role: RoleId, seat: Int = 0, hint: String = "Hold to see your card", large: Bool = false) {
        self.init(role: role, seat: seat, hint: hint, large: large, extra: { EmptyView() })
    }
}
