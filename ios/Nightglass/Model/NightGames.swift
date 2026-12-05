// The mini games on a phone that isn't up at night, mirroring src/Nightglass.Web/Services/NightGames.cs. They run
// entirely on the phone: nothing here is ever sent to the server. The state outlives the screen, so a game is where
// you left it after your own turn.

import Combine
import CoreGraphics
import Foundation

/// A whole number from 0 up to, not including, the one given.
typealias Roll = (Int) -> Int

private let systemRoll: Roll = { Int.random(in: 0..<$0) }

/// Hand cricket, one wicket each: matching numbers is out, anything else scores for whoever is batting.
@MainActor
final class HandCricket: ObservableObject {
    private let roll: Roll
    private let now: () -> Date
    private var endedAt = Date.distantPast

    @Published private(set) var yourInnings = true
    @Published private(set) var score = 0
    /// What they need to pass you, while they're batting.
    @Published private(set) var target: Int?
    @Published private(set) var over = false
    @Published private(set) var yours: Int?
    @Published private(set) var theirs: Int?

    init(roll: @escaping Roll = systemRoll, now: @escaping () -> Date = Date.init) {
        self.roll = roll
        self.now = now
    }

    var result: String? {
        guard over, let target else { return nil }
        return score >= target ? "you lose" : score < target - 1 ? "you win" : "tie"
    }

    func play(_ number: Int) {
        if over {
            if now().timeIntervalSince(endedAt) < 1 { return }   // a quick extra tap keeps the result
            (yourInnings, score, target, over) = (true, 0, nil, false)
        }
        let them = roll(6) + 1
        (yours, theirs) = (number, them)
        if number == them {
            if yourInnings { (target, score, yourInnings) = (score + 1, 0, false) } else { over = true }
        } else {
            score += yourInnings ? number : them
            if !yourInnings, let target, score >= target { over = true }
        }
        if over { endedAt = now() }
    }
}

/// Rock, paper, scissors, lizard, Spock.
@MainActor
final class HandShapes: ObservableObject {
    struct Hand {
        let name: String
        let icon: String
        let beats: [String]
    }

    static let all = [
        Hand(name: "rock", icon: "🪨", beats: ["scissors", "lizard"]),
        Hand(name: "paper", icon: "📄", beats: ["rock", "spock"]),
        Hand(name: "scissors", icon: "✂️", beats: ["paper", "lizard"]),
        Hand(name: "lizard", icon: "🦎", beats: ["paper", "spock"]),
        Hand(name: "spock", icon: "🖖", beats: ["rock", "scissors"]),
    ]

    private let roll: Roll

    @Published private(set) var wins = 0
    @Published private(set) var losses = 0
    @Published private(set) var yours: Int?
    @Published private(set) var theirs: Int?
    @Published private(set) var result: String?

    init(roll: @escaping Roll = systemRoll) {
        self.roll = roll
    }

    func throwHand(_ hand: Int) {
        let them = roll(Self.all.count)
        (yours, theirs) = (hand, them)
        result = hand == them ? "tie" : Self.all[hand].beats.contains(Self.all[them].name) ? "you win" : "you lose"
        if result == "you win" { wins += 1 }
        if result == "you lose" { losses += 1 }
    }
}

/// The vanishing card: five go in, one burns, four come out. None of the four was there before, but each is a near
/// miss for one that was (same rank in another suit, or same suit one rank over).
@MainActor
final class CardTrick: ObservableObject {
    private static let ranks: [Character] = ["J", "Q", "K"]
    private static let suits: [Character] = ["♠", "♥", "♣", "♦"]
    private static let faces: [String] = suits.flatMap { s in ranks.map { r in String([r, s]) } }

    private let roll: Roll
    private let sleep: Sleep
    private var four: [String] = []

    @Published private(set) var cards: [String] = []
    @Published private(set) var faceUp: [Bool] = []
    @Published private(set) var say = ""
    @Published private(set) var round = 0
    @Published private(set) var performing = false
    @Published private(set) var revealed = false
    @Published private(set) var gathered = false
    @Published private(set) var shuffling = false
    @Published private(set) var burning: Int?

    /// `sleep` waits between the steps of the trick.
    init(roll: @escaping Roll = systemRoll, sleep: @escaping Sleep = systemSleep) {
        self.roll = roll
        self.sleep = sleep
        deal()
    }

