// Nightglass for iPhone: the shared 3D table fills the screen (the same web page the web app shows), with the
// instructions written over it and native SwiftUI controls in a tray at the bottom. Same SignalR server as the web.

import SwiftUI
import UIKit

@main
struct NightglassApp: App {
    @StateObject private var client = GameClient()
    @Environment(\.scenePhase) private var scenePhase

    var body: some Scene {
        WindowGroup {
            RootView()
                .environmentObject(client)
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

/// The whole screen is the table. Instructions are written over the top of it; your controls sit in a tray that
/// stays at the bottom. The scene frames the table in the space between them.
struct GameScreen: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView
    @State private var hudBottom: CGFloat = 0
    @State private var trayHeight: CGFloat = 0
    @State private var contentHeight: CGFloat = 320

    var body: some View {
        GeometryReader { root in
            ZStack(alignment: .top) {
                TableScene(code: view.roomCode, seat: view.phase == .lobby ? lobbyIndex : view.yourSeat,
                           insetTop: hudBottom, insetBottom: trayHeight + root.safeAreaInsets.bottom)
                    .ignoresSafeArea()

                VStack(spacing: 0) {
                    VStack(spacing: 8) {
                        HStack {
                            if view.phase != .lobby {
                                Text(view.roomCode).font(.serif(15)).tracking(4).foregroundStyle(Color.textDim)
                            }
                            Spacer()
                            LinkBadge(state: client.link)
                        }
                        .frame(minHeight: 22)
                        TableHud(view: view)
                    }
                    .padding(.horizontal, 20)
                    .padding(.top, 4)
                    .allowsHitTesting(false)
                    .background(GeometryReader { g in
                        Color.clear.preference(key: HudBottom.self, value: g.frame(in: .global).maxY)
                    })

                    Spacer(minLength: 12)

                    tray(maxHeight: root.size.height * 0.52)
                        .background(GeometryReader { g in Color.clear.preference(key: TrayHeight.self, value: g.size.height) })
                }
            }
        }
        .onPreferenceChange(HudBottom.self) { hudBottom = $0 }
        .onPreferenceChange(TrayHeight.self) { trayHeight = $0 }
        .overlay {
            if view.paused {
                Text("Paused").font(.serif(28)).padding(.horizontal, 24).padding(.vertical, 12)
                    .background(.ultraThinMaterial, in: Capsule())
            }
        }
    }

    /// The controls: as tall as they need, up to about half the screen, then they scroll.
    private func tray(maxHeight: CGFloat) -> some View {
        ScrollView {
            controls.background(GeometryReader { g in Color.clear.preference(key: ContentHeight.self, value: g.size.height) })
        }
        .scrollBounceBehavior(.basedOnSize)
        .frame(height: min(max(contentHeight, 80), maxHeight))
        .frame(maxWidth: .infinity)
        .onPreferenceChange(ContentHeight.self) { contentHeight = $0 }
        .background {
            UnevenRoundedRectangle(topLeadingRadius: 22, topTrailingRadius: 22)
                .fill(Color.ink1.opacity(0.82))
                .background(.ultraThinMaterial, in: UnevenRoundedRectangle(topLeadingRadius: 22, topTrailingRadius: 22))
                .overlay(UnevenRoundedRectangle(topLeadingRadius: 22, topTrailingRadius: 22).stroke(Color.line))
                .ignoresSafeArea(edges: .bottom)
        }
    }

    private var controls: some View {
                Group {
                    switch view.phase {
                    case .lobby: LobbyView(view: view)
                    case .night where view.classic != nil: ClassicNightView(view: view)
                    case .day where view.classic != nil: ClassicDayView(view: view)
                    case .voting where view.classic != nil: ClassicVoteView(view: view)
                    case .results where view.classic != nil: ClassicResultsView(view: view)
                    case .night: NightView(view: view)
                    case .day: DayView(view: view)
                    case .voting: VoteView(view: view)
                    case .results: ResultsView(view: view)
                    case .unknown: Text("Update the app to keep playing.").foregroundStyle(Color.textDim)
                    }
                }
                .padding(.horizontal, 20)
                .padding(.top, 18)
                .padding(.bottom, 16)
                .frame(maxWidth: 560)
                .frame(maxWidth: .infinity)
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
