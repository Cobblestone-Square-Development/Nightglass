// The ☰ menu (top right) and what it opens: How to play, Roles, Night order and Party. At home the same menu has
// How to play and All roles. Also the What happened screen at the end of a one-night game.
// Mirrors GameMenu.razor, GuideSheet.razor, HowToPlay.razor, RolesSheet.razor, NightOrderSheet.razor,
// PartySheet.razor and StorySheet.razor in the web app.

import SwiftUI

enum MenuSheet: String, Identifiable {
    case guide, roles, order, party, known, story
    var id: String { rawValue }
}

/// The ☰ button. In a room: How to play, Roles, Night order (naming the role awake now) and Party.
struct GameMenu: View {
    /// Nil on the home screen: only How to play and All roles.
    let view: PlayerView?
    let open: (MenuSheet) -> Void

    var body: some View {
        Menu {
            Button { open(.guide) } label: { Label("How to play", systemImage: "book") }
            Button { open(.roles) } label: { Label(view == nil ? "All roles" : "Roles", systemImage: "rectangle.on.rectangle.angled") }
            if let view {
                Button { open(.order) } label: {
                    if let now = awakeNow(view) {
                        Label { Text("Night order"); Text("Now: \(now)") } icon: { Image(systemName: "list.number") }
                    } else {
                        Label("Night order", systemImage: "list.number")
                    }
                }
                Button { open(.party) } label: { Label("Party", systemImage: "person.2") }
            }
        } label: {
            Image(systemName: "line.3.horizontal").font(.system(size: 17, weight: .semibold))
                .frame(width: 40, height: 40)
                .foregroundStyle(Color.text)
                .background(Color.ink1.opacity(0.6), in: Circle())
                .overlay(Circle().stroke(Color.line))
        }
        .accessibilityLabel("Menu")
    }

    private func awakeNow(_ v: PlayerView) -> String? {
        guard v.phase == .night, v.classic == nil, !v.paused, let step = v.step else { return nil }
        return step.role.name
    }
}

private struct SheetTitle: View {
    let text: String
    init(_ text: String) { self.text = text }
    var body: some View { Text(text).font(.serif(28)).foregroundStyle(Color.moon) }
}

private struct SectionHead: View {
    let text: String
    init(_ text: String) { self.text = text }
    var body: some View {
        Text(text.uppercased()).font(.system(size: 12, weight: .bold)).tracking(1).foregroundStyle(Color.textFaint)
            .padding(.top, 8)
    }
}

/// Numbered steps in plain words.
private struct Steps: View {
    let steps: [String]
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            ForEach(Array(steps.enumerated()), id: \.offset) { i, step in
                HStack(alignment: .top, spacing: 10) {
                    Text("\(i + 1)").font(.system(size: 12, weight: .bold)).foregroundStyle(Color.textDim)
                        .frame(width: 24, height: 24).background(Color.ink3, in: Circle())
                    Text(step).foregroundStyle(Color.text).fixedSize(horizontal: false, vertical: true)
                }
            }
        }
    }
}

// MARK: - How to play

