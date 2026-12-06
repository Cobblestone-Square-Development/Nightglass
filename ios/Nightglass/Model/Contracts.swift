// Swift mirrors of src/Nightglass.Contracts/Views.cs and the engine types they carry.
// The server sends camelCase JSON with enums as strings (HubSettings.Configure), so the default
// JSONDecoder works as-is. Unknown enum values decode to `.unknown` instead of failing the whole view.

import Foundation

// MARK: - Enums

enum RoleId: String, Codable, CaseIterable, Hashable {
    case mimic = "Mimic", werewolf = "Werewolf", henchman = "Henchman", sibling = "Sibling", seer = "Seer"
    case gravedigger = "Gravedigger", pickpocket = "Pickpocket", meddler = "Meddler", sleepwalker = "Sleepwalker"
    case nightWatch = "NightWatch", hunter = "Hunter", jester = "Jester", villager = "Villager"
    case spy = "Spy", wolfShaman = "WolfShaman", apprenticeJester = "ApprenticeJester", matchmaker = "Matchmaker"
    case protector = "Protector", weathervane = "Weathervane"
    case unknown

    init(from decoder: Decoder) throws {
        let raw = try decoder.singleValueContainer().decode(String.self)
        self = RoleId(rawValue: raw) ?? .unknown
    }
}

enum Team: String, Codable {
    case village = "Village", wolves = "Wolves", solo = "Solo", unknown
    init(from decoder: Decoder) throws {
        self = Team(rawValue: try decoder.singleValueContainer().decode(String.self)) ?? .unknown
    }
}

enum RoomPhase: String, Codable {
    case lobby = "Lobby", reveal = "Reveal", night = "Night", day = "Day", voting = "Voting", results = "Results", unknown
    init(from decoder: Decoder) throws {
        self = RoomPhase(rawValue: try decoder.singleValueContainer().decode(String.self)) ?? .unknown
    }
}

enum PromptKind: String, Codable {
    case wait = "Wait", choosePlayers = "ChoosePlayers", chooseCenter = "ChooseCenter"
    case pickpocketDecide = "PickpocketDecide", acknowledge = "Acknowledge", chooseDirection = "ChooseDirection", unknown
    init(from decoder: Decoder) throws {
        self = PromptKind(rawValue: try decoder.singleValueContainer().decode(String.self)) ?? .unknown
    }
}

enum VoteKind: String, Codable {
    case abstain = "Abstain", noOne = "NoOne", player = "Player"
}

enum SlotKind: String, Codable {
    case player = "Player", center = "Center"
}

enum IssueSeverity: String, Codable {
    case error = "Error", warning = "Warning", unknown
    init(from decoder: Decoder) throws {
        self = IssueSeverity(rawValue: try decoder.singleValueContainer().decode(String.self)) ?? .unknown
    }
}

// MARK: - Small records

struct VoteChoice: Codable, Hashable {
    var kind: VoteKind
    var seat: Int = -1

    static let noOne = VoteChoice(kind: .noOne)
    static func player(_ seat: Int) -> VoteChoice { VoteChoice(kind: .player, seat: seat) }
}

struct SlotRef: Codable, Hashable {
    var kind: SlotKind
    var index: Int
}

struct JoinResult: Codable {
    var ok: Bool
    var error: String?
    var roomCode: String?
    var playerId: String?
    var token: String?
}

struct PlayerSummary: Codable, Identifiable, Hashable {
    var id: String
    var name: String
    var isHost: Bool
    var isBot: Bool
    var connected: Bool
    var seat: Int?
    var waiting: Bool
    var wins: Int
    var played: Int
}

struct RoomSettings: Codable {
    var daySeconds: Int
    var daySecondsIsDefault: Bool
    var voteSeconds: Int
    var nightStepSeconds: Int
    var mode: GameMode = .oneNight

    private enum K: String, CodingKey { case daySeconds, daySecondsIsDefault, voteSeconds, nightStepSeconds, mode }
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: K.self)
        daySeconds = try c.decode(Int.self, forKey: .daySeconds)
        daySecondsIsDefault = try c.decode(Bool.self, forKey: .daySecondsIsDefault)
        voteSeconds = try c.decode(Int.self, forKey: .voteSeconds)
        nightStepSeconds = try c.decode(Int.self, forKey: .nightStepSeconds)
        mode = try c.decodeIfPresent(GameMode.self, forKey: .mode) ?? .oneNight
    }
}

