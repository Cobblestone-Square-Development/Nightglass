// Classic Werewolf: many nights and days. Each night the Werewolves pick a victim, and everyone alive
// (wolves too) answers "Who do you suspect?", so every phone is busy and looks the same across the table.
// Roles stay hidden when players die; everything is revealed at the end.

import SwiftUI

private extension PlayerView {
    var alive: Bool { yourSeat.map { classic?.alive.contains($0) ?? false } ?? false }
    func name(_ seat: Int) -> String { seatNames[safe: seat] ?? "?" }
}

private let twoColumns = [GridItem(.flexible(), spacing: 10), GridItem(.flexible(), spacing: 10)]

struct ClassicNightView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        let c = view.classic!
        let wolves = c.fellowWolves
        VStack(alignment: .leading, spacing: 18) {
            VStack(spacing: 4) {
                Eyebrow("Night \(c.day)")
                Text(wolves != nil ? "The Werewolves hunt" : "The village sleeps").font(.serif(28)).foregroundStyle(Color.moon)
            }
            .frame(maxWidth: .infinity)

            if !view.alive {
                Panel {
                    Eyebrow("You're out", color: .textDim)
                    Text("Watch quietly. No hints, no faces.").foregroundStyle(Color.textDim)
                }
            } else if view.paused {
                Text("The night holds its breath…").foregroundStyle(Color.textDim).frame(maxWidth: .infinity)
            } else {
                if let pack = wolves {
                    victimPicker(c, pack: pack)
                }
                suspectPicker(c)
            }

            if view.youAreHost, view.step?.overdue == true {
                Panel {
                    Text("Someone hasn't answered, or the wolves can't agree.").font(.footnote).foregroundStyle(Color.textDim)
                    Button("End the night") { Task { await client.send("ForceStep") } }.buttonStyle(QuietButton())
                }
            }

            Spacer(minLength: 0)
            if let role = view.startingRole, view.alive { RoleCard(role: role) }
        }
    }

    private func victimPicker(_ c: ClassicInfo, pack: [Int]) -> some View {
        let picks = c.wolfPicks ?? []
        let mine = picks.first { $0.seat == view.yourSeat }?.target
        return Panel {
            Eyebrow("Choose tonight's victim", color: .wolves)
            Text(pack.isEmpty ? "The pack must agree. You hunt alone." : "The pack must agree. Your pack: \(Words.list(pack.map(view.name))).")
                .font(.footnote).foregroundStyle(Color.textDim)
            LazyVGrid(columns: twoColumns, spacing: 10) {
                ForEach(c.alive.filter { $0 != view.yourSeat && !pack.contains($0) }, id: \.self) { seat in
                    let backers = picks.filter { $0.target == seat && $0.seat != view.yourSeat }.map { view.name($0.seat) }
                    ChoiceButton(title: view.name(seat) + (backers.isEmpty ? "" : " · " + backers.joined(separator: ", ")),
                                 selected: mine == seat) {
                        Task { await client.send("ChoosePlayers", AnyEncodable([seat])) }
                    }
                }
            }
        }
    }

    private func suspectPicker(_ c: ClassicInfo) -> some View {
        Panel {
            Eyebrow("Who do you suspect?")
            Text("Everyone answers. At dawn the village sees the count, never who said what.")
                .font(.footnote).foregroundStyle(Color.textDim)
            LazyVGrid(columns: twoColumns, spacing: 10) {
                ForEach(c.alive.filter { $0 != view.yourSeat }, id: \.self) { seat in
                    ChoiceButton(title: view.name(seat), selected: c.yourSuspect == seat) {
                        Task { await client.send("Suspect", AnyEncodable(seat)) }
                    }
                }
            }
            if c.yourSuspect != nil {
                Text("Answered. You can change it until dawn.").font(.footnote).foregroundStyle(Color.textFaint)
                    .frame(maxWidth: .infinity)
            }
        }
    }
}

/// Who died in the night, and the night's suspicions as an anonymous tally.
struct DawnNews: View {
    let dawn: ClassicDawn
    let names: [String]

    var body: some View {
        let top = max(1, dawn.suspicion.map(\.count).max() ?? 1)
        Panel {
            Eyebrow("Dawn · day \(dawn.day)")
            Text(dawn.killed.map { "\(names[safe: $0] ?? "Someone") was killed in the night." } ?? "Nobody died in the night.")
                .font(.serif(20)).foregroundStyle(Color.moon)
            if !dawn.suspicion.isEmpty {
                Text("Who the village suspects").font(.footnote).foregroundStyle(Color.textFaint)
                ForEach(dawn.suspicion, id: \.self) { s in
                    HStack(spacing: 10) {
                        Text(names[safe: s.seat] ?? "?").frame(width: 90, alignment: .leading)
                        GeometryReader { g in
                            ZStack(alignment: .leading) {
                                Capsule().fill(Color.line)
                                Capsule().fill(Color.village).frame(width: g.size.width * CGFloat(s.count) / CGFloat(top))
                            }
                        }
                        .frame(height: 8)
                        Text("\(s.count)").font(.footnote).foregroundStyle(Color.textFaint).frame(width: 22, alignment: .trailing)
                    }
                }
            }
        }
    }
}