    static func nearMiss(_ a: String, _ b: String) -> Bool {
        guard a != b, let ar = a.first, let br = b.first, let i = ranks.firstIndex(of: ar), let j = ranks.firstIndex(of: br)
        else { return false }
        return ar == br || (a.last == b.last && abs(i - j) == 1)
    }

    func deal() {
        let (five, standIns) = pick()
        four = standIns
        cards = five
        faceUp = five.map { _ in false }
        say = "memorise a card. don't forget it"
        (revealed, burning) = (false, nil)
        round += 1
    }

    func flip(_ card: Int) {
        if !performing, !revealed { faceUp[card].toggle() }
    }

    /// Nothing makes you turn the cards over first.
    func perform() async {
        if performing || revealed { return }
        performing = true
        faceUp = faceUp.map { _ in false }

        await step(0) { self.say = "don't forget your card" }
        await step(1400) { self.gathered = true }
        await step(500) { (self.say, self.shuffling) = ("shuffling. hold on to your card", true) }
        await step(1400) { self.say = "still remember it?" }
        await step(1400) { (self.say, self.shuffling, self.gathered) = ("don't you dare forget it", false, false) }
        await step(1600) { (self.say, self.burning) = ("seriously. remember your card", self.roll(self.cards.count)) }
        await step(2100) {
            self.cards = self.four
            self.faceUp = self.four.map { _ in true }
            self.say = "look, we made your card disappear"
            (self.burning, self.performing, self.revealed) = (nil, false, true)
            self.round += 1
        }
    }

    private func step(_ afterMs: Int, _ apply: () -> Void) async {
        if afterMs > 0 { await sleep(afterMs) }
        apply()
    }

    // Picks the five and their four stand-ins, dealing again if some card has no stand-in left.
    private func pick() -> ([String], [String]) {
        while true {
            let five = Array(shuffled(Self.faces).prefix(5))
            var standIns: [String] = []
            for card in shuffled(five).prefix(4) {
                let other = shuffled(Self.faces).first { !five.contains($0) && !standIns.contains($0) && Self.nearMiss($0, card) }
                if let other { standIns.append(other) }
            }
            if standIns.count == 4 { return (five, shuffled(standIns)) }
        }
    }

    private func shuffled(_ cards: [String]) -> [String] {
        var a = cards
        for i in stride(from: a.count - 1, to: 0, by: -1) { a.swapAt(i, roll(i + 1)) }
        return a
    }
}

/// Impossible hangman. There is no secret word: every word that still fits stays in play, and each guess is answered in
/// a way that leaves no way to force a win. A letter is given out whenever that's safe, for hope.
@MainActor
final class Hangman: ObservableObject {
    static let startingLives = 3

    private let roll: Roll
    private var words: [[UInt8]] = []
    private var pattern: [UInt8] = []

    @Published private(set) var lives = Hangman.startingLives
    @Published private(set) var guessed: Set<Character> = []
    /// The blanks, or the "answer" once you've lost.
    @Published private(set) var shown = ""
    @Published private(set) var result: String?

    var candidates: [String] { words.map(Self.text) }

    init(roll: @escaping Roll = systemRoll) {
        self.roll = roll
        newGame()
    }

    func newGame() {
        words = Self.words(length: roll(2) == 0 ? 4 : 5).map { Array($0.utf8) }
        pattern = words[0].map { _ in UInt8(ascii: "_") }
        lives = Self.startingLives
        guessed = []
        result = nil
        shown = Self.text(pattern)
    }

    func guess(_ letter: Character) {
        guard result == nil, let byte = letter.asciiValue, guessed.insert(letter).inserted else { return }
        let options = Self.split(words, byte).map { option -> (at: Int, group: [[UInt8]], left: Int, winnable: Bool) in
            let left = option.at == 0 ? lives - 1 : lives
            return (option.at, option.group, left, left > 0 && Self.solve(option.group, left))
        }
        // Best first: not winnable, then showing the letter, then keeping the most words (ties go to the earliest).
        let best = options.min { a, b in
            if a.winnable != b.winnable { return !a.winnable }
            if (a.at == 0) != (b.at == 0) { return a.at != 0 }
            return a.group.count > b.group.count
        }!
        (words, lives) = (best.group, best.left)
        for i in pattern.indices where best.at & (1 << i) != 0 { pattern[i] = byte }

        let won = !pattern.contains(UInt8(ascii: "_"))
        shown = Self.text(pattern)
        if lives > 0, !won { return }
        // Only now is a word picked: any one that agrees with everything said so far.
        if !won { shown = Self.text(words[roll(words.count)]) }
        result = won ? "you win" : "you lose"
    }