/// One night (special roles, cards move, one vote) or classic Werewolf (many nights and days, eliminations).
enum GameMode: String, Codable {
    case oneNight = "OneNight", classic = "Classic", unknown
    init(from decoder: Decoder) throws {
        self = GameMode(rawValue: try decoder.singleValueContainer().decode(String.self)) ?? .unknown
    }
}

// MARK: - Classic Werewolf

struct ClassicDeath: Codable, Hashable {
    var seat: Int
    var day: Int
    var byVote: Bool
}

/// A finished classic vote: everyone's vote by seat, who was voted out, or the tied players who go to a revote.
struct ClassicVote: Codable, Hashable {
    var day: Int
    var round: Int
    var votes: [VoteChoice]
    var out: Int?
    var tied: [Int]
}

/// A night question and the player named in answer to it (never who answered).
struct NightAnswer: Codable, Hashable {
    var question: String
    var seat: Int
}

/// The news at dawn: who the wolves killed (nil: nobody), and every question asked with its answer.
struct ClassicDawn: Codable {
    var day: Int
    var killed: Int?
    var answers: [NightAnswer]
}

struct WolfPick: Codable, Hashable {
    var seat: Int
    var target: Int
}

/// Classic game state. yourSuspect, fellowWolves and wolfPicks are only ever sent to the phone they belong to.
struct ClassicInfo: Codable {
    var day: Int
    var voteRound: Int
    var alive: [Int]
    var candidates: [Int]
    var deaths: [ClassicDeath]
    var dawns: [ClassicDawn]
    var yourSuspect: Int?
    var fellowWolves: [Int]?
    var wolfPicks: [WolfPick]?
    /// Your own question tonight (none for a Werewolf).
    var question: String?
    /// The Werewolf who chooses tonight's victim (sent to Werewolves only).
    var wolfChooser: Int?
    /// The latest finished vote, for the tally.
    var lastVote: ClassicVote?
}

/// A running timer as an absolute deadline (unix ms), or the time left while paused.
struct Countdown: Codable {
    var deadlineMs: Int64?
    var pausedRemainingMs: Int64?
}

struct StepInfo: Codable {
    var index: Int
    var count: Int
    var role: RoleId
    var overdue: Bool
}

struct SetupIssue: Codable, Hashable {
    var severity: IssueSeverity
    var message: String
}

struct Prompt: Codable {
    var kind: PromptKind
    var isDecoy: Bool
    var stepRole: RoleId
    var actingAs: RoleId?
    var count: Int = 0
    var allowSelf: Bool = false
    var canPass: Bool = false
    var pickpocketTarget: Int?
    var pickpocketSeen: RoleId?
    var blind: Bool = false
}

// MARK: - Results

struct Outcome: Codable {
    var finalPlayerRoles: [RoleId]
    var finalCenterRoles: [RoleId]
    var dead: [Int]
    var winners: [Int]
    var winningTeams: [Team]
}

struct ReviewRow: Codable, Identifiable {
    var seat: Int
    var name: String
    var starting: RoleId
    var final: RoleId
    var vote: VoteChoice
    var died: Bool
    var won: Bool
    var id: Int { seat }
}

enum DeathCause: String, Codable {
    case vote = "Vote", hunter = "Hunter", bond = "Bond", wolves = "Wolves", unknown
    init(from decoder: Decoder) throws {
        self = DeathCause(rawValue: try decoder.singleValueContainer().decode(String.self)) ?? .unknown
    }
}

struct PlayerDied: Codable {
    var sequence: Int
    var seat: Int
    var cause: DeathCause
    var causedBy: Int?
}

/// Someone would have died, but the Protector voted for them.
struct PlayerSaved: Codable {
    var sequence: Int
    var seat: Int
    var protector: Int
}

/// The end-of-game review. Frames and "who knew what" are left to the web app for now, so they aren't decoded.
struct ResultInfo: Codable {
    var outcome: Outcome
    var table: [ReviewRow]
    var deaths: [PlayerDied]
    var saves: [PlayerSaved]?
    /// What happened, as headed lists of plain lines (one-night games). Lines starting with "→" are notes.
    var story: [StorySection]?
}

/// One part of What happened: "The deal", "Turn 2 · Seer", "The vote", "The end".
struct StorySection: Codable, Hashable {
    var heading: String
    var lines: [String]
}

// MARK: - Events (only the ones a phone describes)

