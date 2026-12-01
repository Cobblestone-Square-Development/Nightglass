// The tray's upper part (slid up): your card and what you know, the lobby setup, or the review; then the Roles and
// Settings icons. Mirrors TrayDetails.razor, RolesSheet.razor and SettingsSheet.razor in the web app.

import SwiftUI

enum TraySheet: String, Identifiable {
    case roles, settings, info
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

/// What to do right now, and why. All the explaining lives here, not on the table. Mirrors InfoSheet.razor.
struct InfoSheet: View {
    @Environment(\.dismiss) private var dismiss
    let view: PlayerView
    let cardFirst: Bool

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                Text(title).font(.serif(28)).foregroundStyle(Color.moon)
                ForEach(lines, id: \.self) { line in
                    HStack(alignment: .firstTextBaseline, spacing: 8) {
                        Text("•").foregroundStyle(Color.textFaint)
                        Text(line).foregroundStyle(Color.textDim)
                    }
                }
                Button("Got it") { dismiss() }.buttonStyle(QuietButton()).padding(.top, 6)
            }
            .padding(20)
        }
        .background(Color.ink1)
        .presentationDetents([.medium, .large])
    }

    private var title: String {
        if cardFirst { return "Your card" }
        switch view.phase {
        case .lobby: return "Getting ready"
        case .reveal: return "The deal"
        case .night: return "Night"
        case .day: return "Day"
        case .voting: return view.classic?.voteRound == 2 ? "Revote" : "Vote"
        default: return "The end"
        }
    }

    private var lines: [String] {
        if cardFirst {
            return ["This is the card you were dealt. Hold it to look; let go and it hides again.",
                    "Keep it to yourself. Tap Continue when you've seen it.",
                    "The night starts once everyone has tapped Continue. The host can start without anyone who's slow.",
                    "You can look again any time: slide the bar up."]
        }
        if view.phase == .reveal { return ["Everyone is looking at their card. You'll be dealt in next round."] }
        let me = view.yourSeat
        if let c = view.classic {
            let alive = me.map { c.alive.contains($0) } ?? false
            if (view.phase == .night || view.phase == .day || view.phase == .voting) && !alive {
                return me == nil ? ["A game is under way. You'll be dealt in next round."]
                    : ["You're out. Watch quietly: no hints, no faces.", "Your card is shown to everyone at the end."]
            }
            switch view.phase {
            case .night where c.fellowWolves != nil:
                return ["You're a Werewolf. Choose who dies tonight.",
                        "The pack must agree: tap the same player as the other wolves. Their picks show on the names.",
                        "The night ends when the pack agrees and everyone else has answered their question."]
            case .night:
                return ["Answer your question by tapping a player. Everyone gets a different one.",
                        "At dawn the village sees every question and its answer, but never who answered.",
                        "Meanwhile the Werewolves choose someone to kill."]
            case .day:
                return ["Who died is written over the table. Last night's questions and answers are in the tray.",
                        "Talk it over and find the Werewolves. Roles stay hidden until the end.",
                        "The vote starts when the clock runs out, or when the host starts it."]
            case .voting where c.voteRound == 2:
                return ["The vote tied. Choose between the tied players, or No one.",
                        "If it ties again, nobody is voted out today."]
            case .voting:
                return ["Vote someone out, or No one, and lock it.",
                        "The most votes is out. A tie goes to one revote between the tied players.",
                        "If No one gets as many votes as the leader, nobody is out today."]
            default:
                return ["The village wins when every Werewolf is out; the Werewolves win when they're as many as everyone else.",
                        "Slide the tray up to see everyone's card. The host can deal again."]
            }
        }
        switch view.phase {
        case .lobby:
            return view.youAreHost
                ? ["Invite everyone with the room code or the Invite button.", "Slide the tray up to choose one night or classic, and the roles.", "Tap Deal when everyone's in."]
                : ["Wait for the host to deal.", "Slide the tray up to see who's here and which roles are in the game."]
        case .night where me == nil, .day where me == nil, .voting where me == nil:
            return ["A game is under way. You'll be dealt in next round."]
        case .night:
            var lines = ["Roles wake one at a time, in the order shown by the dots at the top.",
                         "When it's your turn, the line under the title tells you what to do, and your figure at the table changes into your role (only on your phone).",
                         "When it isn't, tap along anyway, so nobody can tell from across the table who's awake. Those taps go nowhere."]
            if let p = view.prompt, !p.isDecoy { lines.insert("Your turn: \(Words.instruction(p))", at: 0) }
            return lines
        case .day:
            return ["Talk it over: claim, bluff, accuse. Cards may have moved in the night, so you might not be what you were dealt.",
                    "Your team is the card you have now. Slide the tray up to check the card you were dealt and what you saw.",
                    "The vote starts when the clock runs out, or when the host starts it."]
        case .voting:
            return ["Pick a player, or No one, and lock it. You can't change a locked vote.",
                    "When time runs out, your current choice locks.",
                    "Whoever gets the most votes dies. On a tie, everyone tied dies. If No one gets the most, nobody dies."]
        default:
            return ["Slide the tray up for everyone's cards.", "The host can deal again or change the roles."]
        }
    }
}
