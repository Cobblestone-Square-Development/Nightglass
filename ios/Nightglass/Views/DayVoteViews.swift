// Day (talk it out), the vote, and dawn (results).

import SwiftUI

struct DayView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        VStack(spacing: 14) {
            let held = client.heldLines(view, onlyAfterStep: false)
            if !held.isEmpty {
                // The last night step can end the moment after you act: keep what you saw up until you've read it.
                HeldResults(lines: held) { client.readResults() }
            }
            if view.yourSeat != nil { VoteNow(view: view) }
        }
    }
}

struct VoteView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            LazyVGrid(columns: [GridItem(.flexible(), spacing: 10), GridItem(.flexible(), spacing: 10)], spacing: 10) {
                ForEach(view.seatNames.indices, id: \.self) { seat in
                    if seat != view.yourSeat {
                        ChoiceButton(title: view.seatNames[seat], selected: view.yourVote == VoteChoice.player(seat), disabled: view.yourVoteLocked) {
                            Task { await client.send("SelectVote", AnyEncodable(VoteChoice.player(seat))) }
                        }
                    }
                }
            }
            ChoiceButton(title: "No one", selected: view.yourVote == VoteChoice.noOne, disabled: view.yourVoteLocked) {
                Task { await client.send("SelectVote", AnyEncodable(VoteChoice.noOne)) }
            }

            HStack(spacing: 5) {
                ForEach(view.seatNames.indices, id: \.self) { i in
                    Capsule().fill(i < view.lockedCount ? Color.village : Color.line).frame(height: 6)
                }
            }
            .accessibilityLabel("\(view.lockedCount) of \(view.seatNames.count) locked")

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

struct ResultsView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView
    /// The review (tray slid up) rather than the closed tray's host actions.
    var details = false

    var body: some View {
        if !details {
            // The bar: what happened in the night, one line per action, then who died.
            VStack(alignment: .leading, spacing: 12) {
                if let result = view.result {
                    ForEach(Array((result.story ?? []).enumerated()), id: \.offset) { i, line in
                        HStack(alignment: .firstTextBaseline, spacing: 8) {
                            Text("\(i + 1).").foregroundStyle(Color.textFaint).monospacedDigit()
                            Text(line).foregroundStyle(Color.text)
                        }
                    }
                    Divider().overlay(Color.line)
                    let fates = Words.fates(result, names: view.seatNames)
                    Text(fates.isEmpty ? "Nobody died." : fates.joined(separator: ". ") + ".")
                        .font(.system(size: 16, weight: .semibold)).foregroundStyle(Color.moon)
                }
                if view.youAreHost {
                    Button("Deal again") { Task { await client.send("StartGame") } }.buttonStyle(PrimaryButton())
                    Button("Change roles or players") { Task { await client.send("ReturnToLobby") } }.buttonStyle(QuietButton())
                }
            }
        } else if let result = view.result {
            VStack(alignment: .leading, spacing: 14) {
                Panel {
                    ForEach(result.table) { row in
                        HStack(spacing: 10) {
                            VStack(alignment: .leading, spacing: 2) {
                                HStack(spacing: 6) {
                                    Text(row.name + (row.seat == view.yourSeat ? " (you)" : ""))
                                        .font(.system(size: 16, weight: .semibold))
                                        .strikethrough(row.died)
                                        .foregroundStyle(row.died ? Color.textFaint : Color.text)
                                    if row.won { Image(systemName: "crown.fill").font(.caption).foregroundStyle(Color.village) }
                                }
                                Text(row.starting == row.final ? row.final.name : "\(row.starting.name) → \(row.final.name)")
                                    .font(.footnote).foregroundStyle(Color.team(row.final.team))
                            }
                            Spacer()
                            Text(vote(row.vote)).font(.footnote).foregroundStyle(Color.textFaint)
                        }
                    }
                }
            }
        }
    }

    private func vote(_ v: VoteChoice) -> String {
        switch v.kind {
        case .player: return "→ \(view.seatNames[safe: v.seat] ?? "?")"
        case .noOne: return "→ no one"
        case .abstain: return "didn't vote"
        }
    }
}

/// By day, anyone can ask to vote now; the vote starts once everyone still in has. The host can start it straight away.
struct VoteNow: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        if view.youAreReady == true {
            VStack(spacing: 8) {
                Text("Vote now · \(view.readyCount ?? 0) / \(view.classic?.alive.count ?? view.seatNames.count)")
                    .foregroundStyle(Color.textDim).frame(maxWidth: .infinity, minHeight: 48)
                if view.youAreHost {
                    Button("Start now") { Task { await client.send("StartVotingNow") } }
                        .font(.footnote.weight(.semibold)).tint(Color.textDim)
                }
            }
        } else {
            Button("Vote now") { Task { await client.send("Ready") } }.buttonStyle(QuietButton())
        }
    }
}
