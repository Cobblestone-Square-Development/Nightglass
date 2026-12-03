// The build-up after a vote, over the whole screen: one beat at a time (the vote is over → the tally → each card
// turned over → who won), then back to the table. Short lines move on by themselves; the tally, a turned card and
// who won stay until someone taps ›. ‹ goes back a beat; » skips to the table.
// Mirrors RevealShow.razor and Services/Reveal.cs in the web app.

import SwiftUI

struct TallyRow: Hashable {
    var label: String
    var count: Int
    var voters: String
    var top: Bool
}

enum RevealBeat: Hashable {
    case title(String, sub: String? = nil)
    case tally(String, rows: [TallyRow])
    case card(name: String, role: RoleId, seat: Int, sub: String?)
    case win(String, names: String?, team: Team)
    case kill(String, sub: String)      // the night's victim: their card, face down, clawed

    var seconds: Double {
        switch self {
        case .title: return 3.0
        case .tally: return 3.6
        case .card: return 3.8
        case .win: return 3.2
        case .kill: return 4.6
        }
    }
}

enum Reveal {
    /// The end of a game: the last vote (or the last night's kill), each death with its card, then who won.
    static func forResult(_ r: ResultInfo, names: [String], classic: ClassicInfo?) -> [RevealBeat] {
        func n(_ s: Int) -> String { names[safe: s] ?? "Someone" }
        var beats: [RevealBeat] = []
        if let c = classic {
            let last = c.deaths.last
            if let last, !last.byVote {
                beats.append(.title("The night is over"))
                beats.append(.title("The Werewolves killed \(n(last.seat))"))
                beats.append(card(r, seat: last.seat, names: names, oneNight: false))
            } else {
                beats.append(.title("The vote is over"))
                if let v = c.lastVote { beats.append(tally(v.votes, top: v.out.map { [$0] } ?? [], names: names)) }
                if let last, last.byVote, c.lastVote?.out == last.seat {
                    beats.append(card(r, seat: last.seat, names: names, oneNight: false))
                }
            }
        } else {
            let voted = r.deaths.filter { $0.cause == .vote }.map(\.seat)
            beats.append(.title("The vote is over"))
            beats.append(tally(r.table.map(\.vote), top: voted, names: names))
            // Deaths and saves in the order they happened.
            enum Fate { case died(PlayerDied), saved(PlayerSaved) }
            let fates = (r.deaths.map { ($0.sequence, Fate.died($0)) } + (r.saves ?? []).map { ($0.sequence, Fate.saved($0)) })
                .sorted { $0.0 < $1.0 }.map(\.1)
            for fate in fates {
                switch fate {
                case .died(let d) where d.cause == .vote:
                    beats.append(card(r, seat: d.seat, names: names, oneNight: true))
                case .died(let d):
                    let how: String
                    switch (d.cause, d.causedBy) {
                    case (.hunter, let by?): how = "\(n(d.seat)) is taken down by the Hunter, \(n(by))"
                    case (.bond, let by?): how = "\(n(d.seat)) is bound to \(n(by)) and dies with them"
                    default: how = "\(n(d.seat)) dies too"
                    }
                    beats.append(.title(how))
                    beats.append(card(r, seat: d.seat, names: names, oneNight: true))
                case .saved(let s):
                    beats.append(.title("\(n(s.seat)) would have died", sub: "The Protector, \(n(s.protector)), saved them."))
                }
            }
        }
        beats.append(win(r.outcome, names: names))
        return beats
    }

    /// A classic dawn, mid-game: the night is over, then who the Werewolves killed (their card stays hidden), or nobody.
    static func forClassicDawn(_ d: ClassicDawn, names: [String]) -> [RevealBeat] {
        var beats: [RevealBeat] = [.title("The night is over")]
        if let seat = d.killed {
            beats.append(.kill("The Werewolves killed \(names[safe: seat] ?? "Someone")", sub: "Their card stays hidden until the end."))
        } else {
            beats.append(.title("Nobody was killed"))
        }
        return beats
    }

    /// A classic day's vote, mid-game: the tally, then who's out (their card stays hidden), or the revote.
    static func forClassicVote(_ v: ClassicVote, names: [String]) -> [RevealBeat] {
        func n(_ s: Int) -> String { names[safe: s] ?? "Someone" }
        var beats: [RevealBeat] = [.title("The vote is over"), tally(v.votes, top: v.out.map { [$0] } ?? v.tied, names: names)]
        if let out = v.out {
            beats.append(.title("\(n(out)) is out", sub: "Their card stays hidden until the end."))
        } else if !v.tied.isEmpty {
            beats.append(.title("It's a tie", sub: "Vote again: \(Words.list(v.tied.map(n)))."))
        }
        return beats
    }

