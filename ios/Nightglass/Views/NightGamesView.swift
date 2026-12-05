// Something to tap at when it isn't your turn. Deliberately unexplained. Taps here never leave the phone. Mirrors
// NightGames.razor and the `ng-` styles in app.css in the web app; the games themselves are in Model/NightGames.swift.

import SwiftUI

/// How much room the mini games need from the tray (GameScreen makes it taller for them).
enum NightGamesRoom: Int {
    /// `tall`: there's also a night result above them, or the host's Skip button below.
    case none, games, tall
}

struct NightGamesRoomKey: PreferenceKey {
    static let defaultValue = NightGamesRoom.none
    static func reduce(value: inout NightGamesRoom, nextValue: () -> NightGamesRoom) {
        let next = nextValue()
        if next.rawValue > value.rawValue { value = next }
    }
}

private struct ScreenHeightKey: EnvironmentKey {
    static let defaultValue: CGFloat = 667
}

extension EnvironmentValues {
    /// The height of the game screen, which the mini games size themselves against.
    var screenHeight: CGFloat {
        get { self[ScreenHeightKey.self] }
        set { self[ScreenHeightKey.self] = newValue }
    }
}

private let lineStrong = Color(red: 220 / 255, green: 226 / 255, blue: 1).opacity(0.18)

struct NightGamesView: View {
    @EnvironmentObject private var games: NightGamesState
    @Environment(\.screenHeight) private var screenHeight
    /// With a night result above them, the games draw in a little, so nothing has to scroll.
    let belowResult: Bool

    var body: some View {
        let side = max(240, min(belowResult ? 270 : 300, screenHeight * (belowResult ? 0.36 : 0.40)))
        let box = GameBox(side: side, spacing: belowResult ? 8 : 10)
        VStack(spacing: belowResult ? 8 : 12) {
            if games.picking {
                GameList(games: games).modifier(box)
            } else {
                switch games.open {
                case 0: CricketGame(game: games.cricket, side: side)
                case 1: HandsGame(game: games.hands, side: side)
                case 2: TrickGame(game: games.trick).modifier(box)
                case 3: HangmanGame(game: games.hangman).modifier(box)
                case 4: PaceGame(game: games.pace).modifier(box)
                case 5: RockGame(game: games.rock).modifier(box)
                case 6: ButtonGame(game: games.button).modifier(box)
                case 7: FortuneGame(game: games.fortune).modifier(box)
                case 8: ElevatorGame(game: games.elevator).modifier(box)
                case 9: CustomsGame(game: games.customs).modifier(box)
                case 10: SheepGame(game: games.sheep).modifier(box)
                case 11: TenGame(game: games.ten).modifier(box)
                case 12: CircleGame(game: games.circle).modifier(box)
                case 13: OddGame(game: games.odd).modifier(box)
                case 14: HigherLowerGame(game: games.higherLower).modifier(box)
                default: SimonGame(game: games.simon).modifier(box)
                }
            }

            // Arrows step through the games; the number lists them all.
            let arrow = PillButton(text: .textFaint, padding: 16)
            HStack(spacing: 10) {
                Button("‹") { games.show(games.open - 1) }
                    .buttonStyle(arrow)
                    .accessibilityLabel("previous game")
                Button { games.picking.toggle() } label: {
                    Text(verbatim: "\(games.open + 1) / \(NightGamesState.count)").frame(minWidth: 64)
                }
                .buttonStyle(arrow)
                .accessibilityLabel("all games")
                .accessibilityValue(games.picking ? "expanded" : "collapsed")
                Button("›") { games.show(games.open + 1) }
                    .buttonStyle(arrow)
                    .accessibilityLabel("next game")
            }
        }
        .font(.system(size: 16))
        .foregroundStyle(Color.textDim)
        .multilineTextAlignment(.center)
        .frame(maxWidth: .infinity)
        .preference(key: NightGamesRoomKey.self, value: belowResult ? .tall : .games)
    }
}

/// A small rounded square: hangman's letters, the list of games, the elevator's floors and the odd one out.
private struct TileButton: ButtonStyle {
    @Environment(\.isEnabled) private var enabled
    var text: Color = .text
    var edge: Color = lineStrong
    var radius: CGFloat = 8
    var height: CGFloat?

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .foregroundStyle(text)
            .frame(maxWidth: .infinity)
            .padding(.vertical, height == nil ? 7 : 0)
            .frame(height: height)
            .overlay(RoundedRectangle(cornerRadius: radius).stroke(edge))
            .contentShape(Rectangle())
            .opacity(!enabled ? 0.25 : configuration.isPressed ? 0.6 : 1)
    }
}