struct GuideSheet: View {
    @Environment(\.dismiss) private var dismiss
    /// The room's view, or nil on the home screen.
    let view: PlayerView?
    var cardFirst = false
    @State private var mode: GameMode = .oneNight

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 12) {
                SheetTitle("How to play")
                Picker("Game", selection: $mode) {
                    Text("One night").tag(GameMode.oneNight)
                    Text("Classic").tag(GameMode.classic)
                }
                .pickerStyle(.segmented)

                if view != nil, mode == viewMode, let now = rightNow {
                    SectionHead("Right now")
                    Text(now).foregroundStyle(Color.text).padding(12)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(Color.moon.opacity(0.07), in: RoundedRectangle(cornerRadius: 12))
                        .overlay(RoundedRectangle(cornerRadius: 12).stroke(Color.moon.opacity(0.25)))
                }
                HowToPlay(mode: mode)
                Button("Got it") { dismiss() }.buttonStyle(QuietButton()).padding(.top, 8)
            }
            .padding(20)
        }
        .background(Color.ink1)
        .presentationDetents([.large])
        .onAppear { mode = viewMode }
    }

    private var viewMode: GameMode {
        guard let view else { return .oneNight }
        return view.classic != nil ? .classic : (view.settings.mode == .classic ? .classic : .oneNight)
    }

    /// One or two plain sentences: what's happening and what you should do.
    private var rightNow: String? {
        guard let v = view else { return nil }
        let me = v.yourSeat
        if cardFirst { return "Slide to look at your card. Keep it secret, then tap Continue. The night starts when everyone has." }
        if v.phase == .lobby {
            return v.youAreHost
                ? "Invite everyone, then choose the game in the bar at the bottom (slide it up). Tap Deal when everyone's here."
                : "Waiting for the host to start. Slide up the bar at the bottom to see the game they've chosen."
        }
        if me == nil, v.phase != .results { return "A game is already going. You'll be dealt in next round." }
        if v.paused { return "The host has paused the game." }
        let names = v.seatNames
        func name(_ s: Int) -> String { names[safe: s] ?? "?" }
        if let c = v.classic {
            let alive = me.map { c.alive.contains($0) } ?? false
            if !alive, v.phase == .night || v.phase == .day || v.phase == .voting {
                return "You're out. Keep watching, but stay quiet and don't give anything away."
            }
            switch v.phase {
            case .reveal: return "Everyone is looking at their card."
            case .night where c.wolfChooser != nil && c.wolfChooser == me:
                return "You choose who the Werewolves kill tonight. Tap a name, then tap Kill to confirm."
            case .night where c.wolfChooser != nil:
                return "\(name(c.wolfChooser!)) chooses who the Werewolves kill tonight."
            case .night: return "Answer your question by tapping a player. Nobody else sees your answer until morning."
            case .day: return "Talk about your questions and who the Werewolves might be. Tap Vote now when you're ready."
            case .voting where c.voteRound == 2: return "It was a tie. Vote again between the tied players, or No one."
            case .voting: return "Pick who to vote out, or No one, and lock it in."
            case .results: return "The game's over. Slide up the bar to see everyone's card."
            default: return nil
            }
        }
        switch v.phase {
        case .reveal: return "Everyone is looking at their card."
        case .night:
            if let p = v.prompt, !p.isDecoy {
                let line = Words.instruction(p)
                return "It's your turn. Open the bar at the bottom: " + line.prefix(1).lowercased() + line.dropFirst()
            }
            if let s = v.step { return "\(Words.stepTitle(s.role)). It's not your turn: keep tapping your screen so nobody can tell who's awake." }
            return nil
        case .day: return "Talk it over and work out who the Werewolves are. Tap Vote now when you're ready to vote."
        case .voting: return "Pick who you vote for, or No one, and lock it in."
        case .results: return "The game's over. Tap What happened to see the whole night, step by step."
        default: return nil
        }
    }
}

/// The whole game in plain steps, one game at a time.
struct HowToPlay: View {
    let mode: GameMode

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            if mode == .classic {
                SectionHead("Getting ready")
                Steps(steps: [
                    "Everyone plays on their own phone. One person hosts; everyone else joins with the room code.",
                    "Everyone gets a secret card: Werewolf or Villager. The Werewolves find out who the other Werewolves are.",
                    "Slide to look at your card. Keep it to yourself, then tap Continue.",
                ])
                SectionHead("Night")
                Steps(steps: [
                    "One Werewolf chooses who to kill. The Werewolves take turns: a different one chooses each night.",
                    "If it's you, the bar at the bottom bounces. Tap a name, then tap Kill to confirm. You can't take it back.",
                    "The other Werewolves can see who's choosing, and who they chose.",
                    "Everyone else gets a question about the players, like \"Who would win a staring contest with a wolf?\" Answer it by tapping a name.",
                    "Everyone is tapping their phone at the same time, so nobody can tell who the Werewolves are.",
                ])
                SectionHead("Day")
                Steps(steps: [
                    "You find out who the Werewolves killed. That player is out.",
                    "Talk. Share your question and who you picked. Werewolves pretend to be Villagers.",
                    "When the time runs out, or everyone taps Vote now, it's time to vote.",
                    "Pick someone to vote out, or No one, and lock it in. Most votes is out. If it's a tie, you vote again between the tied players.",
                    "If you're out, stay quiet and don't give anything away. Then the next night starts.",
                ])
                SectionHead("Who wins")
                win("The village", .village, "wins when every Werewolf is out.")
                win("The Werewolves", .wolves, "win when there are as many of them as everyone else.")
            } else {
                SectionHead("Getting ready")
                Steps(steps: [
                    "Everyone plays on their own phone. One person hosts; everyone else joins with the room code.",
                    "Everyone gets a secret card. Three more go face down in the middle of the table.",
                    "Slide to look at your card. Keep it to yourself, then tap Continue.",
                ])
                SectionHead("Night")
                Steps(steps: [
                    "The roles wake up one at a time, in the night order (☰, then Night order).",
                    "When it's your turn, the bar at the bottom bounces. Open it and do what your role does: look at a card, swap two cards, and so on.",
                    "When it's not your turn, your screen says Not your turn. Keep tapping your screen anyway, as if you were busy, so nobody can tell who's awake.",
                    "Cards can be swapped in the night. You might not be what you were dealt. Your team is the card you have at the end.",
                ])
                SectionHead("Day")
                Steps(steps: [
                    "Talk. Say what you are and what you saw, or lie if it helps your team.",
                    "When the time runs out, or everyone taps Vote now, it's time to vote.",
                    "Pick a player, or No one, and lock it in. Whoever gets the most votes dies. If it's a tie, everyone tied dies.",
                    "Then you see what happened in the night, step by step.",
                ])
                SectionHead("Who wins")
                win("The village", .village, "wins if a Werewolf dies. If nobody has a Werewolf card, they win if nobody dies.")
                win("The Werewolves", .wolves, "win if someone has a Werewolf card and no Werewolf dies.")
                win("The Jester", .solo, "wins by dying. Some other roles win on their own too: see Roles.")
            }
        }
    }

    private func win(_ who: String, _ team: Team, _ rest: String) -> some View {
        (Text(who).bold().foregroundColor(Color.team(team)) + Text(" " + rest).foregroundColor(Color.text))
            .fixedSize(horizontal: false, vertical: true)
    }
}

