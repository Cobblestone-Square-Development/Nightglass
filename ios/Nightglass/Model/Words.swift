// Role facts and all player-facing wording, mirroring src/Nightglass.Engine/Roles.cs and
// src/Nightglass.Web/Services/Text.cs so the iOS app says exactly what the web app says.

import Foundation

extension RoleId {
    var name: String {
        switch self {
        case .nightWatch: return "Night Watch"
        case .wolfShaman: return "Wolf Shaman"
        case .apprenticeJester: return "Apprentice Jester"
        case .unknown: return "Unknown role"
        default: return rawValue
        }
    }

    var team: Team {
        switch self {
        case .werewolf, .henchman, .wolfShaman: return .wolves
        case .jester, .apprenticeJester: return .solo
        default: return .village
        }
    }

    var summary: String {
        switch self {
        case .mimic: return "Copy another player's role."
        case .werewolf: return "See the other Werewolves."
        case .henchman: return "See the Werewolves; they don't see you."
        case .sibling: return "See the other Sibling."
        case .seer: return "Look at one other player's card."
        case .gravedigger: return "Look at two center cards."
        case .pickpocket: return "Look at a card, then choose whether to take it."
        case .meddler: return "Swap two other players' cards."
        case .sleepwalker: return "Your card swaps with a random player's."
        case .nightWatch: return "Last to wake: look at any one card."
        case .hunter: return "If you die, your vote target dies too."
        case .jester: return "You win only if you die."
        case .villager: return "No ability."
        case .spy: return "Wake with the Werewolves, who think you're one of them."
        case .wolfShaman: return "See the Werewolves, and which of them is the Spy."
        case .apprenticeJester: return "See the Jester; win if they do."
        case .matchmaker: return "Bind two cards: if one's holder dies, so does the other's."
        case .protector: return "The player you vote for can't die."
        case .weathervane: return "Every other player's card moves one seat around the table."
        case .unknown: return ""
        }
    }

    /// How the role wins (one night). Mirrors RoleDefinition.WinCondition.
    var winCondition: String {
        switch self {
        case .mimic: return "Same as the role you copied."
        case .werewolf: return "Wolves win if a player is a Werewolf and no Werewolf dies."
        case .henchman: return "Win with the wolves. If no player is a Werewolf, you win if someone not on the wolf team dies."
        case .pickpocket: return "Depends on the card you end with."
        case .sleepwalker: return "Depends on the card you end with."
        case .jester: return "Win if you die."
        case .wolfShaman: return "Win with the wolves. If no player is a Werewolf, you win if someone not on the wolf team dies."
        case .apprenticeJester: return "Win if the Jester dies. If no player holds the Jester, win if you die."
        case .unknown: return ""
        default: return "Village wins if a Werewolf dies, or if no player is a Werewolf and nobody dies."
        }
    }

    /// Every role, in the order the web app lists them.
    static let everyRole: [RoleId] = [
        .werewolf, .henchman, .wolfShaman, .mimic, .sibling, .seer, .gravedigger, .pickpocket, .meddler, .weathervane,
        .sleepwalker, .nightWatch, .spy, .matchmaker, .hunter, .protector, .villager, .jester, .apprenticeJester,
    ]

    var withArticle: String {
        switch self {
        case .sibling: return "a Sibling"
        case .werewolf: return "a Werewolf"
        case .villager: return "a Villager"
        default: return "the \(name)"
        }
    }
}

enum Words {
    static let centerCards = 3

    static func stepTitle(_ role: RoleId) -> String {
        switch role {
        case .werewolf: return "The Werewolves wake"
        case .sibling: return "The Siblings wake"
        default: return "The \(role.name) wakes"
        }
    }

    static func list(_ items: [String]) -> String {
        switch items.count {
        case 0: return ""
        case 1: return items[0]
        default: return items.dropLast().joined(separator: ", ") + " and " + items.last!
        }
    }

    /// "The village wins." / "The werewolves and the Jester win." / "Nobody wins this time."
    static func winners(_ outcome: Outcome) -> String {
        var parts: [String] = []
        if outcome.winningTeams.contains(.village) { parts.append("the village") }
        if outcome.winningTeams.contains(.wolves) { parts.append("the werewolves") }
        // Solo roles win one by one, so name them.
        let solo = Set(outcome.winners.compactMap { outcome.finalPlayerRoles[safe: $0] }.filter { $0.team == .solo })
        parts += solo.map(\.name).sorted().map { "the \($0)" }
        guard !parts.isEmpty else { return "Nobody wins this time." }
        let sentence = list(parts)
        let plural = parts.count > 1 || parts[0] == "the werewolves"
        return sentence.prefix(1).uppercased() + sentence.dropFirst() + (plural ? " win." : " wins.")
    }

    /// Deaths and saves in the order they happened: "Sam is voted out", "Ben is saved by the Protector, Kim".
    static func fates(_ r: ResultInfo, names: [String]) -> [String] {
        func n(_ s: Int) -> String { names[safe: s] ?? "Someone" }
        let died = r.deaths.map { d -> (Int, String) in
            switch (d.cause, d.causedBy) {
            case (.hunter, let by?): return (d.sequence, "\(n(d.seat)) is taken down by the Hunter, \(n(by))")
            case (.bond, let by?): return (d.sequence, "\(n(d.seat)) is bound to \(n(by)) and dies with them")
            case (.wolves, _): return (d.sequence, "\(n(d.seat)) is killed by the Werewolves")
            case (.vote, _): return (d.sequence, "\(n(d.seat)) is voted out")
            default: return (d.sequence, "\(n(d.seat)) dies")
            }
        }
        let saved = (r.saves ?? []).map { ($0.sequence, "\(n($0.seat)) is saved by the Protector, \(n($0.protector))") }
        return (died + saved).sorted { $0.0 < $1.0 }.map { $0.1 }
    }