/// The line a game talks to you in.
private struct Say: View {
    let text: String

    var body: some View {
        Text(text)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: 260, minHeight: 45, alignment: .top)
    }
}

private struct Big: View {
    let text: String

    var body: some View {
        Text(text).font(.serif(38, .semibold)).monospacedDigit().foregroundStyle(Color.text)
    }
}

private func columns(_ count: Int, _ width: CGFloat, _ spacing: CGFloat) -> [GridItem] {
    Array(repeating: GridItem(.fixed(width), spacing: spacing), count: count)
}

private struct GameList: View {
    @ObservedObject var games: NightGamesState

    var body: some View {
        LazyVGrid(columns: columns(4, 52, 8), spacing: 8) {
            ForEach(0..<NightGamesState.count, id: \.self) { game in
                let open = games.open == game
                Button("\(game + 1)") { games.show(game) }
                    .buttonStyle(TileButton(text: open ? .text : .textFaint, edge: open ? .textDim : lineStrong, height: 44))
                    .accessibilityAddTraits(open ? .isSelected : [])
            }
        }
        .fixedSize()
    }
}

/// The square-ish space a game without a ring sits in.
private struct GameBox: ViewModifier {
    let side: CGFloat
    let spacing: CGFloat

    func body(content: Content) -> some View {
        VStack(spacing: spacing) { content }
            .frame(width: side)
            .frame(minHeight: side)
    }
}

private struct PillButton: ButtonStyle {
    var text: Color = .text
    var edge: Color = lineStrong
    var padding: CGFloat = 28

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .foregroundStyle(text)
            .padding(.horizontal, padding)
            .padding(.vertical, 9)
            .overlay(Capsule(style: .circular).stroke(edge))
            .contentShape(Capsule(style: .circular))
            .opacity(configuration.isPressed ? 0.6 : 1)
    }
}

// MARK: - Rings (hand cricket and the hands)

/// A place on the ring: yours along the bottom, each of theirs straight across from the same one.
private func spot(_ degrees: Double, side: CGFloat) -> CGPoint {
    let a = degrees * .pi / 180
    return CGPoint(x: side * (0.5 + 0.42 * cos(a)), y: side * (0.5 + 0.42 * sin(a)))
}

private struct Spot: View {
    let label: String
    let side: CGFloat
    var theirs = false
    var picked = false
    var hand = false

    var body: some View {
        // A pale disc behind each hand, or the darker ones (rock, lizard) vanish into the night.
        let disc: Color = !hand ? (picked ? Color.village.opacity(0.14) : .clear)
            : picked ? Color.village.opacity(0.4) : Color.text.opacity(theirs ? 0.12 : 0.2)
        Text(label)
            .font(.system(size: hand ? 22 : 18))
            .foregroundStyle(picked ? Color.village : theirs ? Color.textFaint : Color.text)
            .frame(width: side * 0.15, height: side * 0.15)
            .background(disc, in: Circle())
            .overlay(Circle().stroke(picked ? Color.village : theirs ? Color.line : lineStrong))
            .contentShape(Circle())
    }
}

private struct CricketGame: View {
    @ObservedObject var game: HandCricket
    let side: CGFloat

    var body: some View {
        ZStack {
            VStack(spacing: 4) {
                Text("score: \(game.score)")
                Text("turn: \(game.yourInnings ? "yours" : "theirs")")
                if let target = game.target { Text("target: \(target)") }
                if let result = game.result { Text(result) }
            }
            .allowsHitTesting(false)

            ForEach(1...6, id: \.self) { n in
                let angle = Double(165 - 30 * (n - 1))
                Button { game.play(n) } label: { Spot(label: "\(n)", side: side, picked: game.yours == n) }
                    .buttonStyle(.plain)
                    .position(spot(angle, side: side))
                Spot(label: "\(n)", side: side, theirs: true, picked: game.theirs == n)
                    .position(spot(angle + 180, side: side))
            }
        }
        .frame(width: side, height: side)
    }
}