    /// Could a perfect player still pin the word down from here without running out of lives?
    static func canWin(_ words: [String], lives: Int) -> Bool {
        solve(words.map { Array($0.utf8) }, lives)
    }

    private struct Position: Hashable {
        let lives: Int
        let length: Int
        let letters: [UInt8]
    }

    private static var memo: [Position: Bool] = [:]

    private static func solve(_ words: [[UInt8]], _ lives: Int) -> Bool {
        if words.count == 1 { return true }
        if hasRhymes(words, count: lives + 1) { return false }
        let key = Position(lives: lives, length: words.first?.count ?? 0, letters: words.flatMap { $0 })
        if let known = memo[key] { return known }
        var result = false
        for letter in UInt8(ascii: "a")...UInt8(ascii: "z") where !result {
            let groups = split(words, letter)
            if groups.count == 1 { continue }   // tells you nothing
            result = groups.allSatisfy { g in
                let left = g.at == 0 ? lives - 1 : lives
                return left > 0 && solve(g.group, left)
            }
        }
        memo[key] = result
        return result
    }

    // The shortcut that spares most of the search: words that differ in one letter only ("bill", "fill", "hill"…) can
    // be ruled out just one guess at a time, so with more of them than lives there's no way to force it. (A first
    // letter that also appears elsewhere in the word doesn't count: guessing it would give more away.)
    private static func hasRhymes(_ words: [[UInt8]], count: Int) -> Bool {
        if words.count < count { return false }
        var seen: [UInt64: Int] = [:]
        for word in words {
            for (at, letter) in word.enumerated() {
                if word.firstIndex(of: letter) != word.lastIndex(of: letter) { continue }
                // Where the letter was and what's left without it, packed into one number (words are short).
                var rest = UInt64(at)
                for (i, c) in word.enumerated() where i != at { rest = rest << 8 | UInt64(c) }
                seen[rest, default: 0] += 1
                if seen[rest] == count { return true }
            }
        }
        return false
    }

    // Groups the words by where the letter appears, as a bit per position (0 = nowhere), in the order first met.
    private static func split(_ words: [[UInt8]], _ letter: UInt8) -> [(at: Int, group: [[UInt8]])] {
        var groups: [(at: Int, group: [[UInt8]])] = []
        var index: [Int: Int] = [:]
        for word in words {
            var at = 0
            for (i, c) in word.enumerated() where c == letter { at |= 1 << i }
            if let g = index[at] {
                groups[g].group.append(word)
            } else {
                index[at] = groups.count
                groups.append((at, [word]))
            }
        }
        return groups
    }

    private static func text(_ letters: [UInt8]) -> String { String(decoding: letters, as: UTF8.self) }

    static func words(length: Int) -> [String] {
        var seen = Set<String>()
        return (length == 4 ? four : five).split(separator: " ").map(String.init)
            .filter { $0.count == length && seen.insert($0).inserted }
    }

    // Word endings and the letters that start them: lots of near-identical words is what makes escape easy.
    private static func family(_ families: [(end: String, starts: String)]) -> String {
        families.flatMap { f in f.starts.split(separator: " ").map { $0 + f.end } }.joined(separator: " ")
    }

    private static let four = family([
        ("ill", "b d f g h k m p r s t w"), ("all", "b c f h m t w"), ("ell", "b c d f s t w y"),
        ("ake", "b c f l m r t w"), ("ate", "d f g h l m r"), ("are", "b c d f h m r w"), ("ine", "d f l m n p v w"),
        ("one", "b c l t z"), ("ore", "b c m p s t w"), ("ack", "b h j l p r s t"), ("ick", "k l n p s t w"),
        ("ock", "d l m r s"), ("ump", "b d h j l p"), ("ent", "b d l r s t v w"), ("est", "b n p r t v w z"),
        ("ail", "b f h j m n p r s t"), ("ain", "g m p r v"), ("ear", "b d f g h n p r t w y"), ("ead", "b d h l r"),
        ("eat", "b h m n p s"), ("old", "b c f g h m s t"), ("ook", "b c h l n t"), ("ool", "c f p t w"),
        ("ank", "b r s t y"), ("ink", "l m p r s w"), ("ard", "b c h w y"), ("ark", "b d l m p"), ("and", "b h l s w"),
        ("ing", "k p r s w z"),
    ])