// MARK: - Roles

struct RolesSheet: View {
    @Environment(\.dismiss) private var dismiss
    /// The room's view, or nil on the home screen (every role).
    let view: PlayerView?

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 10) {
                SheetTitle(view == nil ? "All roles" : "Roles in this game")
                ForEach(lines, id: \.0) { role, count in
                    VStack(alignment: .leading, spacing: 4) {
                        HStack(spacing: 8) {
                            Text(role.name).font(.system(size: 17, weight: .bold)).foregroundStyle(Color.team(role.team))
                            if count > 1 { Text("×\(count)").foregroundStyle(Color.textFaint) }
                            Spacer()
                            Text(teamName(role.team).uppercased()).font(.system(size: 11, weight: .bold)).tracking(0.6)
                                .foregroundStyle(Color.team(role.team))
                        }
                        Text(what(role)).foregroundStyle(Color.text).fixedSize(horizontal: false, vertical: true)
                        Text(win(role)).font(.subheadline).foregroundStyle(Color.textDim).fixedSize(horizontal: false, vertical: true)
                    }
                    .padding(14)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(Color.ink2, in: RoundedRectangle(cornerRadius: 12))
                    .overlay(alignment: .leading) {
                        UnevenRoundedRectangle(topLeadingRadius: 12, bottomLeadingRadius: 12).fill(Color.team(role.team)).frame(width: 3)
                    }
                }
                Button("Done") { dismiss() }.buttonStyle(QuietButton()).padding(.top, 8)
            }
            .padding(20)
        }
        .background(Color.ink1)
        .presentationDetents([.medium, .large])
    }

    private var classic: Bool { view?.classic != nil }

    private var lines: [(RoleId, Int)] {
        guard let view else { return RoleId.everyRole.map { ($0, 1) } }
        let counts = Dictionary(grouping: view.roster, by: { $0 }).mapValues(\.count)
        let order = RoleId.everyRole
        return counts.keys.sorted { (order.firstIndex(of: $0) ?? 99) < (order.firstIndex(of: $1) ?? 99) }.map { ($0, counts[$0] ?? 1) }
    }

    // Classic has its own night and its own way to win.
    private func what(_ role: RoleId) -> String {
        switch (classic, role) {
        case (true, .werewolf): return "Knows the other Werewolves. Each night one of you chooses who to kill."
        case (true, .villager): return "Each night, answers a question about the players. By day, finds the Werewolves."
        default: return role.summary
        }
    }

    private func win(_ role: RoleId) -> String {
        switch (classic, role) {
        case (true, .werewolf): return "Wins when there are as many Werewolves as everyone else."
        case (true, .villager): return "Wins when every Werewolf is out."
        default: return role.winCondition
        }
    }

    private func teamName(_ team: Team) -> String {
        switch team {
        case .village: return "Village"
        case .wolves: return "Werewolves"
        default: return "Solo"
        }
    }
}

// MARK: - Night order