    static func clock(ms: Int64) -> String {
        let total = Int((Double(max(0, ms)) / 1000).rounded(.up))
        return String(format: "%d:%02d", total / 60, total % 60)
    }

    static func slot(_ slot: SlotRef, names: [String], me: Int?) -> String {
        if slot.kind == .center { return "Center card \(slot.index + 1)" }
        if slot.index == me { return "Your card" }
        return "\(names[safe: slot.index] ?? "Someone")'s card"
    }

    /// What the phone tells the acting player to do.
    static func instruction(_ p: Prompt) -> String {
        if p.kind == .pickpocketDecide { return "Take their card, or keep yours?" }
        switch p.actingAs {
        case .mimic: return "Choose a player. You'll become their role."
        case .werewolf where p.blind: return "There's more than one Werewolf: you see your fellow wolves instead of a center card. Tap any center card to carry on."
        case .werewolf: return "You're the only Werewolf. You may look at one center card."
        case .spy: return "Remember the Werewolves: they think you're one of them. Tap any center card to carry on (you won't see it)."
        case .wolfShaman: return "Remember the Werewolves and the Spy, then tap Got it."
        case .apprenticeJester: return "Remember the Jester, then tap Got it."
        case .matchmaker: return "Choose two players whose cards to bind, yourself included if you like. If one card's holder dies, so does the other's."
        case .henchman: return "Remember the Werewolves, then tap Got it."
        case .sibling: return "Remember your Sibling, then tap Got it."
        case .seer: return "Choose a player to look at."
        case .gravedigger: return "Choose two center cards to look at."
        case .pickpocket: return "Choose a player. You'll see their card, then decide whether to take it."
        case .meddler: return "Choose two other players to swap."
        case .weathervane: return "Turn the wind: every other player's card moves one seat that way around the table. Yours stays put."
        case .sleepwalker: return "Tap to sleepwalk. Your card will swap with someone's."
        case .nightWatch: return "Choose any card to look at, yours included."
        default: return ""
        }
    }

    /// One line of "your night", in the second person. Nil for events with nothing to say.
    static func describe(_ e: GameEvent, names: [String], me: Int?) -> String? {
        func n(_ seat: Int) -> String { seat == me ? "you" : (names[safe: seat] ?? "someone") }
        func ns(_ seats: [Int]) -> String { list(seats.map(n)) }
        switch e {
        case .roleDealt(_, let role): return "You were dealt \(role.withArticle)."
        case .mimicCopied(let target, let copied): return "You copied \(n(target)). You are now \(copied.withArticle)."
        case .werewolvesWoke(let others) where others.isEmpty: return "You are the only Werewolf."
        case .werewolvesWoke(let others): return "\(others.count == 1 ? "Your fellow wolf" : "Your fellow wolves"): \(ns(others))."
        case .henchmanSawWolves(let wolves) where wolves.isEmpty: return "No players woke as Werewolves."
        case .henchmanSawWolves(let wolves): return "The Werewolves: \(ns(wolves))."
        case .siblingsWoke(let others) where others.isEmpty: return "You woke alone. The other Sibling is in the center."
        case .siblingsWoke(let others): return "Your Sibling: \(ns(others))."
        case .spyWoke(let wolves) where wolves.isEmpty: return "No Werewolves woke. None are among the players."
        case .spyWoke(let wolves): return "The Werewolves: \(ns(wolves)). They think you're one of them."
        case .shamanSaw(let wolves, let spies):
            return (wolves.isEmpty ? "No players woke as Werewolves." : "The Werewolves: \(ns(wolves)).")
                + (spies.isEmpty ? " There's no Spy among the players." : " The Spy: \(ns(spies)).")
        case .apprenticeSawJester(let jesters) where jesters.isEmpty:
            return "Nobody was dealt the Jester. Unless a player ends up with it, you are the Jester: win by dying."
        case .apprenticeSawJester(let jesters): return "The Jester: \(ns(jesters))."
        case .playersBound(let a, let b) where a == me || b == me:
            return "You bound your card to \(names[safe: a == me ? b : a] ?? "someone")'s. If one card's holder dies, so does the other's."
        case .playersBound(let a, let b):
            return "You bound \(names[safe: a] ?? "someone")'s and \(names[safe: b] ?? "someone")'s cards. If one card's holder dies, so does the other's."
        case .cardViewed(let slot, let seen): return "\(Words.slot(slot, names: names, me: me)): \(seen.name)."
        case .cardsSwapped(let a, let b):
            if a.kind == .player, b.kind == .player, a.index == me || b.index == me {
                return "You swapped cards with \(n(a.index == me ? b.index : a.index))."
            }
            return "You swapped \(names[safe: a.index] ?? "someone")'s and \(names[safe: b.index] ?? "someone")'s cards."
        case .windTurned(let clockwise):
            return "You turned the wind \(clockwise ? "clockwise" : "counter-clockwise"). Every other player's card moved one seat."
        case .sleepwalked: return "You sleepwalked. Your card swapped with someone's."
        case .pickpocketKept: return "You kept your own card."
        case .actionSkipped(let forced): return forced ? "You ran out of time." : "You chose not to act."
        case .other: return nil
        }
    }
}

extension Array {
    subscript(safe i: Int) -> Element? { indices.contains(i) ? self[i] : nil }
}
