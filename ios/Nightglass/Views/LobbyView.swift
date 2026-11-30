// Waiting for players. The host starts the game; roles and seats can be tuned from the web app for now.

import SwiftUI

struct LobbyView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            HStack(alignment: .firstTextBaseline) {
                VStack(alignment: .leading, spacing: 4) {
                    Eyebrow("Room code")
                    Text(view.roomCode).font(.system(size: 38, weight: .bold).monospaced()).tracking(6).foregroundStyle(Color.moon)
                        .textSelection(.enabled)
                }
                Spacer()
                ShareLink(item: joinText) { Image(systemName: "square.and.arrow.up").font(.title3) }
                    .tint(Color.textDim)
                    .accessibilityLabel("Share the room code")
            }

            Panel {
                Eyebrow("\(view.players.count) \(view.players.count == 1 ? "player" : "players")", color: .textDim)
                ForEach(view.players) { p in
                    HStack {
                        Text(p.name).font(.system(size: 17, weight: .semibold)).foregroundStyle(p.connected ? Color.text : Color.textFaint)
                        if p.id == view.youId { tag("you", .village) }
                        if p.isHost { tag("host", .textDim) }
                        if p.isBot { tag("bot", .textDim) }
                        if !p.connected { tag("away", .textFaint) }
                        Spacer()
                        if view.youAreHost, p.id != view.youId {
                            Menu {
                                Button("Make host") { Task { await client.send("TransferHost", AnyEncodable(p.id)) } }
                                Button("Remove", role: .destructive) { Task { await client.send("Kick", AnyEncodable(p.id)) } }
                            } label: { Image(systemName: "ellipsis.circle").foregroundStyle(Color.textDim) }
                        }
                    }
                }
                if view.youAreHost, view.botsAllowed {
                    Button("+ Add a bot") { Task { await client.send("AddBots", AnyEncodable(1)) } }
                        .font(.footnote.weight(.semibold)).tint(Color.textDim)
                }
            }

            VStack(alignment: .leading, spacing: 8) {
                Eyebrow(view.rosterIsAuto ? "Roles (chosen for you)" : "Roles", color: .textDim)
                RoleChips(roles: view.roster)
            }

            ForEach(view.setupIssues, id: \.self) { issue in
                Text(issue.message).font(.footnote)
                    .foregroundStyle(issue.severity == .error ? Color.wolves : Color.textDim)
            }

            Spacer(minLength: 0)

            if view.youAreHost {
                Button("Start the night") { Task { await client.send("StartGame") } }
                    .buttonStyle(PrimaryButton())
                    .disabled(view.setupIssues.contains { $0.severity == .error })
            } else {
                Text("Waiting for the host to start…").frame(maxWidth: .infinity).foregroundStyle(Color.textDim)
            }
            Button("Leave room") { Task { await client.leave() } }
                .buttonStyle(QuietButton())
        }
    }

    private var joinText: String {
        "Join my Nightglass room: \(view.roomCode)" + (client.baseURL.map { " at \($0.absoluteString)/join" } ?? "")
    }

    private func tag(_ s: String, _ c: Color) -> some View {
        Text(s).font(.system(size: 11, weight: .semibold)).padding(.horizontal, 7).padding(.vertical, 2)
            .foregroundStyle(c).overlay(Capsule().stroke(c.opacity(0.5)))
    }
}