struct NightOrderSheet: View {
    @Environment(\.dismiss) private var dismiss
    let view: PlayerView

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 10) {
                SheetTitle("Night order")
                if view.classic != nil {
                    row(1, "The Werewolves", .wolves, "One of them chooses who to kill. They take turns, night by night.", state: view.phase == .night ? .now : .later)
                    row(1, "Everyone else", .village, "At the same time, answers a question about the players.", state: view.phase == .night ? .now : .later)
                } else if view.nightOrder.isEmpty {
                    Text("Nobody wakes up at night in this game.").foregroundStyle(Color.textDim)
                } else {
                    ForEach(Array(view.nightOrder.enumerated()), id: \.offset) { i, role in
                        row(i + 1, groupName(role), role.team, role.summary, state: state(i))
                    }
                }
                Button("Done") { dismiss() }.buttonStyle(QuietButton()).padding(.top, 8)
            }
            .padding(20)
        }
        .background(Color.ink1)
        .presentationDetents([.medium, .large])
    }

    private enum StepState { case done, now, later }

    private func state(_ i: Int) -> StepState {
        guard view.phase == .night, let s = view.step else { return .later }
        return i < s.index ? .done : i == s.index ? .now : .later
    }

    private func groupName(_ role: RoleId) -> String {
        switch role {
        case .werewolf: return "Werewolves"
        case .sibling: return "Siblings"
        default: return role.name
        }
    }

    private func row(_ n: Int, _ title: String, _ team: Team, _ what: String, state: StepState) -> some View {
        HStack(alignment: .top, spacing: 10) {
            Text("\(n)").font(.system(size: 13, weight: .bold)).foregroundStyle(Color.textDim)
                .frame(width: 26, height: 26).background(Color.ink3, in: Circle())
            VStack(alignment: .leading, spacing: 2) {
                HStack(spacing: 6) {
                    Text(title).font(.system(size: 16, weight: .bold)).foregroundStyle(Color.team(team))
                    if state == .now {
                        Text("Now").font(.system(size: 11, weight: .bold)).foregroundStyle(Color.moon)
                            .padding(.horizontal, 7).padding(.vertical, 1).overlay(Capsule().stroke(Color.moon))
                    }
                }
                Text(what).font(.subheadline).foregroundStyle(Color.textDim).fixedSize(horizontal: false, vertical: true)
            }
            Spacer(minLength: 0)
        }
        .padding(12)
        .background(state == .now ? Color.moon.opacity(0.06) : Color.clear, in: RoundedRectangle(cornerRadius: 12))
        .overlay(RoundedRectangle(cornerRadius: 12).stroke(state == .now ? Color.moon : Color.line))
        .opacity(state == .done ? 0.5 : 1)
    }
}

// MARK: - Party

/// The room, who's in it, inviting people, the host's controls, and leaving.
struct PartySheet: View {
    @EnvironmentObject private var client: GameClient
    @Environment(\.dismiss) private var dismiss
    let view: PlayerView
    @State private var confirmEnd = false
    @State private var confirmClose = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                HStack {
                    SheetTitle("Party")
                    Spacer()
                    Text(view.roomCode).font(.serif(20)).tracking(5).foregroundStyle(Color.text)
                }

                VStack(spacing: 0) {
                    ForEach(Array(view.players.enumerated()), id: \.element.id) { i, p in
                        HStack(spacing: 10) {
                            Circle().fill(p.connected ? Color.good : Color.textFaint).frame(width: 8, height: 8)
                            Text(p.name + (p.id == view.youId ? " (you)" : ""))
                                .foregroundStyle(p.connected ? Color.text : Color.textFaint)
                            if p.isHost { tag("Host") }
                            if p.isBot { tag("Bot") }
                            if p.waiting { tag("Next round") }
                            Spacer()
                            if view.youAreHost {
                                Menu {
                                    if lobby, i > 0 {
                                        Button("Move up") { Task { await client.sendArgs("MoveSeat", [AnyEncodable(p.id), AnyEncodable(i - 1)]) } }
                                    }
                                    if p.id != view.youId, !p.isBot {
                                        Button("Make host") { Task { await client.send("TransferHost", AnyEncodable(p.id)) } }
                                    }
                                    if p.id != view.youId {
                                        Button("Remove", role: .destructive) { Task { await client.send("Kick", AnyEncodable(p.id)) } }
                                    }
                                } label: {
                                    Image(systemName: "ellipsis.circle").foregroundStyle(Color.textDim).frame(width: 32, height: 32)
                                }
                                .disabled(!(lobby && i > 0) && p.id == view.youId)
                            }
                        }
                        .padding(.vertical, 10)
                        Divider().overlay(Color.line)
                    }
                }
                if view.youAreHost, lobby, view.botsAllowed {
                    Button("+ Add a bot (dev)") { Task { await client.send("AddBots", AnyEncodable(1)) } }
                        .font(.footnote.weight(.semibold)).tint(Color.textDim)
                }

