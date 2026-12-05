// Nightglass for iPhone: the shared 3D table fills the screen (the same web page the web app shows), with the
// instructions written over it and native SwiftUI controls in a tray at the bottom. Same SignalR server as the web.

import SwiftUI
import UIKit

@main
struct NightglassApp: App {
    @StateObject private var client = GameClient()
    /// The night mini games: kept here so they carry on from step to step.
    @StateObject private var games = NightGamesState()
    @Environment(\.scenePhase) private var scenePhase

    var body: some Scene {
        WindowGroup {
            RootView()
                .environmentObject(client)
                .environmentObject(games)
                .preferredColorScheme(.dark)
                .tint(Color.village)
                .task { await client.rejoinStored() }
                .onChange(of: scenePhase) { _, phase in
                    if phase == .active { client.resume() }
                    UIApplication.shared.isIdleTimerDisabled = phase == .active && client.view != nil
                }
        }
    }
}

struct RootView: View {
    @EnvironmentObject private var client: GameClient

    var body: some View {
        ZStack(alignment: .top) {
            Color.ink1.ignoresSafeArea()
            if let view = client.view {
                GameScreen(view: view)
            } else {
                HomeView()
            }
            if let notice = client.notice {
                Notice(text: notice) { client.notice = nil }
            }
        }
        .foregroundStyle(Color.text)
        .animation(.easeInOut(duration: 0.25), value: client.view?.phase)
    }
}