    private static let five = family([
        ("atch", "b c h l m p w"), ("ight", "e f l m n r s t"), ("ound", "b f h m p r s w"), ("ower", "b c l m p t"),
        ("aste", "b c h p t w"), ("ouch", "c p t v"), ("ater", "c d h l w"), ("illy", "b d f h s"),
        ("ally", "b d r s t"), ("ough", "c r t"), ("aunt", "d h j t v"), ("ever", "f l n s"), ("ixed", "f m"),
        ("atty", "b c f p"), ("ummy", "d g m t y"), ("udge", "b f j n"), ("edge", "h l s w"), ("idge", "m r"),
    ])
        + " share scare spare stare snare shore snore spore swore chore shake snake stake shale stale scale whale"
        + " brake drake flake craze blaze brave crave grave shave slave stave trace brace grace space slice spice price"
        + " twice stick slick brick trick quick chick thick click flick prick stack slack black crack track quack snack"
        + " shack still skill spill chill drill grill frill trill quill swill small stall shall spell smell shell swell"
        + " dwell score store"
}

/// Your tapping speed is real. What "everyone else" does is made up, and moves away once you catch it.
@MainActor
final class TapPace: ObservableObject {
    private let roll: Roll
    private let now: () -> Date
    private var recent: [Date] = []
    private var since: Date?
    private var jumped = false

    @Published private(set) var count = 0
    @Published private(set) var average: Double

    init(roll: @escaping Roll = systemRoll, now: @escaping () -> Date = Date.init) {
        self.roll = roll
        self.now = now
        average = 3 + Double(roll(1_000_000)) / 1_000_000
    }

    /// Taps a minute over the last minute. The first 30 seconds count as 30, so one tap isn't hundreds.
    var rate: Double {
        let time = now()
        while let first = recent.first, time.timeIntervalSince(first) > 60 { recent.removeFirst() }
        guard let since else { return 0 }
        return Double(recent.count) * 60 / min(max(time.timeIntervalSince(since), 30), 60)
    }

    var nudge: String {
        switch rate {
        case ..<15: return "tap, subtly"
        case ...30: return "you're blending in"
        case ...60: return "dude they're gonna know"
        default: return "they're all gonna know"
        }
    }

    func tap() {
        let time = now()
        since = since ?? time
        recent.append(time)
        count += 1
        if rate < average { return }
        // You got there: first to 10–15, then 35% further every time.
        average = jumped ? average * 1.35 : 10 + Double(roll(1_000_000)) / 1_000_000 * 5
        jumped = true
    }
}

/// Waits that many milliseconds.
typealias Sleep = (Int) async -> Void

private let systemSleep: Sleep = { try? await Task.sleep(for: .milliseconds($0)) }

/// Almost every pat does nothing. Now and then, something.
@MainActor
final class PetRock: ObservableObject {
    struct Event: Equatable {
        enum Move { case patted, hop, wiggle, roll }
        let say: String
        var move = Move.patted
        var face = ""
    }

    static let events = [
        Event(say: "the rock hopped", move: .hop),
        Event(say: "it wiggled. you saw that", move: .wiggle),
        Event(say: "the rock rolled over", move: .roll),
        Event(say: "the rock opened its eyes", face: "••"),
        Event(say: "the rock is asleep", face: "––"),
        Event(say: "purring (geologically)"),
        Event(say: "it would like you to stop. it would not like you to stop"),
    ]

    private let roll: Roll
    private var quiet = 0
    private var last: Event?

    @Published private(set) var pats = 0
    @Published private(set) var happening: Event?

    init(roll: @escaping Roll = systemRoll) {
        self.roll = roll
    }