    private static func tally(_ votes: [VoteChoice], top: [Int], names: [String]) -> RevealBeat {
        func n(_ s: Int) -> String { names[safe: s] ?? "Someone" }
        var groups: [Int: [Int]] = [:]   // target (-1 = No one) → voters
        for (seat, v) in votes.enumerated() where v.kind != .abstain {
            groups[v.kind == .noOne ? -1 : v.seat, default: []].append(seat)
        }
        let rows = groups.map { target, voters in
            TallyRow(label: target < 0 ? "No one" : n(target), count: voters.count,
                     voters: Words.list(voters.map(n)), top: target >= 0 && top.contains(target))
        }
        .sorted { a, b in
            if a.top != b.top { return a.top }
            if a.count != b.count { return a.count > b.count }
            return a.label != "No one" && b.label == "No one"
        }
        let title: String
        if !top.isEmpty { title = "The players voted to kill \(Words.list(top.map(n)))" }
        else if rows.isEmpty { title = "Nobody voted" }
        else { title = "Nobody was voted out" }
        return .tally(title, rows: rows)
    }

    private static func card(_ r: ResultInfo, seat: Int, names: [String], oneNight: Bool) -> RevealBeat {
        let name = names[safe: seat] ?? "Someone"
        guard let row = r.table.first(where: { $0.seat == seat }) else { return .title("\(name) is out") }
        let sub = oneNight && row.starting != row.final ? "\(name) was dealt \(row.starting.withArticle). Cards moved in the night." : nil
        return .card(name: name, role: row.final, seat: seat, sub: sub)
    }

    private static func win(_ o: Outcome, names: [String]) -> RevealBeat {
        let team: Team = o.winningTeams.contains(.village) ? .village : o.winningTeams.contains(.wolves) ? .wolves : .solo
        let who = o.winners.isEmpty ? nil : o.winners.compactMap { names[safe: $0] }.joined(separator: " · ")
        return .win(Words.winners(o), names: who, team: team)
    }
}

struct RevealView: View {
    let beats: [RevealBeat]
    let done: () -> Void
    @State private var index = 0
    @State private var flipped = false
    @State private var shown = false
    @State private var timer: Task<Void, Never>?
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    /// A face-down card waits this long before it turns over.
    private let flipDelay = 1.5

    var body: some View {
        ZStack {
            Color.ink0.opacity(0.84).background(.ultraThinMaterial).ignoresSafeArea()
            if index < beats.count {
                beat(beats[index])
                    .id(index)
                    .transition(.opacity.combined(with: .offset(y: 10)))
                    .padding(28)
            }
        }
        .overlay(alignment: .bottom) {
            HStack(spacing: 18) {
                arrow("chevron.left", label: "Back", big: false) { back() }.disabled(index == 0).opacity(index == 0 ? 0.3 : 1)
                arrow("chevron.right", label: index == beats.count - 1 ? "Back to the table" : "Next", big: true) { advance() }
                arrow("chevron.right.2", label: "Skip to the table", big: false) { finish() }
            }
            .padding(.bottom, 24)
        }
        .onAppear { start() }
        .onDisappear { timer?.cancel() }
    }

