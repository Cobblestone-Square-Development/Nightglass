// The instructions, written over the 3D table: where we are, what to do right now, and the clock. The controls sit
// in the tray at the bottom (GameScreen). The big title is the same on every phone; only the line under it is
// personal. Mirrors TableHud.razor in the web app.

import SwiftUI

struct TableHud: View {
    let view: PlayerView

    var body: some View {
        let (eyebrow, title, sub) = lines
        VStack(spacing: 6) {
            if let eyebrow { Eyebrow(eyebrow) }
            if let title {
                Text(title)
                    .font(.serif(view.phase == .lobby ? 44 : 28))
                    .tracking(view.phase == .lobby ? 10 : 0)
                    .foregroundStyle(Color.moon)
                    .multilineTextAlignment(.center)
            }
            if view.phase == .night, view.classic == nil, let step = view.step {
                StepDots(index: step.index, count: step.count)
            }
            if view.phase == .day || view.phase == .voting {
                CountdownText(countdown: view.countdown, size: view.phase == .day ? 48 : 30,
                              urgentMs: view.phase == .day ? 30_000 : 5_000)
            }
            if let sub {
                Text(sub).font(.subheadline).foregroundStyle(Color.text.opacity(0.9)).multilineTextAlignment(.center)
            }
        }
        .frame(maxWidth: .infinity)
        .shadow(color: .black.opacity(0.9), radius: 10)
        .shadow(color: .black.opacity(0.7), radius: 2)
        .accessibilityElement(children: .combine)
    }

    private var lines: (String?, String?, String?) {
        let names = view.seatNames
        func name(_ s: Int) -> String { names[safe: s] ?? "?" }
        let me = view.yourSeat
        if view.phase != .lobby, view.phase != .results, me == nil {
            return ("Watching", "A game is under way", "You'll be dealt in next round.")
        }
        if view.paused, view.phase != .lobby { return ("Paused", "The host paused the game", nil) }

        if let c = view.classic {
            let alive = me.map { c.alive.contains($0) } ?? false
            let out: String? = alive ? nil : "You're out. Watch quietly: no hints, no faces."
            let dawn = c.dawns.last
            switch view.phase {
            case .night:
                return ("Night \(c.day) · the Werewolves hunt", c.question,
                        out ?? "Everyone answers in secret. At dawn the village sees the count, never who said what.")
            case .day:
                let news = dawn.map { d in d.killed.map { "\(name($0)) was killed in the night." } ?? "Nobody died in the night." }
                return ("Day \(c.day) · talk it out", nil, out ?? news)
            case .voting where c.voteRound == 2:
                return ("Revote", "\(Words.list(c.candidates.map(name))): one of them?", out ?? "If it ties again, nobody is voted out today.")
            case .voting:
                return ("Vote · day \(c.day)", "Who do you vote out?", out ?? "A tie goes to a revote between the tied.")
            case .results:
                guard let r = view.result else { return (nil, nil, nil) }
                return ("The end · day \(c.day)", verdict(r.outcome), Words.winners(r.outcome))
            default:
                return (nil, nil, nil)
            }
        }

        switch view.phase {
        case .lobby:
            let n = view.players.count
            let host = view.players.first { $0.isHost }?.name ?? "the host"
            return ("Room code", view.roomCode,
                    "\(n) \(n == 1 ? "player" : "players") at the table · " + (view.youAreHost ? "deal when everyone's in" : "waiting for \(host) to deal"))
        case .night:
            guard let step = view.step else { return (nil, nil, nil) }
            let line: String
            if let p = view.prompt {
                if p.isDecoy {
                    line = "Not your turn. Tap along anyway, so nobody can tell who's awake."
                } else if let acting = p.actingAs, acting != view.startingRole {
                    line = "You wake as \(acting.withArticle) (Mimic). \(Words.instruction(p))"
                } else {
                    line = Words.instruction(p)
                }
            } else {
                line = "The night holds its breath…"
            }
            return ("Night · \(step.index + 1) of \(step.count)", Words.stepTitle(step.role), line)
        case .day:
            return ("Day · talk it out", nil, "Then a \(view.settings.voteSeconds)-second vote. Choose wisely.")
        case .voting:
            return ("Vote", "Who do you kill?", "When time runs out, your current choice locks.")
        case .results:
            guard let r = view.result else { return (nil, nil, nil) }
            return ("Dawn · round \(view.round)", verdict(r.outcome), Words.winners(r.outcome))
        case .unknown:
            return (nil, "Update the app to keep playing.", nil)
        }
    }

    private func verdict(_ o: Outcome) -> String {
        guard let me = view.yourSeat else { return "Game over" }
        return o.winners.contains(me) ? "You won" : "You lost"
    }
}
