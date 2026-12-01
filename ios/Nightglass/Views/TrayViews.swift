// The tray's upper part (slid up): your card and what you know, the lobby setup, or the review; then the Roles and
// Settings icons. Mirrors TrayDetails.razor, RolesSheet.razor and SettingsSheet.razor in the web app.

import SwiftUI

enum TraySheet: String, Identifiable {
    case roles, settings
    var id: String { rawValue }
}

struct TrayDetails: View {
    let view: PlayerView
    let open: (TraySheet) -> Void

    var body: some View {
        VStack(spacing: 18) {
            switch view.phase {
            case .lobby:
                LobbyView(view: view, details: true)
            case .results where view.classic != nil:
                ClassicResultsView(view: view, details: true)
            case .results:
                ResultsView(view: view, details: true)
            default:
                if let role = view.startingRole {
                    RoleCard(role: role) {
                        if !lines.isEmpty {
                            Panel { ForEach(lines, id: \.self) { Text($0).foregroundStyle(Color.moon) } }
                        }
                    }
                }
            }

            HStack(spacing: 28) {
                icon("rectangle.on.rectangle.angled", "Roles") { open(.roles) }
                icon("gearshape", "Settings") { open(.settings) }
            }
            .frame(maxWidth: .infinity)
        }
    }

    private var lines: [String] {
        if let c = view.classic {
            guard let pack = c.fellowWolves, !pack.isEmpty else { return [] }
            return ["Your pack: \(Words.list(pack.map { view.seatNames[safe: $0] ?? "?" }))."]
        }
        return view.knowledge.compactMap { Words.describe($0.event, names: view.seatNames, me: view.yourSeat) }
    }

    private func icon(_ symbol: String, _ label: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Image(systemName: symbol).font(.system(size: 20))
                .frame(width: 52, height: 52)
                .foregroundStyle(Color.textDim)
                .background(Color.ink3, in: Circle())
                .overlay(Circle().stroke(Color.line))
        }
        .buttonStyle(.plain)
        .accessibilityLabel(label)
    }
}

/// Every role in this game and what it does.
struct RolesSheet: View {
    let view: PlayerView

    var body: some View {
        let counts = Dictionary(grouping: view.roster, by: { $0 }).mapValues(\.count)
        let roles = view.roster.reduce(into: [RoleId]()) { if !$0.contains($1) { $0.append($1) } }
        ScrollView {
            VStack(alignment: .leading, spacing: 12) {
                Text("Roles").font(.serif(28)).foregroundStyle(Color.moon)
                ForEach(roles, id: \.self) { role in
                    HStack(alignment: .top, spacing: 12) {
                        Text(role.name + ((counts[role] ?? 1) > 1 ? " ×\(counts[role] ?? 1)" : ""))
                            .font(.system(size: 16, weight: .semibold)).foregroundStyle(Color.team(role.team))
                            .frame(width: 130, alignment: .leading)
                        Text(role.summary).font(.subheadline).foregroundStyle(Color.textDim)
                    }
                    .padding(12)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(Color.ink3, in: RoundedRectangle(cornerRadius: 12))
                }
                if view.classic == nil, !view.nightOrder.isEmpty {
                    Eyebrow("Night order", color: .textDim).padding(.top, 8)
                    RoleChips(roles: view.nightOrder)
                }
            }
            .padding(20)
        }
        .background(Color.ink1)
        .presentationDetents([.medium, .large])
    }
}

/// The room: its code, the host's controls, and leaving.
struct SettingsSheet: View {
    @EnvironmentObject private var client: GameClient
    @Environment(\.dismiss) private var dismiss
    let view: PlayerView
    @State private var confirmEnd = false
    @State private var confirmClose = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                Text("Room \(view.roomCode)").font(.serif(28)).foregroundStyle(Color.moon)

                if view.youAreHost {
                    if view.phase == .night || view.phase == .day || view.phase == .voting {
                        Button(view.paused ? "Resume" : "Pause") { run(view.paused ? "Unpause" : "Pause") }
                            .buttonStyle(QuietButton())
                    }
                    if view.phase != .lobby {
                        ForEach(view.players) { p in
                            HStack {
                                Text(p.name).foregroundStyle(p.connected ? Color.text : Color.textFaint)
                                Spacer()
                                if p.id != view.youId {
                                    Button("Remove", role: .destructive) { Task { await client.send("Kick", AnyEncodable(p.id)) } }
                                        .font(.footnote.weight(.semibold))
                                }
                            }
                        }
                        Button("End game") { confirmEnd = true }.buttonStyle(QuietButton())
                    }
                    Button("Close room for everyone") { confirmClose = true }.buttonStyle(QuietButton())
                }

                Button("Leave room") {
                    Task { await client.leave() }
                    dismiss()
                }
                .buttonStyle(QuietButton())
            }
            .padding(20)
        }
        .background(Color.ink1)
        .presentationDetents([.medium, .large])
        .confirmationDialog("End this game?", isPresented: $confirmEnd) {
            Button("End game", role: .destructive) { run("ReturnToLobby") }
        }
        .confirmationDialog("Close the room for everyone?", isPresented: $confirmClose) {
            Button("Close room", role: .destructive) { run("CloseRoom") }
        }
    }

    private func run(_ method: String) {
        Task {
            if await client.send(method) { dismiss() }
        }
    }
}
