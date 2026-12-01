// The rules, on the home screen. Mirrors HowToPlay.razor in the web app.

import SwiftUI

struct HowToPlay: View {
    @State private var expanded = false

    var body: some View {
        DisclosureGroup(isExpanded: $expanded) { sections.padding(.top, 8) } label: {
            Text("How to play").font(.serif(22)).foregroundStyle(Color.moon)
        }
        .tint(Color.textDim)
    }

    private var sections: some View {
        VStack(alignment: .leading, spacing: 10) {

            section("Getting started", steps: [
                "Everyone plays on their own phone. One person starts a room; the others join with its code.",
                "A TV or laptop can show the table for everyone: the host sets it up in the lobby (web app).",
                "The line at the top tells you what's happening. Your choices are in the tray at the bottom.",
                "Slide the bar up for your card, what you know (?), every role in the game, and settings. Keep your card to yourself.",
            ])

            section("One night", steps: [
                "Everyone gets a card. Three more go face down in the center.",
                "Night: the roles wake one at a time and act on their phones. Everyone else taps along, so nobody can tell who's awake.",
                "Cards can move in the night. You're on the team of the card you end up with, which may not be the one you were dealt.",
                "Day: talk. Claim, bluff, accuse.",
                "Vote for a player or No one, and lock it. Whoever gets the most votes dies; on a tie, everyone tied dies. If No one wins, nobody dies.",
            ], winning: "The village wins if a Werewolf dies, or if nobody holds a Werewolf and nobody dies. The Werewolves win if a player holds a Werewolf and none dies. The Jester wins by dying.")

            section("Classic", steps: [
                "Werewolves and Villagers only. The Werewolves know each other.",
                "Night: the Werewolves agree on someone to kill. Meanwhile everyone answers a question about the players, in secret.",
                "Day: you find out who the Werewolves killed. Talk about your questions and who you named.",
                "Day: talk, then vote someone out, or No one. A tie gets one revote; a second tie spares everyone.",
                "The dead stay quiet. Roles are shown only at the end.",
            ], winning: "The village wins when every Werewolf is out. The Werewolves win when they're as many as everyone else.")

            Group {
                DisclosureGroup {
                    VStack(alignment: .leading, spacing: 8) {
                        ForEach(Self.roles, id: \.self) { role in
                            HStack(alignment: .top, spacing: 12) {
                                Text(role.name).font(.system(size: 15, weight: .semibold)).foregroundStyle(Color.team(role.team))
                                    .frame(width: 120, alignment: .leading)
                                Text(role.summary).font(.subheadline).foregroundStyle(Color.textDim)
                            }
                        }
                    }
                    .padding(.top, 8)
                } label: {
                    Text("Roles").font(.system(size: 16, weight: .semibold)).foregroundStyle(Color.text)
                }
            }
            .modifier(Box())
        }
        .tint(Color.textDim)
    }

    private func section(_ title: String, steps: [String], winning: String? = nil) -> some View {
        DisclosureGroup {
            VStack(alignment: .leading, spacing: 8) {
                ForEach(Array(steps.enumerated()), id: \.offset) { i, step in
                    HStack(alignment: .firstTextBaseline, spacing: 8) {
                        Text("\(i + 1).").foregroundStyle(Color.textFaint).monospacedDigit()
                        Text(step).foregroundStyle(Color.textDim)
                    }
                }
                if let winning {
                    Text(winning).foregroundStyle(Color.text).padding(.top, 4)
                }
            }
            .font(.subheadline)
            .padding(.top, 8)
        } label: {
            Text(title).font(.system(size: 16, weight: .semibold)).foregroundStyle(Color.text)
        }
        .modifier(Box())
    }

    private struct Box: ViewModifier {
        func body(content: Content) -> some View {
            content
                .padding(14)
                .background(Color.ink2, in: RoundedRectangle(cornerRadius: 12))
                .overlay(RoundedRectangle(cornerRadius: 12).stroke(Color.line))
        }
    }

    private static let roles: [RoleId] = [
        .werewolf, .henchman, .wolfShaman, .mimic, .sibling, .seer, .gravedigger, .pickpocket, .meddler, .sleepwalker,
        .nightWatch, .spy, .matchmaker, .hunter, .protector, .villager, .jester, .apprenticeJester,
    ]
}
