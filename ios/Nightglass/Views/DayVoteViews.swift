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

struct ResultsView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView
    /// The review (tray slid up) rather than the closed tray's host actions.
    var details = false
    /// Opens What happened (the whole night, full screen).
    var onStory: () -> Void = {}

    var body: some View {
        if !details {
            // The bar stays small: who died, What happened (it also opens by itself), and the host's next step.
            VStack(spacing: 10) {
                if let result = view.result {
                    let fates = Words.fates(result, names: view.seatNames)
                    Text(fates.isEmpty ? "Nobody died." : fates.joined(separator: ". ") + ".")
                        .font(.system(size: 16, weight: .semibold)).foregroundStyle(Color.moon)
                        .multilineTextAlignment(.center).frame(maxWidth: .infinity)
                    if view.youAreHost {
                        Button("What happened", action: onStory).buttonStyle(QuietButton())
                    } else {
                        Button("What happened", action: onStory).buttonStyle(PrimaryButton())
                    }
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
                Text("Waiting for other players")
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
