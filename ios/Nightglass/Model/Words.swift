// Role facts and all player-facing wording, mirroring src/Nightglass.Engine/Roles.cs and
// src/Nightglass.Web/Services/Text.cs so the iOS app says exactly what the web app says.

import Foundation

extension RoleId {
    var name: String {
        switch self {
        case .nightWatch: return "Night Watch"
        case .unknown: return "Unknown role"
        default: return rawValue
        }
    }

    var team: Team {
        switch self {
        case .werewolf, .henchman: return .wolves
        case .jester: return .solo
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
        case .unknown: return ""
        }
    }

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
    static func winners(_ teams: [Team]) -> String {
        guard !teams.isEmpty else { return "Nobody wins this time." }
        let parts = teams.map { t -> String in
            switch t {
            case .village: return "the village"
            case .wolves: return "the werewolves"
            default: return "the Jester"
            }
        }
        let sentence = list(parts)
        let plural = teams.count > 1 || teams[0] == .wolves
        return sentence.prefix(1).uppercased() + sentence.dropFirst() + (plural ? " win." : " wins.")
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
        case .werewolf where p.blind: return "Remember your fellow wolves. Tap any center card to carry on (you won't see it)."
        case .werewolf: return "You're the only Werewolf. You may look at one center card."
        case .henchman: return "Remember the Werewolves, then tap Got it."
        case .sibling: return "Remember your Sibling, then tap Got it."
        case .seer: return "Choose a player to look at."
        case .gravedigger: return "Choose two center cards to look at."
        case .pickpocket: return "Choose a player. You'll see their card, then decide whether to take it."
        case .meddler: return "Choose two other players to swap."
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
        case .cardViewed(let slot, let seen): return "\(Words.slot(slot, names: names, me: me)): \(seen.name)."
        case .cardsSwapped(let a, let b):
            if a.kind == .player, b.kind == .player, a.index == me || b.index == me {
                return "You swapped cards with \(n(a.index == me ? b.index : a.index))."
            }
            return "You swapped \(names[safe: a.index] ?? "someone")'s and \(names[safe: b.index] ?? "someone")'s cards."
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