private struct HandsGame: View {
    @ObservedObject var game: HandShapes
    let side: CGFloat

    var body: some View {
        ZStack {
            VStack(spacing: 4) {
                Text("score: \(game.wins) – \(game.losses)")
                if let result = game.result { Text(result) }
            }
            .allowsHitTesting(false)

            ForEach(HandShapes.all.indices, id: \.self) { h in
                let hand = HandShapes.all[h]
                let angle = Double(162 - 36 * h)
                Button { game.throwHand(h) } label: { Spot(label: hand.icon, side: side, picked: game.yours == h, hand: true) }
                    .buttonStyle(.plain)
                    .accessibilityLabel(hand.name)
                    .position(spot(angle, side: side))
                Spot(label: hand.icon, side: side, theirs: true, picked: game.theirs == h, hand: true)
                    .position(spot(angle + 180, side: side))
            }
        }
        .frame(width: side, height: side)
    }
}

// MARK: - Card trick

private struct TrickGame: View {
    @ObservedObject var game: CardTrick

    /// Five slots, three over two; the four that come back sit three over one.
    private static let slots: [CGPoint] = [.init(x: 4, y: 0), .init(x: 72, y: 0), .init(x: 140, y: 0),
                                           .init(x: 38, y: 90), .init(x: 106, y: 90)]

    var body: some View {
        Say(text: game.say)

        ZStack(alignment: .topLeading) {
            ForEach(game.cards.indices, id: \.self) { i in
                let place = game.gathered ? CGPoint(x: 72, y: 45)
                    : game.revealed && i == 3 ? CGPoint(x: 72, y: 90) : Self.slots[i]
                TrickCard(face: game.faceUp[i] ? game.cards[i] : nil, index: i, thrown: game.revealed,
                          shuffling: game.shuffling, burning: game.burning == i) { game.flip(i) }
                    .id("\(game.round):\(i)")
                    .offset(x: place.x, y: place.y)
                    .animation(.easeInOut(duration: 0.35), value: game.gathered)
            }
        }
        .frame(width: 200, height: 172, alignment: .topLeading)

        if !game.performing {
            Button(game.revealed ? "again" : "ok") {
                if game.revealed { game.deal() } else { Task { await game.perform() } }
            }
            .buttonStyle(PillButton())
        }
    }
}

private struct TrickCard: View {
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    /// Nil when it's face down.
    let face: String?
    let index: Int
    /// One of the four thrown back down at the end.
    let thrown: Bool
    let shuffling: Bool
    let burning: Bool
    let flip: () -> Void

    @State private var landed = false
    @State private var burn = 0.0
    @State private var riffle = 0.0

    var body: some View {
        let hidden = thrown && !landed && !reduceMotion
        Button(action: flip) {
            front
                .frame(width: 56, height: 80)
                .clipShape(RoundedRectangle(cornerRadius: 8))
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityLabel(face ?? "face-down card")
        .modifier(Burn(progress: burn))
        .scaleEffect(hidden ? 0.5 : 1)
        .rotationEffect(.degrees(hidden ? -20 : 0))
        .offset(y: hidden ? 60 : 0)
        .opacity(hidden ? 0 : 1)
        .modifier(Riffle(time: riffle, index: index))
        .onAppear {
            guard thrown else { return }
            withAnimation(.timingCurve(0.2, 0.8, 0.2, 1, duration: 0.5).delay(0.12 * Double(index))) { landed = true }
        }
        .onChange(of: burning, initial: true) { _, on in
            if on { withAnimation(.linear(duration: 1.8)) { burn = 1 } } else { burn = 0 }
        }
        .onChange(of: shuffling, initial: true) { _, on in
            if on, !reduceMotion { withAnimation(.linear(duration: Riffle.length)) { riffle = Riffle.length } } else { riffle = 0 }
        }
    }

    @ViewBuilder
    private var front: some View {
        if let face {
            ZStack {
                Color(hex: 0xcfccc2)
                // The suit as a character, never as an emoji.
                Text(face + "\u{FE0E}")
                    .font(.serif(20, .semibold))
                    .foregroundStyle(face.hasSuffix("♥") || face.hasSuffix("♦") ? Color(hex: 0xa8283a) : Color(hex: 0x15182a))
            }
        } else {
            Canvas { context, size in
                context.fill(Path(CGRect(origin: .zero, size: size)), with: .color(Color(hex: 0x1c2140)))
                context.rotate(by: .degrees(45))
                let reach = size.width + size.height
                for x in stride(from: -reach + 6, to: reach, by: 12) {
                    context.fill(Path(CGRect(x: x, y: -reach, width: 6, height: 2 * reach)), with: .color(Color(hex: 0x252b52)))
                }
            }
            .overlay(RoundedRectangle(cornerRadius: 8).strokeBorder(Color(hex: 0x4a5080)))
        }
    }
}

/// The card browns with a faint glow, then burns away from the bottom up. Kept dim on purpose.
private struct Burn: ViewModifier, Animatable {
    /// 0 untouched, 1 gone.
    var progress: Double