/// GameEvent is polymorphic on "type" (see Events.cs). Events this app doesn't describe decode as `.other`.
enum GameEvent: Decodable {
    case roleDealt(seat: Int, role: RoleId)
    case mimicCopied(target: Int, copied: RoleId)
    case werewolvesWoke(otherWolves: [Int])
    case henchmanSawWolves(wolves: [Int])
    case siblingsWoke(otherSiblings: [Int])
    case spyWoke(wolves: [Int])
    case shamanSaw(wolves: [Int], spies: [Int])
    case apprenticeSawJester(jesters: [Int])
    case playersBound(a: Int, b: Int)
    case cardViewed(slot: SlotRef, seen: RoleId)
    case cardsSwapped(a: SlotRef, b: SlotRef)
    case windTurned(clockwise: Bool)
    case sleepwalked
    case pickpocketKept
    case actionSkipped(forced: Bool)
    case other

    private enum K: String, CodingKey {
        case type, seat, role, target, copied, otherWolves, wolves, otherSiblings, slot, seen, a, b, forced
        case spies, jesters, clockwise
    }

    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: K.self)
        let type = try c.decodeIfPresent(String.self, forKey: .type) ?? ""
        switch type {
        case "roleDealt": self = .roleDealt(seat: try c.decode(Int.self, forKey: .seat), role: try c.decode(RoleId.self, forKey: .role))
        case "mimicCopied": self = .mimicCopied(target: try c.decode(Int.self, forKey: .target), copied: try c.decode(RoleId.self, forKey: .copied))
        case "werewolvesWoke": self = .werewolvesWoke(otherWolves: try c.decode([Int].self, forKey: .otherWolves))
        case "henchmanSawWolves": self = .henchmanSawWolves(wolves: try c.decode([Int].self, forKey: .wolves))
        case "siblingsWoke": self = .siblingsWoke(otherSiblings: try c.decode([Int].self, forKey: .otherSiblings))
        case "spyWoke": self = .spyWoke(wolves: try c.decode([Int].self, forKey: .wolves))
        case "shamanSaw": self = .shamanSaw(wolves: try c.decode([Int].self, forKey: .wolves), spies: try c.decode([Int].self, forKey: .spies))
        case "apprenticeSawJester": self = .apprenticeSawJester(jesters: try c.decode([Int].self, forKey: .jesters))
        case "playersBound": self = .playersBound(a: try c.decode(Int.self, forKey: .a), b: try c.decode(Int.self, forKey: .b))
        case "cardViewed": self = .cardViewed(slot: try c.decode(SlotRef.self, forKey: .slot), seen: try c.decode(RoleId.self, forKey: .seen))
        case "cardsSwapped": self = .cardsSwapped(a: try c.decode(SlotRef.self, forKey: .a), b: try c.decode(SlotRef.self, forKey: .b))
        case "windTurned": self = .windTurned(clockwise: try c.decode(Bool.self, forKey: .clockwise))
        case "sleepwalked": self = .sleepwalked
        case "pickpocketKept": self = .pickpocketKept
        case "actionSkipped": self = .actionSkipped(forced: try c.decodeIfPresent(Bool.self, forKey: .forced) ?? false)
        default: self = .other
        }
    }
}

/// An event plus its sequence number (every GameEvent carries one).
struct KnownEvent: Decodable {
    var sequence: Int
    var event: GameEvent

    private enum K: String, CodingKey { case sequence }

    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: K.self)
        sequence = try c.decodeIfPresent(Int.self, forKey: .sequence) ?? 0
        event = try GameEvent(from: decoder)
    }
}

// MARK: - Views pushed by the server

/// Everything one phone may know, pushed after every change. Never contains other players' secrets.
struct PlayerView: Decodable {
    var roomCode: String
    var youId: String
    var youAreHost: Bool
    var botsAllowed: Bool
    var phase: RoomPhase
    var paused: Bool
    var round: Int
    var serverNowMs: Int64
    var players: [PlayerSummary]
    var roster: [RoleId]
    var rosterIsAuto: Bool
    /// The preset family the roster follows ("classic", "moonrise", "witching-hour"), or nil for a custom roster.
    var presetId: String?
    var nightOrder: [RoleId]
    var setupIssues: [SetupIssue]
    var settings: RoomSettings
    var countdown: Countdown?
    var seatNames: [String]
    var yourSeat: Int?
    var startingRole: RoleId?
    var step: StepInfo?
    var prompt: Prompt?
    var knowledge: [KnownEvent]
    var lockedCount: Int
    var yourVote: VoteChoice?
    var yourVoteLocked: Bool
    var result: ResultInfo?
    /// Set only in a classic Werewolf game.
    var classic: ClassicInfo?
    /// During Reveal: how many players have seen their card, and whether you have.
    var readyCount: Int?
    var youAreReady: Bool?
}
