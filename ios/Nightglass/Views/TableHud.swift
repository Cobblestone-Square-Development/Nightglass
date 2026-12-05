// Written over the 3D table: only what you need right now. The big title is the same on every phone.
// Mirrors TableHud.razor in the web app.

import SwiftUI

struct TableHud: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        let hud = lines
        let title = hud.0
        let sub = hud.1
        VStack(spacing: 6) {
            if let title {
                Text(title)
                    .font(.serif(view.phase == .lobby ? 44 : 28))
                    .tracking(view.phase == .lobby ? 10 : 0)
                    .foregroundStyle(Color.moon)
                    .multilineTextAlignment(.center)
            }
            if view.phase == .day || view.phase == .voting, !view.paused {
                CountdownText(countdown: view.countdown, size: view.phase == .day && title == nil ? 48 : 30,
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

    private var lines: (String?, String?) {
        let names = view.seatNames
        func name(_ s: Int) -> String { names[safe: s] ?? "?" }
        let me = view.yourSeat
        if view.phase == .lobby { return (view.roomCode, nil) }
        if view.phase != .results, me == nil { return ("Next round", nil) }
        if view.paused { return ("Paused", nil) }

        if let c = view.classic {
            let out: String? = me.map { c.alive.contains($0) } == true ? nil : "You're out"
            switch view.phase {
            case .night where c.fellowWolves != nil && out == nil:
                // One of the pack chooses the kill; the rest see who's choosing, then who dies.
                let victim = c.wolfPicks?.first?.target
                switch (c.wolfChooser, victim) {
                case let (w?, v?) where w == me: return ("You're killing \(name(v))", nil)
                case let (w?, nil) where w == me: return ("Choose who to kill", nil)
                case let (w?, v?): return ("\(name(w)) is killing \(name(v))", nil)
                case let (w?, nil): return ("\(name(w)) chooses tonight", nil)
                default: return ("Who dies tonight?", nil)
                }
            case .night:
                return (c.question, out)
            case .day:
                let news = c.dawns.last.map { d in d.killed.map { "The Werewolves killed \(name($0))" } ?? "Nobody was killed" }
                return ("It's daytime", news)
            case .voting:
                return (c.voteRound == 2 ? "Revote" : "Vote", out)
            case .results:
                guard let r = view.result else { return (nil, nil) }
                return (verdict(r.outcome), Words.winners(r.outcome))
            default:
                return (nil, nil)
            }
        }

        switch view.phase {
        case .night:
            guard let step = view.step else { return (nil, nil) }
            var line: String?
            if let p = view.prompt, p.isDecoy {
                // Not your turn: the mini games are in the bar.
                let acted = client.unread.map { $0.round == view.round && $0.stepIndex == step.index } ?? false
                return (acted ? "Done" : "Stare at your phone it's night time", nil)
            }
            if let p = view.prompt {
                if let acting = p.actingAs, acting != view.startingRole {
                    line = "You wake as \(acting.withArticle) (Mimic). \(Words.instruction(p))"
                } else {
                    line = Words.instruction(p)
                }
            }
            return (Words.stepTitle(step.role), line)
        case .voting:
            return ("Vote", nil)
        case .results:
            guard let r = view.result else { return (nil, nil) }
            return (verdict(r.outcome), Words.winners(r.outcome))
        case .unknown:
            return ("Update the app", nil)
        default:
            return (nil, nil)
        }
    }

    private func verdict(_ o: Outcome) -> String {
        guard let me = view.yourSeat else { return "Game over" }
        return o.winners.contains(me) ? "You won" : "You lost"
    }
}
