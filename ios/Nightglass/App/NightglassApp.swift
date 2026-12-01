// Nightglass for iPhone: native SwiftUI screens over the same SignalR server as the web app, with the
// shared 3D table (a web page the server serves) above them.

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

/// The table on top, your phone's part of the game below it.
struct GameScreen: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    var body: some View {
        VStack(spacing: 0) {
            TableScene(code: view.roomCode, seat: view.phase == .lobby ? lobbyIndex : view.yourSeat)
                .frame(height: view.phase == .night ? 170 : 240)
                .overlay(alignment: .topTrailing) { LinkBadge(state: client.link).padding(10) }
                .overlay(alignment: .bottom) {
                    LinearGradient(colors: [.clear, .ink1], startPoint: .top, endPoint: .bottom).frame(height: 40)
                }
            ScrollView {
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
                .padding(.bottom, 24)
                .frame(maxWidth: 560)
                .frame(maxWidth: .infinity)
            }
            .scrollBounceBehavior(.basedOnSize)
        }
        .ignoresSafeArea(edges: .top)
        .overlay {
            if view.paused {
                Text("Paused").font(.serif(28)).padding(.horizontal, 24).padding(.vertical, 12)
                    .background(.ultraThinMaterial, in: Capsule())
            }
        }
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