    private func arrow(_ symbol: String, label: String, big: Bool, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Image(systemName: symbol).font(.system(size: big ? 24 : 18, weight: .bold))
                .frame(width: big ? 68 : 56, height: big ? 68 : 56)
                .foregroundStyle(big ? Color.ink1 : Color.text)
                .background(big ? Color.moon : Color.ink2, in: Circle())
                .overlay(Circle().stroke(big ? Color.clear : Color.line))
        }
        .buttonStyle(.plain)
        .accessibilityLabel(label)
    }

    @ViewBuilder
    private func beat(_ b: RevealBeat) -> some View {
        switch b {
        case let .title(text, sub):
            VStack(spacing: 14) {
                Text(text).font(.serif(32)).foregroundStyle(Color.moon).multilineTextAlignment(.center)
                if let sub { Text(sub).foregroundStyle(Color.textDim).multilineTextAlignment(.center) }
            }
        case let .tally(title, rows):
            VStack(spacing: 22) {
                Text(title).font(.serif(30)).foregroundStyle(Color.moon).multilineTextAlignment(.center)
                VStack(spacing: 12) {
                    let max = Swift.max(1, rows.map(\.count).max() ?? 1)
                    ForEach(Array(rows.enumerated()), id: \.offset) { i, row in
                        TallyLine(row: row, fraction: Double(row.count) / Double(max), delay: 0.3 + Double(i) * 0.35)
                    }
                }
                .frame(maxWidth: 300)
            }
        case let .card(name, role, seat, sub):
            VStack(spacing: 18) {
                Text(flipped ? "\(name) was" : "\(name) was…").font(.serif(32)).foregroundStyle(Color.moon)
                FlipCard(role: role, seat: seat, flipped: flipped)
                if flipped, let sub {
                    Text(sub).foregroundStyle(Color.textDim).multilineTextAlignment(.center).transition(.opacity)
                }
            }
        case let .win(text, names, team):
            VStack(spacing: 14) {
                Text(text).font(.serif(40)).foregroundStyle(Color.team(team)).multilineTextAlignment(.center)
                if let names { Text(names).foregroundStyle(Color.textDim).multilineTextAlignment(.center) }
            }
        case let .kill(text, sub):
            KillBeat(title: text, sub: sub)
        }
    }

    /// Short lines move on by themselves; a card turns over by itself, then waits like the tally and the winners.
    private func start(flipped startFlipped: Bool = false) {
        flipped = startFlipped
        timer?.cancel()
        timer = nil
        guard index < beats.count else { return }
        let b = beats[index]
        switch b {
        case .title, .kill:
            timer = Task { @MainActor in
                try? await Task.sleep(for: .seconds(b.seconds))
                if !Task.isCancelled { next() }
            }
        case .card where !startFlipped:
            timer = Task { @MainActor in
                try? await Task.sleep(for: .seconds(flipDelay))
                if Task.isCancelled { return }
                withAnimation(reduceMotion ? nil : .easeInOut(duration: 0.9)) { flipped = true }
            }
        default:
            break
        }
    }

    private func advance() {
        if index < beats.count, case .card = beats[index], !flipped {
            timer?.cancel()
            withAnimation(reduceMotion ? nil : .easeInOut(duration: 0.9)) { flipped = true }
            return
        }
        next()
    }

    private func back() {
        guard index > 0 else { return }
        timer?.cancel()
        withAnimation(.easeOut(duration: 0.3)) { index -= 1 }
        start(flipped: true)
    }

    private func next() {
        timer?.cancel()
        if index + 1 >= beats.count { done(); return }
        withAnimation(.easeOut(duration: 0.4)) { index += 1 }
        start()
    }

    private func finish() {
        timer?.cancel()
        done()
    }
}

/// One row of the tally: the name, a bar that grows, the count, and who voted for them underneath.
private struct TallyLine: View {
    let row: TallyRow
    let fraction: Double
    let delay: Double
    @State private var grown = false

    var body: some View {
        VStack(alignment: .leading, spacing: 3) {
            HStack(spacing: 10) {
                Text(row.label).font(.system(size: 16, weight: .semibold))
                    .foregroundStyle(row.top ? Color.wolves : Color.text).frame(width: 74, alignment: .leading).lineLimit(1)
                GeometryReader { g in
                    ZStack(alignment: .leading) {
                        Capsule().fill(Color.ink3)
                        Capsule().fill(row.top ? Color.wolves : Color.moon).frame(width: grown ? g.size.width * fraction : 0)
                    }
                }
                .frame(height: 12)
                Text("\(row.count)").font(.system(size: 16, weight: .bold)).monospacedDigit()
                    .foregroundStyle(row.top ? Color.wolves : Color.text).frame(width: 22, alignment: .trailing)
            }
            Text(row.voters).font(.caption).foregroundStyle(Color.textFaint).padding(.leading, 84)
        }
        .opacity(grown ? 1 : 0)
        .onAppear { withAnimation(.easeOut(duration: 0.7).delay(delay)) { grown = true } }
    }
}