    var animatableData: Double {
        get { progress }
        set { progress = newValue }
    }

    func body(content: Content) -> some View {
        let p = progress
        let brown = min(p / 0.25, 1)
        let bright = p < 0.25 ? 1 - 0.55 * p / 0.25 : p < 0.7 ? 0.45 - 0.2 * (p - 0.25) / 0.45 : 0.25 * (1 - p) / 0.3
        let eaten = p < 0.7 ? 0.55 * p / 0.7 : 0.55 + 0.45 * (p - 0.7) / 0.3
        let glow = p < 0.25 ? p / 0.25 : (1 - p) / 0.75
        let tint = { (to: Double) in 1 + (bright * to - 1) * brown }
        return content
            .colorMultiply(Color(red: tint(1), green: tint(0.72), blue: tint(0.45)))
            .mask(alignment: .top) { Rectangle().scaleEffect(x: 1, y: max(0, 1 - eaten), anchor: .top) }
            .shadow(color: Color(hex: 0xe8792f).opacity(0.35 * glow), radius: 2.5)
            .opacity(1 - p)
    }
}

/// The shuffle: four quick passes, the cards crossing over from both sides.
private struct Riffle: ViewModifier, Animatable {
    private static let pass = 0.6
    private static let passes = 4.0
    static let length = pass * passes + 0.14   // plus the longest delay

    var time: Double
    let index: Int

    var animatableData: Double {
        get { time }
        set { time = newValue }
    }

    func body(content: Content) -> some View {
        let side: Double = index % 2 == 0 ? -1 : 1
        let delay = index % 3 == 2 ? 0.14 : index % 2 == 1 ? 0.08 : 0
        let t = time - delay
        let at = t > 0 && t < Self.pass * Self.passes ? t.truncatingRemainder(dividingBy: Self.pass) / Self.pass : 0
        // (when, across, up, turn)
        let frames: [(Double, Double, Double, Double)] = [(0, 0, 0, 0), (0.45, 44, -6, 7), (0.7, 14, -20, 2), (1, 0, 0, 0)]
        let next = frames.firstIndex { $0.0 > at } ?? frames.count - 1
        let (a, b) = (frames[next - 1], frames[next])
        let linear = (at - a.0) / (b.0 - a.0)
        let eased = linear * linear * (3 - 2 * linear)
        let mix = { (from: Double, to: Double) in from + (to - from) * eased }
        return content
            .rotationEffect(.degrees(side * mix(a.3, b.3)))
            .offset(x: side * mix(a.1, b.1), y: mix(a.2, b.2))
    }
}

// MARK: - Hangman

private struct HangmanGame: View {
    @ObservedObject var game: Hangman

    private static let letters = Array("abcdefghijklmnopqrstuvwxyz")

    var body: some View {
        Text(game.shown)
            .font(.system(size: 29, weight: .semibold, design: .monospaced))
            .tracking(9)
            .padding(.leading, 9)
            .foregroundStyle(Color.text)
        Text("lives: \(game.lives) \(game.result ?? "")")
        LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 5), count: 7), spacing: 5) {
            ForEach(Self.letters, id: \.self) { letter in
                Button(String(letter)) { game.guess(letter) }
                    .buttonStyle(TileButton())
                    .disabled(game.result != nil || game.guessed.contains(letter))
            }
        }
        if game.result != nil {
            Button("again") { game.newGame() }.buttonStyle(PillButton())
        }
    }
}

// MARK: - Tap counter

private struct PaceGame: View {
    @ObservedObject var game: TapPace