    func pat() {
        pats += 1
        // At least 8 quiet pats between happenings, then 1 in 15 on each.
        quiet += 1
        if quiet <= 8 || roll(15) != 0 {
            happening = nil
            return
        }
        quiet = 0
        let choices = Self.events.filter { $0 != last }
        let next = choices[roll(choices.count)]
        happening = next
        last = next
    }
}

/// It asks you not to. The last plea leads back round to the first.
@MainActor
final class TheButton: ObservableObject {
    static let pleas = [
        "don't", "I said don't", "please", "that was the second please. implied", "you have a family", "it does nothing. so stop",
        "fine. it does something", "it did it. you missed it", "I'm telling everyone", "ok. we can be friends", "friends don't press",
        "who are you",
    ]

    @Published private var presses = 0

    var plea: String { Self.pleas[presses % Self.pleas.count] }

    func press() { presses += 1 }
}

/// Hold your thumb down long enough for a prophecy. Letting go early gets you nothing.
@MainActor
final class FortuneTeller: ObservableObject {
    private static let when = ["on a tuesday", "before lunch", "within the fortnight", "at 4:12", "during a long pause",
                               "when you least expect soup"]
    private static let what = [
        "a goose will recognise you", "you will find one (1) sock", "a man called Derek will disagree",
        "your left shoe will know something", "you will wave back at someone who was not waving at you", "a spoon will let you down",
    ]

    private let roll: Roll
    private let sleep: Sleep
    private var hold = 0

    @Published private(set) var reading = false
    @Published private(set) var says = "hold your thumb here to learn your fate"

    init(roll: @escaping Roll = systemRoll, sleep: @escaping Sleep = systemSleep) {
        self.roll = roll
        self.sleep = sleep
    }

    /// The thumb goes down. The task ends when the reading would.
    @discardableResult
    func press() -> Task<Void, Never> {
        hold += 1
        let mine = hold
        (reading, says) = (true, "reading your thumb")
        return Task {
            await sleep(1500)
            if mine != hold || !reading { return }
            (reading, says) = (false, "\(Self.when[roll(Self.when.count)]), \(Self.what[roll(Self.what.count)])")
        }
    }

    func release() {
        if !reading { return }
        hold += 1
        (reading, says) = (false, "the spirits require more thumb")
    }
}

/// One floor at a time. Floor 7 gets no remark.
@MainActor
final class Elevator: ObservableObject {
    private static let arrivals = [
        "lobby. there is a plant", "all accountants", "it smells of toast", "a horse is waiting. not for you",
        "the same as floor 4, but sorry", "carpet. only carpet", "", "someone gets in, sighs, gets out", "the roof. it is indoors",
    ]

    private let sleep: Sleep

    @Published private(set) var floor = 1
    @Published private(set) var moving = false
    @Published private(set) var says = "going up? or down. whatever"

    init(sleep: @escaping Sleep = systemSleep) {
        self.sleep = sleep
    }

    @discardableResult
    func go(_ to: Int) -> Task<Void, Never>? {
        if moving { return nil }
        if to == floor {
            says = floor == 7 ? "" : "you are already there"
            return nil
        }
        (moving, says) = (true, "")
        return Task {
            while floor != to {
                await sleep(900)
                floor += (to - floor).signum()
                if floor == to { (moving, says) = (false, Self.arrivals[to - 1]) }
            }
        }
    }
}

/// Your stamp is accepted, and judged. No answer is right.
@MainActor
final class Customs: ObservableObject {
    private static let travellers = [
        "a damp wizard", "three ducks in one coat", "a man declaring nothing, loudly", "your own cousin, allegedly",
        "a ghost with a visa", "a baker carrying one suspicious loaf", "someone who is mostly hat", "a retired pirate, 4 years old",
    ]
    private static let admitted = ["bold", "on your head be it", "my mother would have said no", "lovely. terrible, but lovely"]
    private static let refused = ["cold", "they had a nice face", "finally, some standards", "you will hear from their hat"]

    private let roll: Roll
    private var stamped = 0

    @Published private(set) var traveller: String
    @Published private(set) var officer = "papers."

    init(roll: @escaping Roll = systemRoll) {
        self.roll = roll
        traveller = Self.travellers[roll(Self.travellers.count)]
    }

    func stamp(admit: Bool) {
        let opinions = admit ? Self.admitted : Self.refused
        stamped += 1
        officer = stamped % 10 == 0 ? "I am going on my break. (he does not)" : opinions[roll(opinions.count)]
        let next = Self.travellers.filter { $0 != traveller }
        traveller = next[roll(next.count)]
    }
}

