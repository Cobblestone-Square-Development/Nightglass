// Waiting for players. The host picks the game (one night or classic) and starts it; custom rosters are set up in the web app.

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
                if view.youAreHost {
                    Picker("Game", selection: Binding(get: { view.settings.mode }, set: { mode in
                        Task { await client.send("SetMode", AnyEncodable(mode.rawValue)) }
                    })) {
                        Text("One night").tag(GameMode.oneNight)
                        Text("Classic").tag(GameMode.classic)
                    }
                    .pickerStyle(.segmented)
                }
                Text(classic
                     ? "Werewolves and Villagers over many nights and days. Roles stay hidden until the end."
                     : "Special roles wake in turn, cards move, one vote at dawn.")
                    .font(.footnote).foregroundStyle(Color.textDim)
            }

            VStack(alignment: .leading, spacing: 8) {
                HStack {
                    Eyebrow(classic ? "Roles" : "Roles · \(presetName)", color: .textDim)
                    Spacer()
                    if view.youAreHost, !classic {
                        Menu {
                            ForEach(Self.presets) { p in
                                Button(p.name) { Task { await client.send("SetPreset", AnyEncodable(p.id)) } }
                            }
                        } label: {
                            Label("Preset", systemImage: "chevron.up.chevron.down").font(.footnote.weight(.semibold))
                        }
                        .tint(Color.village)
                    }
                }
                RoleChips(roles: view.roster)
            }

            ForEach(view.setupIssues, id: \.self) { issue in
                Text(issue.message).font(.footnote)
                    .foregroundStyle(issue.severity == .error ? Color.wolves : Color.textDim)
            }

            Spacer(minLength: 0)

            if view.youAreHost {
                Button(classic ? "Start the game" : "Start the night") { Task { await client.send("StartGame") } }
                    .buttonStyle(PrimaryButton())
                    .disabled(view.setupIssues.contains { $0.severity == .error })
            } else {
                Text("Waiting for the host to start…").frame(maxWidth: .infinity).foregroundStyle(Color.textDim)
            }
            Button("Leave room") { Task { await client.leave() } }
                .buttonStyle(QuietButton())
        }
    }

    /// The roster presets (Presets.Families in the engine). A custom roster is set up in the web app.
    private struct Preset: Identifiable { let id: String; let name: String }
    private static let presets = [
        Preset(id: "classic", name: "Classic"), Preset(id: "moonrise", name: "Moonrise"),
        Preset(id: "witching-hour", name: "Witching Hour"),
    ]

    private var classic: Bool { view.settings.mode == .classic }

    private var presetName: String {
        guard let id = view.presetId else { return "Custom" }
        return Self.presets.first { $0.id == id }?.name ?? id
    }

    private var joinText: String {
        "Join my Nightglass room: \(view.roomCode)" + (client.baseURL.map { " at \($0.absoluteString)/join" } ?? "")
    }

    private func tag(_ s: String, _ c: Color) -> some View {
        Text(s).font(.system(size: 11, weight: .semibold)).padding(.horizontal, 7).padding(.vertical, 2)
            .foregroundStyle(c).overlay(Capsule().stroke(c.opacity(0.5)))
    }
}