/// The whole screen is the table. What you need right now is written over the top of it; the tray at the bottom
/// holds only your card and the choice in front of you, and bounces on your turn. Everything else is in the ☰ menu.
struct GameScreen: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView
    @State private var hudBottom: CGFloat = 0
    @State private var trayHeight: CGFloat = 0
    @State private var contentHeight: CGFloat = 200
    @State private var open = false
    /// Whether the night mini games are in the tray, which then grows to fit them.
    @State private var gamesRoom = NightGamesRoom.none
    @State private var sheet: MenuSheet?
    @State private var story = false
    /// The build-up after a vote, and which vote it was for (so it plays once).
    @State private var beats: [RevealBeat]?
    @State private var revealed: String?
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        GeometryReader { root in
            ZStack(alignment: .top) {
                TableScene(code: view.roomCode, seat: view.phase == .lobby ? lobbyIndex : view.yourSeat,
                           insetTop: hudBottom, insetBottom: trayHeight + root.safeAreaInsets.bottom,
                           myRole: myRole, myTurn: myTurn)
                    .ignoresSafeArea()

                VStack(spacing: 0) {
                    VStack(spacing: 8) {
                        LinkBadge(state: client.link).frame(maxWidth: .infinity, alignment: .leading).frame(minHeight: 30)
                        if !cardFirst { TableHud(view: view) }
                    }
                    .padding(.horizontal, 20)
                    .padding(.top, 4)
                    .allowsHitTesting(false)
                    .background(GeometryReader { g in
                        Color.clear.preference(key: HudBottom.self, value: g.frame(in: .global).maxY)
                    })

                    Spacer(minLength: 12)

                    tray(maxHeight: root.size.height * trayShare)
                        .environment(\.screenHeight, root.size.height)
                        .background(GeometryReader { g in Color.clear.preference(key: TrayHeight.self, value: g.size.height) })
                        // Your turn: the bar bounces until you've acted.
                        .keyframeAnimator(initialValue: 0.0, repeating: true) { content, y in
                            content.offset(y: bouncing ? y : 0)
                        } keyframes: { _ in
                            KeyframeTrack {
                                CubicKeyframe(0, duration: 1.2)
                                CubicKeyframe(-14, duration: 0.2)
                                CubicKeyframe(0, duration: 0.22)
                                CubicKeyframe(-6, duration: 0.16)
                                CubicKeyframe(0, duration: 0.2)
                            }
                        }
                }

                // ☰: How to play, Roles, Night order, Party.
                GameMenu(view: view) { which in
                    if which == .story { story = true } else { sheet = which }
                }
                .padding(.trailing, 20)
                .padding(.top, 4)
                .frame(maxWidth: .infinity, alignment: .trailing)
            }
        }
        // While the tray is slid up over the table, keep framing the table as for the closed tray.
        .onPreferenceChange(HudBottom.self) { hudBottom = $0 }
        .onPreferenceChange(TrayHeight.self) { if !open { trayHeight = $0 } }
        .onPreferenceChange(NightGamesRoomKey.self) { gamesRoom = $0 }
        // Every phase starts with the tray closed, showing only what to pick.
        .onChange(of: "\(view.round):\(view.phase.rawValue)") { _, _ in
            open = false
            if sheet == .known { sheet = nil }
        }
        // After a vote: the build-up over the whole screen, then back to the table.
        .onChange(of: revealKey, initial: true) { _, key in startReveal(key) }
        .overlay {
            if let beats {
                RevealView(beats: beats) { withAnimation { self.beats = nil } }
                    .transition(.opacity)
            }
        }
        .sheet(item: $sheet) { which in
            switch which {
            case .guide: GuideSheet(view: view, cardFirst: cardFirst)
            case .roles: RolesSheet(view: view)
            case .order: NightOrderSheet(view: view)
            case .party: PartySheet(view: view).environmentObject(client)
            case .known: KnownSheet(view: view)
            case .story: StorySheet(view: view)
            }
        }
        .fullScreenCover(isPresented: $story) { StorySheet(view: view) }
        .animation(.easeInOut(duration: 0.3), value: open)
    }

    /// The most of the screen the tray may take, as a share of its height (0.46 = 46%).
    private var trayShare: CGFloat {
        // Slid up, or showing your card: nearly the whole screen.
        let expanded: CGFloat = 0.86
        // The usual closed tray, leaving the table in view.
        let closed: CGFloat = 0.46
        // The mini games don't fit in that without scrolling on a small phone (375×667).
        let withGames: CGFloat = 0.64
        // More again for a night result above the games, or the host's Skip button below them.
        let withGamesAndMore: CGFloat = 0.76

        if open || cardFirst { return expanded }
        switch gamesRoom {
        case .none: return closed
        case .games: return withGames
        case .tall: return withGamesAndMore
        }
    }

    private func tray(maxHeight: CGFloat) -> some View {
        VStack(spacing: 0) {
            handle
            ScrollView {
                VStack(spacing: 16) {
                    if cardFirst {
                        // A new round starts with only your card; the night begins once everyone has tapped Continue.
                        if let role = view.startingRole { RoleCard(role: role, seat: view.yourSeat ?? 0, large: true) }
                        if view.youAreReady == true {
                            Text("Waiting for other players")
                                .foregroundStyle(Color.textDim).frame(maxWidth: .infinity)
                        } else {
                            Button("Continue") { Task { await client.send("Ready") } }.buttonStyle(PrimaryButton())
                        }
                    } else {
                        actions
                    }
                    if open, !cardFirst {
                        Divider().overlay(Color.line)
                        TrayDetails(view: view) { sheet = $0 }
                    }
                }
                .padding(.horizontal, 20)
                .padding(.bottom, 14)
                .frame(maxWidth: 560)
                .frame(maxWidth: .infinity)
                .background(GeometryReader { g in Color.clear.preference(key: ContentHeight.self, value: g.size.height) })
            }
            .scrollBounceBehavior(.basedOnSize)
            .frame(height: min(contentHeight, maxHeight - 26))
            .onPreferenceChange(ContentHeight.self) { contentHeight = $0 }
        }
        .frame(maxWidth: .infinity)
        .background {
            // A slightly see-through bar over the table; its edge glows on your turn.
            UnevenRoundedRectangle(topLeadingRadius: 18, topTrailingRadius: 18)
                .fill(Color.ink1.opacity(0.5))
                .background(.ultraThinMaterial, in: UnevenRoundedRectangle(topLeadingRadius: 18, topTrailingRadius: 18))
                .overlay(UnevenRoundedRectangle(topLeadingRadius: 18, topTrailingRadius: 18)
                    .stroke(yourTurn && !open ? Color.moon.opacity(0.6) : Color.line))
                .shadow(color: yourTurn && !open ? Color.moon.opacity(0.15) : .clear, radius: 16, y: -6)
                .ignoresSafeArea(edges: .bottom)
        }
    }

    /// Tap or swipe to slide the bar up or down; the caret says which way it goes.
    private var handle: some View {
        Image(systemName: "chevron.up").font(.system(size: 15, weight: .bold)).foregroundStyle(yourTurn && !open ? Color.moon : Color.textDim)
            .rotationEffect(.degrees(open ? 180 : 0))
            .frame(maxWidth: .infinity, minHeight: 26)
            .contentShape(Rectangle())
            .onTapGesture { open.toggle() }
            .gesture(DragGesture(minimumDistance: 12).onEnded { g in
                if g.translation.height < -24 { open = true } else if g.translation.height > 24 { open = false }
            })
            .accessibilityElement()
            .accessibilityLabel(open ? "Close" : "Your card")
            .accessibilityAddTraits(.isButton)
    }

    /// The choice in front of you, and nothing else.
    @ViewBuilder
    private var actions: some View {
        switch view.phase {
        case .lobby: LobbyView(view: view)
        case .reveal: EmptyView()
        case .night where view.yourSeat == nil, .day where view.yourSeat == nil, .voting where view.yourSeat == nil: EmptyView()
        case .night where view.classic != nil: ClassicNightView(view: view)
        case .day where view.classic != nil: ClassicDayView(view: view)
        case .voting where view.classic != nil: ClassicVoteView(view: view)
        case .results where view.classic != nil: ClassicResultsView(view: view)
        case .night: NightView(view: view)
        case .day: DayView(view: view)
        case .voting: VoteView(view: view)
        case .results: ResultsView(view: view, onStory: { story = true })
        case .unknown: EmptyView()
        }
    }

    private struct HudBottom: PreferenceKey {
        static let defaultValue: CGFloat = 0
        static func reduce(value: inout CGFloat, nextValue: () -> CGFloat) { value = max(value, nextValue()) }
    }

    private struct TrayHeight: PreferenceKey {
        static let defaultValue: CGFloat = 0
        static func reduce(value: inout CGFloat, nextValue: () -> CGFloat) { value = max(value, nextValue()) }
    }

    private struct ContentHeight: PreferenceKey {
        static let defaultValue: CGFloat = 0
        static func reduce(value: inout CGFloat, nextValue: () -> CGFloat) { value = max(value, nextValue()) }
    }

    /// A dealt game starts with only your card (RoomPhase.Reveal) until everyone has tapped Continue.
    private var cardFirst: Bool {
        view.phase == .reveal && view.yourSeat != nil && view.startingRole != nil
    }

    /// Once per vote: the end of a game, and in classic each day's vote (or the revote) and each dawn (the night's victim).
    private var revealKey: String? {
        if view.phase == .results, view.result != nil { return "end:\(view.round)" }
        if let c = view.classic, let lv = c.lastVote,
           (view.phase == .night && lv.day == c.day - 1) || (view.phase == .voting && c.voteRound == 2 && lv.day == c.day) {
            return "vote:\(view.round):\(lv.day):\(lv.round)"
        }
        if view.phase == .day, let c = view.classic, let dawn = c.dawns.last, dawn.day == c.day {
            return "dawn:\(view.round):\(dawn.day)"
        }
        return nil
    }

    private func startReveal(_ key: String?) {
        guard let key, key != revealed else { return }
        revealed = key
        sheet = nil
        story = false
        if key.hasPrefix("end:"), let r = view.result {
            beats = Reveal.forResult(r, names: view.seatNames, classic: view.classic)
        } else if key.hasPrefix("dawn:"), let dawn = view.classic?.dawns.last {
            beats = Reveal.forClassicDawn(dawn, names: view.seatNames)
        } else if let lv = view.classic?.lastVote {
            beats = Reveal.forClassicVote(lv, names: view.seatNames)
        }
    }

    /// Something for you to do right now: your night action, your question or kill, or your vote.
    private var yourTurn: Bool {
        guard !view.paused, let me = view.yourSeat else { return false }
        if let c = view.classic {
            switch view.phase {
            case .night where c.alive.contains(me):
                if c.wolfChooser == me { return c.wolfPicks?.isEmpty ?? true }
                return c.fellowWolves == nil && c.yourSuspect == nil
            case .voting: return c.alive.contains(me) && !view.yourVoteLocked
            default: return false
            }
        }
        switch view.phase {
        case .night:
            guard let p = view.prompt, !p.isDecoy else { return false }
            let acted = client.unread.map { u in view.step.map { u.round == view.round && u.stepIndex == $0.index } ?? false } ?? false
            return !acted
        case .voting: return !view.yourVoteLocked
        default: return false
        }
    }

    private var bouncing: Bool { yourTurn && !open && !reduceMotion }

    private var myTurn: Bool {
        view.phase == .night && !view.paused && view.prompt.map { !$0.isDecoy } == true
    }

    private var myRole: RoleId? {
        if let p = view.prompt, !p.isDecoy, let acting = p.actingAs { return acting }
        return view.startingRole
    }

    /// In the lobby, seats aren't fixed yet; the table lists players in join order.
    private var lobbyIndex: Int? { view.players.firstIndex { $0.id == view.youId } }
}

struct LinkBadge: View {
    let state: LinkState
    var body: some View {
        if state == .reconnecting || state == .connecting {
            Text("Reconnecting…").font(.caption.weight(.semibold)).padding(.horizontal, 10).padding(.vertical, 4)
                .background(Color.wolves.opacity(0.3), in: Capsule())
        }
    }
}

struct Notice: View {
    let text: String
    let dismiss: () -> Void
    var body: some View {
        Button(action: dismiss) {
            Text(text).font(.subheadline.weight(.semibold)).multilineTextAlignment(.leading)
                .padding(14).frame(maxWidth: .infinity, alignment: .leading)
                .background(Color.ink3, in: RoundedRectangle(cornerRadius: 14))
                .overlay(RoundedRectangle(cornerRadius: 14).stroke(Color.wolves.opacity(0.5)))
        }
        .buttonStyle(.plain)
        .padding(.horizontal, 16).padding(.top, 8)
        .task { try? await Task.sleep(for: .seconds(5)); dismiss() }
    }
}