/// Count sheep. Now and then it is not a sheep: tapping that counts nothing, and it leaves.
@MainActor
final class SheepCount: ObservableObject {
    struct Intruder {
        let icon: String
        let says: String
    }

    private static let notSheep = [
        Intruder(icon: "🐐", says: "that is a goat"), Intruder(icon: "🐺", says: "do not count that"),
        Intruder(icon: "🦙", says: "nice try"), Intruder(icon: "🪑", says: "chair"),
    ]

    private let roll: Roll

    @Published private(set) var count = 0
    @Published private(set) var other: Intruder?
    @Published private(set) var says = "count them"

    init(roll: @escaping Roll = systemRoll) {
        self.roll = roll
    }

    func tap() {
        if let intruder = other {
            (says, other) = (intruder.says, nil)
            return
        }
        count += 1
        says = ""
        if roll(12) == 0 { other = Self.notSheep[roll(Self.notSheep.count)] }
    }
}

/// Stop the clock at 10.00. It shows for 3 seconds, then you're on your own.
@MainActor
final class StopAtTen: ObservableObject {
    /// Seconds on a clock that only goes forwards.
    private let uptime: () -> TimeInterval
    private let sleep: Sleep
    private var from: TimeInterval = 0
    private var run = 0

    @Published private(set) var running = false
    @Published private(set) var stopped: Double?
    @Published private(set) var says = "stop it at 10.00"

    init(uptime: @escaping () -> TimeInterval = { ProcessInfo.processInfo.systemUptime }, sleep: @escaping Sleep = systemSleep) {
        self.uptime = uptime
        self.sleep = sleep
    }

    private var elapsed: Double { uptime() - from }

    var clock: String {
        running ? elapsed < 3 ? Self.seconds(elapsed) : "?.??" : Self.seconds(stopped ?? 0)
    }

    private static func seconds(_ s: Double) -> String { String(format: "%.2f", s) }

    /// Starts the clock, or stops it. After a start, the task ends once the clock has hidden.
    @discardableResult
    func press() -> Task<Void, Never>? {
        if running {
            let seconds = elapsed
            let off = abs(seconds - 10)
            (running, stopped) = (false, seconds)
            says = off < 0.005 ? "witchcraft" : off < 0.25 ? "annoyingly good" : off < 1 ? "close" : "were you asleep?"
            return nil
        }
        run += 1
        let mine = run
        (from, running, says) = (uptime(), true, "")
        // Redraw only while the clock is showing.
        return Task {
            while running, mine == run, elapsed < 3 {
                await sleep(100)
                objectWillChange.send()
            }
        }
    }
}

/// Draw a circle in one stroke: scored on how round it is, and on going all the way round.
@MainActor
final class CircleTrace: ObservableObject {
    private var drawing = false

    @Published private(set) var points: [CGPoint] = []
    @Published private(set) var says = "draw a circle. one go, no lifting"

    func down(_ at: CGPoint) {
        points = [at]
        (drawing, says) = (true, "")
    }

    func move(_ to: CGPoint) {
        if drawing { points.append(to) }
    }

    func up() {
        if !drawing { return }
        drawing = false
        guard let score = Self.score(points) else {
            says = "that is not a circle. that is a gesture"
            return
        }
        says = "\(score)% round. \(score > 90 ? "suspicious" : score > 70 ? "respectable" : score > 40 ? "a potato, but a nice one" : "who hurt you")"
    }

    static func score(_ points: [CGPoint]) -> Int? {
        if points.count < 12 { return nil }
        let xs = points.map { Double($0.x) }, ys = points.map { Double($0.y) }
        let cx = (xs.min()! + xs.max()!) / 2
        let cy = (ys.min()! + ys.max()!) / 2
        let radii = zip(xs, ys).map { x, y in ((x - cx) * (x - cx) + (y - cy) * (y - cy)).squareRoot() }
        let mean = radii.reduce(0, +) / Double(radii.count)
        if mean < 20 { return nil }
        let spread = (radii.reduce(0) { $0 + ($1 - mean) * ($1 - mean) } / Double(radii.count)).squareRoot() / mean
        var turned = 0.0
        for i in 1..<points.count {
            var d = atan2(ys[i] - cy, xs[i] - cx) - atan2(ys[i - 1] - cy, xs[i - 1] - cx)
            if d > .pi { d -= 2 * .pi }
            if d < -.pi { d += 2 * .pi }
            turned += d
        }
        return Int((max(0, 1 - spread * 5) * min(1, abs(turned) / (2 * .pi)) * 100).rounded(.toNearestOrEven))
    }
}

