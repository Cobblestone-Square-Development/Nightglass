// Day (talk it out), the vote, and dawn (results).

import SwiftUI

struct DayView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            VStack(spacing: 4) {
                Eyebrow("Day · talk it out")
                CountdownText(countdown: view.countdown, urgentMs: 30_000)
                Text("Then a \(view.settings.voteSeconds)-second vote. Choose wisely.").font(.footnote).foregroundStyle(Color.textFaint)
            }
            .frame(maxWidth: .infinity)

            let held = client.heldLines(view, onlyAfterStep: false)
            if !held.isEmpty {
                // The last night step can end the moment after you act: keep what you saw up until you've read it.
                HeldResults(lines: held) { client.readResults() }
            }

            if let role = view.startingRole {
                RoleCard(role: role, hint: "Hold to see your night") {
                    Panel {
                        Eyebrow("Your night", color: .textDim)
                        ForEach(lines, id: \.self) { Text($0).foregroundStyle(Color.moon) }
                        Text("This is the card you were dealt. It may have moved since.").font(.footnote).foregroundStyle(Color.textFaint)
                    }
                }
            }

            VStack(alignment: .leading, spacing: 8) {
                Eyebrow("In this game", color: .textDim)
                RoleChips(roles: view.roster)
                Eyebrow("Night order", color: .textDim).padding(.top, 6)
                RoleChips(roles: view.nightOrder)
            }

            Spacer(minLength: 0)
            if view.youAreHost {
                Button("Everyone's ready: vote now") { Task { await client.send("StartVotingNow") } }
                    .buttonStyle(QuietButton())
            }
        }
    }

    private var lines: [String] {
        view.knowledge.compactMap { Words.describe($0.event, names: view.seatNames, me: view.yourSeat) }
    }
}

struct VoteView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            VStack(spacing: 4) {
                Eyebrow("Vote")
                Text("Who do you kill?").font(.serif(28)).foregroundStyle(Color.moon)
                CountdownText(countdown: view.countdown, size: 30, urgentMs: 5_000)
            }
            .frame(maxWidth: .infinity)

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

            Spacer(minLength: 0)

            HStack(spacing: 5) {
                ForEach(view.seatNames.indices, id: \.self) { i in
                    Capsule().fill(i < view.lockedCount ? Color.village : Color.line).frame(height: 6)
                }
            }
            .accessibilityLabel("\(view.lockedCount) of \(view.seatNames.count) locked")

            if view.yourVoteLocked {
                Text("Locked in. Waiting for the others…").foregroundStyle(Color.textDim).frame(maxWidth: .infinity)
            } else {
                Button("Lock my vote") { Task { await client.send("LockVote") } }
                    .buttonStyle(PrimaryButton())
                    .disabled(view.yourVote == nil || view.yourVote?.kind == .abstain)
                Text("When time runs out, your current choice locks automatically.")
                    .font(.footnote).foregroundStyle(Color.textFaint).frame(maxWidth: .infinity)
            }
        }
    }
}

struct ResultsView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            if let result = view.result {
                let won = view.yourSeat.map { result.outcome.winners.contains($0) } ?? false
                VStack(spacing: 6) {
                    Eyebrow("Dawn · round \(view.round)")
                    Text(view.yourSeat == nil ? "Game over" : won ? "You won" : "You lost")
                        .font(.serif(40)).foregroundStyle(won ? Color.village : Color.moon)
                    Text(Words.winners(result.outcome)).foregroundStyle(Color.textDim)
                    let fates = Words.fates(result, names: view.seatNames)
                    Text(fates.isEmpty ? "Nobody died." : fates.joined(separator: ". ") + ".")
                        .multilineTextAlignment(.center).foregroundStyle(Color.text)
                }
                .frame(maxWidth: .infinity)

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

            Spacer(minLength: 0)
            if view.youAreHost {
                Button("Play again") { Task { await client.send("ReturnToLobby") } }.buttonStyle(PrimaryButton())
            }
            Button("Leave room") { Task { await client.leave() } }.buttonStyle(QuietButton())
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