    var body: some View {
        Text("non playing players tap their phone \(String(format: "%.1f", game.average)) times a minute on average (citation needed)")
            .fixedSize(horizontal: false, vertical: true)
        Button { game.tap() } label: {
            Text(String(game.count))
                .font(.system(size: 29))
                .foregroundStyle(Color.text)
                .frame(width: 110, height: 110)
                .overlay(Circle().stroke(lineStrong))
                .contentShape(Circle())
        }
        .buttonStyle(.plain)
        .accessibilityLabel("tap")
        .accessibilityValue("\(game.count)")
        // Your tapping speed falls while you aren't tapping.
        TimelineView(.periodic(from: .now, by: 1)) { _ in
            VStack(spacing: 10) {
                Text("you: \(String(format: "%.1f", game.rate)) a minute")
                Text(game.nudge)
            }
        }
    }
}

// MARK: - Pet rock

private struct RockGame: View {
    @ObservedObject var game: PetRock

    var body: some View {
        // A new one for every pat, so it moves every time.
        Rock(face: game.happening?.face ?? "", move: game.pats > 0 ? game.happening?.move ?? .patted : nil, pat: game.pat)
            .id(game.pats)
        Say(text: game.pats == 0 ? "this is your rock" : game.happening?.say ?? "")
    }
}

private struct Rock: View {
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    let face: String
    let move: PetRock.Event.Move?
    let pat: () -> Void
    @State private var progress = 0.0

    var body: some View {
        Button(action: pat) {
            Text(face)
                .font(.system(size: 22))
                .tracking(30)
                .padding(.leading, 30)
                .foregroundStyle(Color(hex: 0x0b0e1a))
                .frame(width: 150, height: 108)
                .background(
                    RadialGradient(stops: [.init(color: Color(hex: 0x6a6b72), location: 0), .init(color: Color(hex: 0x34353d), location: 0.75)],
                                   center: UnitPoint(x: 0.35, y: 0.3), startRadius: 0, endRadius: 124),
                    in: Pebble())
                .contentShape(Pebble())
        }
        .buttonStyle(.plain)
        .accessibilityLabel("pat the rock")
        .modifier(RockMove(progress: progress, move: move))
        .onAppear {
            guard let move, !reduceMotion else { return }
            let seconds = switch move {
            case .patted: 0.25
            case .hop: 0.6
            case .wiggle: 1.0
            case .roll: 1.4
            }
            withAnimation(.linear(duration: seconds)) { progress = 1 }
        }
    }
}

/// A lumpy oval: the web's `border-radius: 48% 52% 42% 45% / 62% 66% 36% 38%`.
private struct Pebble: Shape {
    func path(in r: CGRect) -> Path {
        // The right-hand corners add up to 102%, so, as CSS does, everything is scaled to fit.
        let f = 1 / 1.02
        let w = r.width * f, h = r.height * f
        let tl = CGSize(width: 0.48 * w, height: 0.62 * h), tr = CGSize(width: 0.52 * w, height: 0.66 * h)
        let br = CGSize(width: 0.42 * w, height: 0.36 * h), bl = CGSize(width: 0.45 * w, height: 0.38 * h)
        let k = 0.5523   // a quarter ellipse as a curve
        var p = Path()
        p.move(to: CGPoint(x: r.minX + tl.width, y: r.minY))
        p.addLine(to: CGPoint(x: r.maxX - tr.width, y: r.minY))
        p.addCurve(to: CGPoint(x: r.maxX, y: r.minY + tr.height),
                   control1: CGPoint(x: r.maxX - tr.width * (1 - k), y: r.minY),
                   control2: CGPoint(x: r.maxX, y: r.minY + tr.height * (1 - k)))
        p.addLine(to: CGPoint(x: r.maxX, y: r.maxY - br.height))
        p.addCurve(to: CGPoint(x: r.maxX - br.width, y: r.maxY),
                   control1: CGPoint(x: r.maxX, y: r.maxY - br.height * (1 - k)),
                   control2: CGPoint(x: r.maxX - br.width * (1 - k), y: r.maxY))
        p.addLine(to: CGPoint(x: r.minX + bl.width, y: r.maxY))
        p.addCurve(to: CGPoint(x: r.minX, y: r.maxY - bl.height),
                   control1: CGPoint(x: r.minX + bl.width * (1 - k), y: r.maxY),
                   control2: CGPoint(x: r.minX, y: r.maxY - bl.height * (1 - k)))
        p.addLine(to: CGPoint(x: r.minX, y: r.minY + tl.height))
        p.addCurve(to: CGPoint(x: r.minX + tl.width, y: r.minY),
                   control1: CGPoint(x: r.minX, y: r.minY + tl.height * (1 - k)),
                   control2: CGPoint(x: r.minX + tl.width * (1 - k), y: r.minY))
        p.closeSubpath()
        return p
    }
}

