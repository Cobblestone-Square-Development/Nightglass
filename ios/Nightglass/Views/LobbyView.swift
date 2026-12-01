// The lobby. Closed tray: invite and deal (the host's red ! says what's stopping the deal). Slid up: one night or
// classic, the roles (custom rosters are set up in the web app). Who's here is under ☰ → Party.

import SwiftUI

struct LobbyView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView
    /// The tray slid up (setup) rather than the closed tray (invite and deal).
    var details = false

    var body: some View {
        if details { setup } else { actions }
    }

    /// The closed tray: invite and deal. Only the host sees what's stopping the deal: behind the red !
    private var actions: some View {
        VStack(spacing: 10) {
            HStack(spacing: 10) {
                ShareLink(item: joinText) { Text("Invite").frame(maxWidth: .infinity) }
                    .buttonStyle(QuietButton())
                if view.youAreHost {
                    Button("Deal") { Task { await client.send("StartGame") } }
                        .buttonStyle(PrimaryButton())
                        .disabled(hasErrors)
                    if !view.setupIssues.isEmpty {
                        let color = hasErrors ? Color.wolves : Color.village
                        Button { showIssues.toggle() } label: {
                            Text("!").font(.system(size: 20, weight: .heavy)).foregroundStyle(color)
                                .frame(width: 48, height: 52)
                                .background(color.opacity(0.14), in: RoundedRectangle(cornerRadius: 14))
                                .overlay(RoundedRectangle(cornerRadius: 14).stroke(color))
                        }
                        .buttonStyle(.plain)
                        .accessibilityLabel(hasErrors ? "Why you can't deal yet" : "Something to check")
                    }
                }
            }
            if showIssues, view.youAreHost, !view.setupIssues.isEmpty {
                let color = hasErrors ? Color.wolves : Color.village
                VStack(alignment: .leading, spacing: 4) {
                    Text(hasErrors ? "Can't deal yet" : "Worth a look").font(.system(size: 15, weight: .bold)).foregroundStyle(color)
                    ForEach(view.setupIssues.sorted { ($0.severity == .error ? 0 : 1) < ($1.severity == .error ? 0 : 1) }, id: \.self) { issue in
                        Text(issue.message).font(.subheadline).foregroundStyle(Color.text)
                    }
                }
                .padding(12)
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(Color.ink2, in: RoundedRectangle(cornerRadius: 14))
                .overlay(RoundedRectangle(cornerRadius: 14).stroke(color))
            }
        }
    }

    /// The tray slid up: the game, its roles. The host changes them; everyone else just sees them.
    private var setup: some View {
        VStack(alignment: .leading, spacing: 18) {
            if !view.youAreHost {
                VStack(alignment: .leading, spacing: 6) {
                    Eyebrow("Game", color: .textDim)
                    Text(classic ? "Classic" : "One night · \(presetName)").foregroundStyle(Color.text)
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
                    Eyebrow(classic || !view.youAreHost ? "Roles" : "Roles · \(presetName)", color: .textDim)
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

        }
    }

    /// The roster presets (Presets.Families in the engine). A custom roster is set up in the web app.
    private struct Preset: Identifiable { let id: String; let name: String }
    private static let presets = [
        Preset(id: "classic", name: "Classic"), Preset(id: "moonrise", name: "Moonrise"),
        Preset(id: "witching-hour", name: "Witching Hour"),
    ]

    @State private var showIssues = false

    private var hasErrors: Bool { view.setupIssues.contains { $0.severity == .error } }

    private var classic: Bool { view.settings.mode == .classic }

    private var presetName: String {
        guard let id = view.presetId else { return "Custom" }
        return Self.presets.first { $0.id == id }?.name ?? id
    }

    private var joinText: String {
        "Join my Nightglass room: \(view.roomCode)" + (client.baseURL.map { " at \($0.absoluteString)/join" } ?? "")
    }

}