struct ClassicDayView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        let c = view.classic!
        VStack(alignment: .leading, spacing: 18) {
            VStack(spacing: 4) {
                Eyebrow("Day \(c.day) · talk it out")
                CountdownText(countdown: view.countdown, urgentMs: 30_000)
                Text("Then a \(view.settings.voteSeconds)-second vote.").font(.footnote).foregroundStyle(Color.textFaint)
            }
            .frame(maxWidth: .infinity)

            if !view.alive {
                Text("You're out. Watch quietly.").foregroundStyle(Color.textDim).frame(maxWidth: .infinity)
            }
            if let dawn = c.dawns.last { DawnNews(dawn: dawn, names: view.seatNames) }

            VStack(alignment: .leading, spacing: 6) {
                Eyebrow("Still in the game", color: .textDim)
                Text(Words.list(c.alive.map { $0 == view.yourSeat ? "you" : view.name($0) }))
                if !c.deaths.isEmpty {
                    Text("Out: " + Words.list(c.deaths.map { "\(view.name($0.seat)) (\($0.byVote ? "voted out, day \($0.day)" : "night \($0.day)"))" }))
                        .font(.footnote).foregroundStyle(Color.textFaint)
                }
            }

            if let role = view.startingRole, view.alive {
                RoleCard(role: role) {
                    if let pack = c.fellowWolves, !pack.isEmpty {
                        Panel { Text("Your pack: \(Words.list(pack.map(view.name)))").foregroundStyle(Color.moon) }
                    }
                }
            }

            Spacer(minLength: 0)
            if view.youAreHost {
                Button("Everyone's ready: vote now") { Task { await client.send("StartVotingNow") } }
                    .buttonStyle(QuietButton())
            }
        }
    }
}

struct ClassicVoteView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        let c = view.classic!
        let revote = c.voteRound == 2
        VStack(alignment: .leading, spacing: 18) {
            VStack(spacing: 4) {
                Eyebrow(revote ? "Revote" : "Vote · day \(c.day)")
                Text(revote ? "A tie: \(Words.list(c.candidates.map(view.name)))" : "Who do you vote out?")
                    .font(.serif(26)).foregroundStyle(Color.moon).multilineTextAlignment(.center)
                CountdownText(countdown: view.countdown, size: 30, urgentMs: 5_000)
            }
            .frame(maxWidth: .infinity)

            if view.alive {
                LazyVGrid(columns: twoColumns, spacing: 10) {
                    ForEach(c.candidates.filter { $0 != view.yourSeat }, id: \.self) { seat in
                        ChoiceButton(title: view.name(seat), selected: view.yourVote == VoteChoice.player(seat), disabled: view.yourVoteLocked) {
                            Task { await client.send("SelectVote", AnyEncodable(VoteChoice.player(seat))) }
                        }
                    }
                }
                ChoiceButton(title: "No one", selected: view.yourVote == VoteChoice.noOne, disabled: view.yourVoteLocked) {
                    Task { await client.send("SelectVote", AnyEncodable(VoteChoice.noOne)) }
                }
            } else {
                Text("You're out. The living vote.").foregroundStyle(Color.textDim).frame(maxWidth: .infinity)
            }

            Spacer(minLength: 0)
            HStack(spacing: 5) {
                ForEach(0..<c.alive.count, id: \.self) { i in
                    Capsule().fill(i < view.lockedCount ? Color.village : Color.line).frame(height: 6)
                }
            }
            .accessibilityLabel("\(view.lockedCount) of \(c.alive.count) locked")

            if view.alive {
                if view.yourVoteLocked {
                    Text("Locked in. Waiting for the others…").foregroundStyle(Color.textDim).frame(maxWidth: .infinity)
                } else {
                    Button("Lock my vote") { Task { await client.send("LockVote") } }
                        .buttonStyle(PrimaryButton())
                        .disabled(view.yourVote == nil || view.yourVote?.kind == .abstain)
                    Text(revote ? "If it ties again, nobody is voted out today." : "A tie goes to a revote between the tied.")
                        .font(.footnote).foregroundStyle(Color.textFaint).frame(maxWidth: .infinity)
                }
            }
        }
    }
}

struct ClassicResultsView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            if let result = view.result, let c = view.classic {
                let won = view.yourSeat.map { result.outcome.winners.contains($0) } ?? false
                VStack(spacing: 6) {
                    Eyebrow("The end · day \(c.day)")
                    Text(view.yourSeat == nil ? "Game over" : won ? "You won" : "You lost")
                        .font(.serif(40)).foregroundStyle(won ? Color.village : Color.moon)
                    Text(Words.winners(result.outcome)).foregroundStyle(Color.textDim)
                }
                .frame(maxWidth: .infinity)

                Panel {
                    Eyebrow("Everyone's card", color: .textDim)
                    ForEach(result.table) { row in
                        let death = c.deaths.first { $0.seat == row.seat }
                        HStack(spacing: 10) {
                            VStack(alignment: .leading, spacing: 2) {
                                HStack(spacing: 6) {
                                    Text(row.name + (row.seat == view.yourSeat ? " (you)" : ""))
                                        .font(.system(size: 16, weight: .semibold))
                                        .foregroundStyle(death == nil ? Color.text : Color.textFaint)
                                    if row.won { Image(systemName: "crown.fill").font(.caption).foregroundStyle(Color.village) }
                                }
                                Text(row.final.name).font(.footnote).foregroundStyle(Color.team(row.final.team))
                            }
                            Spacer()
                            Text(death.map { $0.byVote ? "voted out, day \($0.day)" : "killed, night \($0.day)" } ?? "survived")
                                .font(.footnote).foregroundStyle(Color.textFaint)
                        }
                    }
                }
            }

            Spacer(minLength: 0)
            if view.youAreHost {
                Button("Deal again") { Task { await client.send("StartGame") } }.buttonStyle(PrimaryButton())
                Button("Change the game or players") { Task { await client.send("ReturnToLobby") } }.buttonStyle(QuietButton())
            }
            Button("Leave room") { Task { await client.leave() } }.buttonStyle(QuietButton())
        }
    }
}