/// A pat, a hop, two wiggles or a roll.
private struct RockMove: ViewModifier, Animatable {
    var progress: Double
    let move: PetRock.Event.Move?

    var animatableData: Double {
        get { progress }
        set { progress = newValue }
    }

    func body(content: Content) -> some View {
        let p = progress
        let smooth = { (t: Double) in t * t * (3 - 2 * t) }
        let out = { (t: Double) in 1 - (1 - t) * (1 - t) }
        // 0 at either end, 1 at `peak`.
        let bump = { (peak: Double) in p < peak ? out(p / peak) : 1 - out((p - peak) / (1 - peak)) }
        var squash = 0.0, lift = 0.0, turn = 0.0
        switch move {
        case .patted: squash = bump(0.5)
        case .hop: lift = bump(0.4)
        case .wiggle:
            let t = p < 1 ? (p * 2).truncatingRemainder(dividingBy: 1) : 0
            turn = t < 0.25 ? -7 * smooth(t / 0.25) : t < 0.75 ? -7 + 14 * smooth((t - 0.25) / 0.5) : 7 - 7 * smooth((t - 0.75) / 0.25)
        case .roll: turn = 360 * smooth(p)
        case nil: break
        }
        return content
            .scaleEffect(x: 1 + 0.03 * squash, y: 1 - 0.05 * squash)
            .rotationEffect(.degrees(turn))
            .offset(y: -34 * lift)
    }
}

// MARK: - The button, the fortune teller, the elevator

private struct ButtonGame: View {
    @ObservedObject var game: TheButton

    var body: some View {
        Say(text: game.plea)
        Button(action: game.press) {
            Circle()
                .fill(Color(hex: 0x4a1a22))
                .overlay(Circle().stroke(Color(hex: 0x6a2a34)))
                .frame(width: 110, height: 110)
                .contentShape(Circle())
        }
        .buttonStyle(.plain)
        .accessibilityLabel("the button")
    }
}

/// Tells when a finger goes down, where it goes, and when it lifts or the touch is taken away.
private struct Touch: ViewModifier {
    let down: (CGPoint) -> Void
    var move: (CGPoint) -> Void = { _ in }
    let up: () -> Void

    @GestureState private var touching = false
    @State private var started = false

    func body(content: Content) -> some View {
        content
            .gesture(DragGesture(minimumDistance: 0)
                .updating($touching) { _, state, _ in state = true }
                .onChanged { g in
                    if started { move(g.location) } else { started = true; down(g.startLocation) }
                }
                .onEnded { _ in end() })
            // A cancelled touch never "ends".
            .onChange(of: touching) { _, on in if !on { end() } }
    }

    private func end() {
        guard started else { return }
        started = false
        up()
    }
}

private struct FortuneGame: View {
    @ObservedObject var game: FortuneTeller

    var body: some View {
        Say(text: game.says)
        Text("thumb")
            .foregroundStyle(Color.textFaint)
            .frame(width: 100, height: 126)
            .background(game.reading ? Color(red: 220 / 255, green: 226 / 255, blue: 1).opacity(0.07) : .clear, in: Ellipse())
            .overlay(Ellipse().stroke(game.reading ? Color.textDim : lineStrong))
            .contentShape(Ellipse())
            .modifier(Touch(down: { _ in game.press() }, up: game.release))
            .accessibilityAddTraits(.isButton)
    }
}

private struct ElevatorGame: View {
    @ObservedObject var game: Elevator

    var body: some View {
        Big(text: String(game.floor))
        Say(text: game.says)
        LazyVGrid(columns: columns(3, 52, 6), spacing: 6) {
            ForEach(1...9, id: \.self) { floor in
                Button("\(floor)") { game.go(floor) }.buttonStyle(TileButton(height: 35))
            }
        }
        .fixedSize()
    }
}

// MARK: - Customs, sheep, stop at ten