                ShareLink(item: joinText) { Text("Invite").frame(maxWidth: .infinity) }.buttonStyle(QuietButton())

                if view.youAreHost {
                    if view.phase == .night || view.phase == .day || view.phase == .voting {
                        Button(view.paused ? "Resume" : "Pause") { run(view.paused ? "Unpause" : "Pause") }
                            .buttonStyle(QuietButton())
                    }
                    if !lobby {
                        Button("End game") { confirmEnd = true }.buttonStyle(QuietButton()).foregroundStyle(Color.wolves)
                    }
                    Button("Close room for everyone") { confirmClose = true }.buttonStyle(QuietButton())
                }

                Button("Leave room") {
                    Task { await client.leave() }
                    dismiss()
                }
                .buttonStyle(QuietButton())
                Button("Done") { dismiss() }.buttonStyle(QuietButton())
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

    private var lobby: Bool { view.phase == .lobby }

    private var joinText: String {
        "Join my Nightglass room: \(view.roomCode)" + (client.baseURL.map { " at \($0.absoluteString)/join" } ?? "")
    }

    private func tag(_ s: String) -> some View {
        Text(s).font(.system(size: 11, weight: .semibold)).padding(.horizontal, 7).padding(.vertical, 2)
            .foregroundStyle(Color.textDim).overlay(Capsule().stroke(Color.line))
    }

    private func run(_ method: String) {
        Task {
            if await client.send(method) { dismiss() }
        }
    }
}

// MARK: - What happened

/// What happened: the whole game in plain bullet points, appearing one after another: the deal, each turn of the
/// night (and where moved cards went), the vote, and the end. Opened from the bar after the results.
struct StorySheet: View {
    @Environment(\.dismiss) private var dismiss
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    let view: PlayerView
    @State private var shown = 0

    var body: some View {
        let items = rows
        VStack(spacing: 0) {
            HStack {
                SheetTitle("What happened")
                Spacer()
                Button { dismiss() } label: {
                    Image(systemName: "xmark").font(.system(size: 15, weight: .bold)).frame(width: 36, height: 36)
                        .foregroundStyle(Color.textDim).background(Color.ink3, in: Circle())
                }
                .accessibilityLabel("Close")
            }
            .padding(.horizontal, 20).padding(.top, 16).padding(.bottom, 6)

            ScrollView {
                VStack(alignment: .leading, spacing: 7) {
                    ForEach(Array(items.enumerated()), id: \.offset) { i, row in
                        Group {
                            switch row {
                            case .heading(let text):
                                Text(text.uppercased()).font(.system(size: 12, weight: .bold)).tracking(1)
                                    .foregroundStyle(Color.textFaint).padding(.top, 14)
                            case .line(let text):
                                HStack(alignment: .firstTextBaseline, spacing: 8) {
                                    Text("•").foregroundStyle(Color.textFaint)
                                    Text(text).foregroundStyle(Color.text).fixedSize(horizontal: false, vertical: true)
                                }
                            case .note(let text):
                                HStack(alignment: .firstTextBaseline, spacing: 6) {
                                    Text("→").foregroundStyle(Color.textFaint)
                                    Text(text).font(.subheadline).foregroundStyle(Color.moon).fixedSize(horizontal: false, vertical: true)
                                }
                                .padding(.leading, 14)
                            }
                        }
                        .opacity(i < shown ? 1 : 0)
                        .offset(y: i < shown ? 0 : 6)
                    }
                }
                .frame(maxWidth: 640, alignment: .leading)
                .frame(maxWidth: .infinity)
                .padding(.horizontal, 20)
                .padding(.bottom, 24)
            }
        }
        .background(Color.ink0.ignoresSafeArea())
        .task {
            // One line after another.
            if reduceMotion { shown = items.count; return }
            for i in 1...max(1, items.count) {
                try? await Task.sleep(for: .milliseconds(220))
                withAnimation(.easeOut(duration: 0.35)) { shown = i }
            }
        }
    }

    private enum Row { case heading(String), line(String), note(String) }

    private var rows: [Row] {
        (view.result?.story ?? []).flatMap { section -> [Row] in
            [.heading(section.heading)] + section.lines.map { line in
                line.hasPrefix("→") ? .note(String(line.dropFirst()).trimmingCharacters(in: .whitespaces)) : .line(line)
            }
        }
    }
}
