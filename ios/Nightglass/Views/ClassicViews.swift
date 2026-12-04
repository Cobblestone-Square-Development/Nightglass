// Classic Werewolf: many nights and days. Each night one Werewolf picks the victim, and everyone else answers their
// own question about the players. The question, the clock and the news are written over the table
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
    /// The choosing Werewolf's tap, before they confirm it.
    @State private var pick: Int?
    /// Your answer to tonight's question, before you submit it.
    @State private var answer: Int?

    var body: some View {
        let c = view.classic!
        VStack(alignment: .leading, spacing: 14) {
            if view.alive, !view.paused {
                if let pack = c.fellowWolves {
                    // One Werewolf chooses (the title says who): a tap picks, the red button confirms, and it's final.
                    victimPicker(c, pack: pack)
                } else {
                    // Everyone else answers their own question, written over the table: tap a name, then Submit.
                    let answered = c.yourSuspect != nil
                    LazyVGrid(columns: twoColumns, spacing: 10) {
                        ForEach(c.alive.filter { $0 != view.yourSeat }, id: \.self) { seat in
                            ChoiceButton(title: view.name(seat), selected: (c.yourSuspect ?? answer) == seat, disabled: answered) {
                                answer = seat
                            }
                        }
                    }
                    if answered {
                        Button("Waiting for other players") {}.buttonStyle(QuietButton()).disabled(true)
                    } else {
                        Button("Submit") {
                            guard let a = answer else { return }
                            Task { if !(await client.send("Suspect", AnyEncodable(a))) { answer = nil } }
                        }
                        .buttonStyle(PrimaryButton())
                        .disabled(answer == nil)
                    }
                }
            }
            if view.youAreHost, view.step?.overdue == true {
                Button("End the night") { Task { await client.send("ForceStep") } }.buttonStyle(QuietButton())
            }
        }
    }

    private func victimPicker(_ c: ClassicInfo, pack: [Int]) -> some View {
        let victim = c.wolfPicks?.first?.target
        let choosing = c.wolfChooser == view.yourSeat && victim == nil
        let shown = victim ?? (choosing ? pick : nil)
        return VStack(spacing: 12) {
            LazyVGrid(columns: twoColumns, spacing: 10) {
                ForEach(c.alive.filter { $0 != view.yourSeat && !pack.contains($0) }, id: \.self) { seat in
                    ChoiceButton(title: view.name(seat), selected: shown == seat, disabled: !choosing, tint: .wolves) {
                        pick = seat
                    }
                }
            }
            if choosing, let p = pick, c.alive.contains(p) {
                Button("Kill \(view.name(p))") {
                    Task { if !(await client.send("ChoosePlayers", AnyEncodable([p]))) { pick = nil } }
                }
                .buttonStyle(KillButton())
            }
        }
        .onChange(of: c.day) { _, _ in pick = nil; answer = nil }
    }
}

struct ClassicDayView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        // The news is written over the table; the night's questions are for talking over, out loud.
        VStack(alignment: .leading, spacing: 14) {
            if view.alive { VoteNow(view: view) }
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

            if view.alive {
                if view.yourVoteLocked {
                    Text("Waiting for other players").foregroundStyle(Color.textDim).frame(maxWidth: .infinity)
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