private struct CustomsGame: View {
    @ObservedObject var game: Customs

    var body: some View {
        Text(game.traveller)
            .foregroundStyle(Color.text)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: 260, minHeight: 45, alignment: .top)
        HStack(spacing: 10) {
            Button("in") { game.stamp(admit: true) }.buttonStyle(PillButton())
            Button("out") { game.stamp(admit: false) }.buttonStyle(PillButton())
        }
        Say(text: game.officer)
    }
}

private struct SheepGame: View {
    @ObservedObject var game: SheepCount

    var body: some View {
        Text(verbatim: "sheep: \(game.count)")
        Button(action: game.tap) {
            // Kept dim.
            Text(game.other?.icon ?? "🐑")
                .font(.system(size: 72))
                .colorMultiply(Color(white: 0.6))
                .padding(.horizontal, 12)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityLabel(game.other == nil ? "a sheep" : "not a sheep")
        Say(text: game.says)
    }
}

private struct TenGame: View {
    @ObservedObject var game: StopAtTen

    var body: some View {
        Big(text: game.clock)
        Say(text: game.says)
        Button(game.running ? "stop" : game.stopped == nil ? "start" : "again") { game.press() }
            .buttonStyle(PillButton())
    }
}

// MARK: - Circle, odd one out, higher or lower, Simon

private struct CircleGame: View {
    @ObservedObject var game: CircleTrace

    var body: some View {
        Canvas { context, _ in
            guard let first = game.points.first else { return }
            var line = Path()
            line.move(to: first)
            for point in game.points.dropFirst() { line.addLine(to: point) }
            context.stroke(line, with: .color(.textDim), lineWidth: 2)
        }
        .frame(width: 180, height: 180)
        .overlay(RoundedRectangle(cornerRadius: 12).stroke(lineStrong, style: StrokeStyle(lineWidth: 1, dash: [4, 3])))
        .contentShape(Rectangle())
        .modifier(Touch(down: game.down, move: game.move, up: game.up))
        .accessibilityLabel("drawing area")
        .accessibilityAddTraits(.isImage)
        Say(text: game.says)
    }
}

private struct OddGame: View {
    @ObservedObject var game: OddOneOut

    var body: some View {
        Text(verbatim: "found: \(game.found)")
        LazyVGrid(columns: columns(5, 34, 4), spacing: 4) {
            ForEach(0..<25, id: \.self) { cell in
                Button { game.pick(cell) } label: {
                    Text(game.glyph).rotationEffect(.degrees(cell == game.odd ? Double(game.tilt) : 0))
                }
                .buttonStyle(TileButton(radius: 6, height: 32))
            }
        }
        .fixedSize()
        Say(text: game.says)
    }
}

private struct HigherLowerGame: View {
    @ObservedObject var game: HigherLower

    var body: some View {
        Text(verbatim: "streak: \(game.streak) · best: \(game.best)")
        Big(text: String(game.number))
        HStack(spacing: 10) {
            Button("higher") { game.guess(higher: true) }.buttonStyle(PillButton())
            Button("lower") { game.guess(higher: false) }.buttonStyle(PillButton())
        }
        Say(text: game.says)
    }
}

private struct SimonGame: View {
    @ObservedObject var game: Simon

    private static let pads: [(name: String, hue: Double)] = [("red", 0), ("green", 130), ("yellow", 45), ("blue", 220)]

    var body: some View {
        LazyVGrid(columns: columns(2, 76, 8), spacing: 8) {
            ForEach(Self.pads.indices, id: \.self) { pad in
                let lit = game.lit == pad
                // The web's hsl(hue 30% 14%), and 2.6 times as bright when lit.
                Button { game.press(pad) } label: {
                    RoundedRectangle(cornerRadius: 14)
                        .fill(Color(hue: Self.pads[pad].hue / 360, saturation: 0.46, brightness: lit ? 0.47 : 0.182))
                        .overlay(RoundedRectangle(cornerRadius: 14).stroke(lit ? Color.textDim : lineStrong))
                        .frame(width: 76, height: 70)
                }
                .buttonStyle(.plain)
                .accessibilityLabel("\(Self.pads[pad].name) pad")
            }
        }
        .fixedSize()
        Text(game.says)
        if !game.playing {
            Button("start") { game.start() }.buttonStyle(PillButton())
        }
    }
}
