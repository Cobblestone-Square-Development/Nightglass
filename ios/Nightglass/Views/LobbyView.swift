// The lobby. Closed tray: invite and deal. Slid up: players, one night or classic, the roles (custom rosters are
// set up in the web app).

import SwiftUI

struct LobbyView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView
    /// The tray slid up (setup) rather than the closed tray (invite and deal).
    var details = false

    var body: some View {
        if details { setup } else { actions }
    }

    /// The closed tray: invite and deal.
    private var actions: some View {
        VStack(spacing: 10) {
            ForEach(view.setupIssues.filter { $0.severity == .error }, id: \.self) { issue in
                Text(issue.message).font(.footnote).foregroundStyle(Color.wolves)
            }
            HStack(spacing: 10) {
                ShareLink(item: joinText) { Text("Invite").frame(maxWidth: .infinity) }
                    .buttonStyle(QuietButton())
                if view.youAreHost {
                    Button("Deal") { Task { await client.send("StartGame") } }
                        .buttonStyle(PrimaryButton())
                        .disabled(view.setupIssues.contains { $0.severity == .error })
                }
            }
        }
    }

    /// The tray slid up: players, the game, the roles.
    private var setup: some View {
        VStack(alignment: .leading, spacing: 18) {
            Panel {
                Eyebrow("\(view.players.count)", color: .textDim)
                ForEach(view.players) { p in
                    HStack {
                        Text(p.name).font(.system(size: 17, weight: .semibold)).foregroundStyle(p.connected ? Color.text : Color.textFaint)
                        if p.id == view.youId { tag("you", .village) }
                        if p.isHost { tag("host", .textDim) }
                        if p.isBot { tag("bot", .textDim) }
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
                    Button("+ Bot") { Task { await client.send("AddBots", AnyEncodable(1)) } }
                        .font(.footnote.weight(.semibold)).tint(Color.textDim)
                }
            }

            if view.youAreHost {
                Picker("Game", selection: Binding(get: { view.settings.mode }, set: { mode in
                    Task { await client.send("SetMode", AnyEncodable(mode.rawValue)) }
                })) {
                    Text("One night").tag(GameMode.oneNight)
                    Text("Classic").tag(GameMode.classic)
                }
                .pickerStyle(.segmented)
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

            ForEach(view.setupIssues.filter { $0.severity != .error }, id: \.self) { issue in
                Text(issue.message).font(.footnote).foregroundStyle(Color.textDim)
            }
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