/// A card that turns over to show the role.
/// The night's victim: their card, face down, takes three claw marks, shudders and goes dark; then the line under it.
/// Mirrors .kill-card in the web app's app.css.
private struct KillBeat: View {
    let title: String
    let sub: String
    @State private var drawn = [false, false, false]
    @State private var shake: CGFloat = 0
    @State private var dark = false
    @State private var showSub = false
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        VStack(spacing: 18) {
            Text(title).font(.serif(32)).foregroundStyle(Color.moon).multilineTextAlignment(.center)
            ZStack {
                RoundedRectangle(cornerRadius: 18)
                    .fill(Color.ink3)
                    .overlay(Image(systemName: "moon.stars").font(.system(size: 34)).foregroundStyle(Color.textFaint))
                    .overlay(RoundedRectangle(cornerRadius: 18).stroke(Color.line))
                ForEach(0..<3, id: \.self) { i in
                    Claw(index: i)
                        .trim(from: 0, to: drawn[i] ? 1 : 0)
                        .stroke(Color.wolves, style: StrokeStyle(lineWidth: 7, lineCap: .round))
                        .shadow(color: Color.wolves.opacity(0.6), radius: 6)
                }
                Color.black.opacity(dark ? 0.5 : 0).clipShape(RoundedRectangle(cornerRadius: 18)).allowsHitTesting(false)
            }
            .frame(width: 170, height: 238)
            .saturation(dark ? 0.7 : 1)
            .rotationEffect(.degrees(dark ? -3 : 0))
            .scaleEffect(dark ? 0.97 : 1)
            .offset(x: shake)
            Text(sub).foregroundStyle(Color.textDim).multilineTextAlignment(.center).opacity(showSub ? 1 : 0)
        }
        .onAppear(perform: play)
    }

    private func play() {
        if reduceMotion {
            drawn = [true, true, true]; dark = true; showSub = true
            return
        }
        for i in 0..<3 {
            withAnimation(.easeIn(duration: 0.26).delay(0.55 + 0.1 * Double(i))) { drawn[i] = true }
        }
        Task { @MainActor in
            try? await Task.sleep(for: .seconds(0.75))
            for x: CGFloat in [-7, 6, -3, 0] {
                withAnimation(.easeOut(duration: 0.1)) { shake = x }
                try? await Task.sleep(for: .seconds(0.1))
            }
            withAnimation(.easeInOut(duration: 0.9)) { dark = true }
            try? await Task.sleep(for: .seconds(0.35))
            withAnimation(.easeOut(duration: 0.5)) { showSub = true }
        }
    }
}

/// One claw mark across a 170 × 238 card, the same curves as the web app's.
private struct Claw: Shape {
    let index: Int
    func path(in rect: CGRect) -> Path {
        // The web draws these in a box 8 pt bigger than the card on every side.
        let sx = (rect.width + 16) / 170, sy = (rect.height + 16) / 238
        func p(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: rect.minX - 8 + x * sx, y: rect.minY - 8 + y * sy) }
        let curves: [(CGPoint, CGPoint, CGPoint)] = [
            (p(104, 22), p(84, 110), p(40, 196)),
            (p(128, 34), p(108, 124), p(66, 212)),
            (p(150, 50), p(130, 136), p(92, 222)),
        ]
        let c = curves[index]
        var path = Path()
        path.move(to: c.0)
        path.addQuadCurve(to: c.2, control: c.1)
        return path
    }
}

private struct FlipCard: View {
    let role: RoleId
    let seat: Int
    let flipped: Bool

    var body: some View {
        ZStack {
            RoundedRectangle(cornerRadius: 18)
                .fill(LinearGradient(colors: [Color.team(role.team).opacity(0.22), Color.ink1], startPoint: .topLeading, endPoint: .bottomTrailing))
                .overlay(RoundedRectangle(cornerRadius: 18).stroke(Color.team(role.team)))
                .overlay(
                    VStack(spacing: 8) {
                        RoleArt(role: role, seat: seat).frame(maxWidth: .infinity, maxHeight: .infinity)
                        Text(role.name).font(.serif(22, .semibold)).foregroundStyle(Color.team(role.team))
                            .multilineTextAlignment(.center).lineLimit(2).minimumScaleFactor(0.8)
                    }
                    .padding(EdgeInsets(top: 14, leading: 10, bottom: 16, trailing: 10))
                )
                .opacity(flipped ? 1 : 0)
                .rotation3DEffect(.degrees(flipped ? 0 : -180), axis: (x: 0, y: 1, z: 0))
            RoundedRectangle(cornerRadius: 18)
                .fill(Color.ink3)
                .overlay(
                    Image(systemName: "moon.stars").font(.system(size: 34)).foregroundStyle(Color.textFaint)
                )
                .overlay(RoundedRectangle(cornerRadius: 18).stroke(Color.line))
                .opacity(flipped ? 0 : 1)
                .rotation3DEffect(.degrees(flipped ? 180 : 0), axis: (x: 0, y: 1, z: 0))
        }
        .frame(width: 170, height: 238)
    }
}
