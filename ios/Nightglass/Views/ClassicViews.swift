// Classic Werewolf: many nights and days. Each night the Werewolves pick a victim, and everyone alive (wolves too)
// answers the night's question about the players. The question, the clock and the news are written over the table
// (TableHud); these are the tray's controls.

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
        VStack(alignment: .leading, spacing: 14) {
            if view.alive, !view.paused {
                // The answer, then (wolves only) the victim; fellow wolves' picks show on the names.
                LazyVGrid(columns: twoColumns, spacing: 10) {
                    ForEach(c.alive.filter { $0 != view.yourSeat }, id: \.self) { seat in
                        ChoiceButton(title: view.name(seat), selected: c.yourSuspect == seat) {
                            Task { await client.send("Suspect", AnyEncodable(seat)) }
                        }
                    }
                }
                if let pack = c.fellowWolves {
                    victimPicker(c, pack: pack)
                }
            }
            if view.youAreHost, view.step?.overdue == true {
                Button("End the night") { Task { await client.send("ForceStep") } }.buttonStyle(QuietButton())
            }
        }
    }

    private func victimPicker(_ c: ClassicInfo, pack: [Int]) -> some View {
        let picks = c.wolfPicks ?? []
        let mine = picks.first { $0.seat == view.yourSeat }?.target
        return VStack(alignment: .leading, spacing: 8) {
            Eyebrow("Victim", color: .wolves)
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
}

/// The night question and how many named each player (anonymous). Who died is written over the table.
struct DawnNews: View {
    let dawn: ClassicDawn
    let names: [String]

    var body: some View {
        let top = max(1, dawn.suspicion.map(\.count).max() ?? 1)
        VStack(alignment: .leading, spacing: 8) {
            if let q = dawn.question, !q.isEmpty {
                Text(q).font(.serif(17)).foregroundStyle(Color.textDim)
            }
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

struct ClassicDayView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            if let dawn = view.classic?.dawns.last, !dawn.suspicion.isEmpty {
                DawnNews(dawn: dawn, names: view.seatNames)
            }
            if view.youAreHost {
                Button("Vote now") { Task { await client.send("StartVotingNow") } }.buttonStyle(QuietButton())
            }
        }
    }
}

struct ClassicVoteView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        let c = view.classic!
        VStack(alignment: .leading, spacing: 14) {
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
            }

            HStack(spacing: 5) {
                ForEach(0..<c.alive.count, id: \.self) { i in
                    Capsule().fill(i < view.lockedCount ? Color.village : Color.line).frame(height: 6)
                }
            }
            .accessibilityLabel("\(view.lockedCount) of \(c.alive.count) locked")

            if view.alive {
                if view.yourVoteLocked {
                    Text("Locked in").foregroundStyle(Color.textDim).frame(maxWidth: .infinity)
                } else {
                    Button("Lock my vote") { Task { await client.send("LockVote") } }
                        .buttonStyle(PrimaryButton())
                        .disabled(view.yourVote == nil || view.yourVote?.kind == .abstain)
                }
            }
        }
    }
}

struct ClassicResultsView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView
    /// Everyone's card (tray slid up) rather than the closed tray's host actions.
    var details = false

    var body: some View {
        if !details {
            if view.youAreHost {
                VStack(spacing: 10) {
                    Button("Deal again") { Task { await client.send("StartGame") } }.buttonStyle(PrimaryButton())
                    Button("Change the game or players") { Task { await client.send("ReturnToLobby") } }.buttonStyle(QuietButton())
                }
            }
        } else if let result = view.result, let c = view.classic {
            VStack(alignment: .leading, spacing: 10) {
                ForEach(result.table) { row in
                    let death = c.deaths.first { $0.seat == row.seat }
                    HStack(spacing: 10) {
                        Text(row.final.name).font(.footnote.weight(.semibold)).foregroundStyle(Color.team(row.final.team))
                            .frame(width: 80, alignment: .leading)
                        Text(row.name + (row.seat == view.yourSeat ? " (you)" : ""))
                            .foregroundStyle(death == nil ? Color.text : Color.textFaint)
                        Spacer()
                        if let death {
                            Text(death.byVote ? "voted out, day \(death.day)" : "killed, night \(death.day)")
                                .font(.footnote).foregroundStyle(Color.textFaint)
                        }
                    }
                }
            }
        }
    }
}