/// 25 copies of one letter, one of them tilted. The tilt shrinks as you go.
@MainActor
final class OddOneOut: ObservableObject {
    private static let glyphs = ["R", "F", "7", "k", "4"]

    private let roll: Roll

    @Published private(set) var found = 0
    @Published private(set) var glyph = ""
    @Published private(set) var odd = 0
    @Published private(set) var says = "one of these is not like the others"

    var tilt: Int { max(8, 30 - found * 2) }

    init(roll: @escaping Roll = systemRoll) {
        self.roll = roll
        plant()
    }

    func pick(_ cell: Int) {
        if cell != odd {
            says = "that one is perfectly normal. apologise"
            return
        }
        found += 1
        says = ""
        plant()
    }

    private func plant() {
        glyph = Self.glyphs[roll(Self.glyphs.count)]
        odd = roll(25)
    }
}

/// Is the next number, 1 to 100, higher or lower? It is never the same one again.
@MainActor
final class HigherLower: ObservableObject {
    private let roll: Roll

    @Published private(set) var number: Int
    @Published private(set) var streak = 0
    @Published private(set) var best = 0
    @Published private(set) var says = "1 to 100. what comes next?"

    init(roll: @escaping Roll = systemRoll) {
        self.roll = roll
        number = roll(100) + 1
    }

    func guess(higher: Bool) {
        // One of the other 99.
        var next = roll(99) + 1
        if next >= number { next += 1 }
        let right = (next > number) == higher
        number = next
        streak = right ? streak + 1 : 0
        best = max(best, streak)
        says = right ? "yes" : "no"
    }
}

/// Watch, then copy. No sound; the sequence grows by one each round.
@MainActor
final class Simon: ObservableObject {
    private let roll: Roll
    private let sleep: Sleep
    private var at = 0

    private(set) var sequence: [Int] = []
    @Published private(set) var lit: Int?
    @Published private(set) var playing = false
    @Published private(set) var listening = false
    @Published private(set) var says = "watch, then copy"

    init(roll: @escaping Roll = systemRoll, sleep: @escaping Sleep = systemSleep) {
        self.roll = roll
        self.sleep = sleep
    }

    @discardableResult
    func start() -> Task<Void, Never>? {
        if playing { return nil }
        sequence = []
        playing = true
        return round()
    }

    @discardableResult
    func press(_ pad: Int) -> Task<Void, Never>? {
        if !listening { return nil }
        if pad != sequence[at] {
            (listening, playing, says) = (false, false, "no. you managed \(sequence.count - 1)")
            return nil
        }
        at += 1
        return at == sequence.count ? round() : nil
    }

    private func round() -> Task<Void, Never> {
        (listening, at, says) = (false, 0, "watch")
        sequence.append(roll(4))
        return Task {
            await sleep(600)
            for pad in sequence {
                lit = pad
                await sleep(350)
                lit = nil
                await sleep(200)
            }
            (listening, says) = (true, "your turn")
        }
    }
}

/// All the mini games, and which one is open.
@MainActor
final class NightGamesState: ObservableObject {
    static let count = 16

    @Published private(set) var open = 0
    /// The list of games is showing instead of the open one.
    @Published var picking = false
    let cricket = HandCricket()
    let hands = HandShapes()
    let trick = CardTrick()
    let hangman = Hangman()
    let pace = TapPace()
    let rock = PetRock()
    let button = TheButton()
    let fortune = FortuneTeller()
    let elevator = Elevator()
    let customs = Customs()
    let sheep = SheepCount()
    let ten = StopAtTen()
    let circle = CircleTrace()
    let odd = OddOneOut()
    let higherLower = HigherLower()
    let simon = Simon()

    /// Goes to a game, wrapping round at either end, and puts the list away.
    func show(_ game: Int) {
        open = (game + Self.count) % Self.count
        picking = false
    }
}
