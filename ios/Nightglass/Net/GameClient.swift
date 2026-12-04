// The app's single connection to the Nightglass server, mirroring src/Nightglass.Web/Services/GameClient.cs:
// keeps the latest PlayerView, reconnects forever (phones lock and sleep) and rejoins the seat with the
// stored token after every reconnect.

import Foundation
import SwiftUI

enum LinkState { case offline, connecting, online, reconnecting }

struct Session: Codable, Equatable {
    var code: String
    var playerId: String
    var token: String
}

@MainActor
final class GameClient: ObservableObject {
    @Published private(set) var view: PlayerView?
    @Published private(set) var link: LinkState = .offline
    @Published var notice: String?               // a one-line message: errors, kicked, room closed
    @Published private(set) var session: Session?
    /// The game server, fixed when the app is built: NIGHTGLASS_SERVER in ios/project.yml (Info.plist NightglassServer).
    /// There's no setting for it in the app.
    let serverURL: String = (Bundle.main.object(forInfoDictionaryKey: "NightglassServer") as? String)
        .flatMap { $0.trimmingCharacters(in: .whitespaces).isEmpty ? nil : $0 } ?? "http://localhost:5099"

    /// Server clock minus local clock, so countdowns agree with the other phones.
    private(set) var clockOffsetMs: Int64 = 0
    var serverNowMs: Int64 { Int64(Date().timeIntervalSince1970 * 1000) + clockOffsetMs }

    private var hub: HubConnection?
    private var reconnecting: Task<Void, Never>?

    private enum Keys {
        static let session = "nightglass.session"
        static let name = "nightglass.name"
    }

    var savedName: String {
        get { UserDefaults.standard.string(forKey: Keys.name) ?? "" }
        set { UserDefaults.standard.set(newValue, forKey: Keys.name) }
    }

    init() {
        UserDefaults.standard.removeObject(forKey: "nightglass.server")   // an address typed into an older build
        if let data = UserDefaults.standard.data(forKey: Keys.session) {
            session = try? JSONDecoder().decode(Session.self, from: data)
        }
    }

    var baseURL: URL? {
        var text = serverURL.trimmingCharacters(in: .whitespacesAndNewlines)
        if !text.contains("://") { text = "https://" + text }
        while text.hasSuffix("/") { text.removeLast() }
        return URL(string: text)
    }

    // MARK: Connection

    private func connection() async throws -> HubConnection {
        guard let base = baseURL else { throw HubError.negotiate("that server address isn't valid") }
        if let hub, hub.isConnected, hub.baseURL == base { return hub }
        hub?.stop()
        let h = HubConnection(baseURL: base)
        h.on("View") { [weak self] data in self?.accept(data) }
        h.on("Kicked") { [weak self] data in self?.ended(reason: Self.string(data) ?? "You were removed from the room.") }
        h.on("RoomClosed") { [weak self] data in self?.ended(reason: Self.string(data) ?? "The room has closed.") }
        h.onClose = { [weak self] _ in self?.lost() }
        hub = h
        link = .connecting
        do {
            try await h.start()
        } catch {
            link = .offline
            throw error
        }
        link = .online
        return h
    }

    private static func string(_ data: Data) -> String? { try? JSONDecoder().decode(String.self, from: data) }

    private func accept(_ data: Data) {
        do {
            let v = try JSONDecoder().decode(PlayerView.self, from: data)
            clockOffsetMs = v.serverNowMs - Int64(Date().timeIntervalSince1970 * 1000)
            view = v
        } catch {
            notice = "This app is out of date with the server (\(error.localizedDescription))."
        }
    }

    private func ended(reason: String) {
        notice = reason
        view = nil
        save(session: nil)
    }

    /// The connection dropped: keep trying, then rejoin our seat.
    private func lost() {
        guard reconnecting == nil else { return }
        link = .reconnecting
        reconnecting = Task { [weak self] in
            var attempt = 0
            while !Task.isCancelled {
                guard let self else { return }
                let delays: [Double] = [0, 1, 2, 5]
                try? await Task.sleep(for: .seconds(delays[min(attempt, delays.count - 1)]))
                attempt += 1
                do {
                    _ = try await self.connection()
                    if let s = self.session { _ = try await self.rejoin(s) }
                    break
                } catch {
                    self.link = .reconnecting
                }
            }
            self?.reconnecting = nil
        }
    }

    /// Call when the app comes back to the foreground (the socket usually died while the phone was locked).
    func resume() {
        guard session != nil else { return }
        // Back from the background: a socket that went quiet while the phone was locked is dropped here, which
        // reconnects and rejoins, so the screen catches up with the room instead of staying on an old round.
        hub?.checkAlive(within: 20)
        if hub?.isConnected != true { lost() }
    }

    // MARK: Joining

    func create(name: String) async -> Bool {
        savedName = name
        return await join { try await $0.invoke("CreateRoom", [AnyEncodable(name)], as: JoinResult.self) }
    }

    func join(code: String, name: String) async -> Bool {
        savedName = name
        let c = code.trimmingCharacters(in: .whitespacesAndNewlines).uppercased()
        return await join { try await $0.invoke("JoinRoom", [AnyEncodable(c), AnyEncodable(name)], as: JoinResult.self) }
    }

    /// Rejoin the stored session (on launch and after reconnecting).
    func rejoinStored() async {
        guard let s = session else { return }
        do {
            _ = try await connection()
            let ok = try await rejoin(s)
            if !ok { save(session: nil) }
        } catch {
            lost()
        }
    }

    private func rejoin(_ s: Session) async throws -> Bool {
        let h = try await connection()
        let r = try await h.invoke("Rejoin", [AnyEncodable(s.code), AnyEncodable(s.token)], as: JoinResult.self)
        return r?.ok == true
    }

    private func join(_ call: (HubConnection) async throws -> JoinResult?) async -> Bool {
        do {
            let h = try await connection()
            guard let r = try await call(h) else { notice = "No answer from the server."; return false }
            guard r.ok, let code = r.roomCode, let id = r.playerId, let token = r.token else {
                notice = r.error ?? "Couldn't join."
                return false
            }
            save(session: Session(code: code, playerId: id, token: token))
            notice = nil
            return true
        } catch {
            notice = error.localizedDescription
            return false
        }
    }

    func leave() async {
        _ = await send("Leave")
        view = nil
        save(session: nil)
    }

    private func save(session s: Session?) {
        session = s
        if let s, let data = try? JSONEncoder().encode(s) {
            UserDefaults.standard.set(data, forKey: Keys.session)
        } else {
            UserDefaults.standard.removeObject(forKey: Keys.session)
        }
    }

    // MARK: Night results not yet read

    /// What this phone's own night action revealed: knowledge with since < sequence <= until, from the given round
    /// and step. The server can move on the moment after you act, so the result stays on screen until "Got it"
    /// (mirrors UiState.UnreadResults in the web app).
    struct UnreadResults: Equatable {
        var round: Int
        var stepIndex: Int
        var since: Int
        var until: Int

        func has(_ e: KnownEvent) -> Bool {
            if case .roleDealt = e.event { return false }
            return e.sequence > since && e.sequence <= until
        }
    }

    @Published private(set) var unread: UnreadResults?

    /// The player sent a real night action; anything they learn from here on in this step is theirs to read.
    func acted(round: Int, stepIndex: Int, knowledgeSeq: Int) {
        // A two-part action (the Pickpocket's look, then decide) keeps the start of the first part.
        if let u = unread, u.round == round, u.stepIndex == stepIndex { return }
        unread = UnreadResults(round: round, stepIndex: stepIndex, since: knowledgeSeq, until: knowledgeSeq)
    }

    /// Extend the unread window while the acting step is still on screen.
    func saw(round: Int, stepIndex: Int, knowledgeSeq: Int) {
        if var u = unread, u.round == round, u.stepIndex == stepIndex, knowledgeSeq > u.until {
            u.until = knowledgeSeq
            unread = u
        }
    }

    func readResults() { unread = nil }

    /// Lines of unread results to keep on screen, or none.
    func heldLines(_ v: PlayerView, onlyAfterStep: Bool) -> [String] {
        guard let u = unread, u.round == v.round else { return [] }
        if onlyAfterStep, u.stepIndex == v.step?.index { return [] }
        return v.knowledge.filter(u.has).compactMap { Words.describe($0.event, names: v.seatNames, me: v.yourSeat) }
    }

    // MARK: Actions

    /// Invoke a hub method that answers with an error string (nil = fine). Shows the error and returns false on failure.
    @discardableResult
    func send(_ method: String, _ args: AnyEncodable...) async -> Bool {
        await sendArgs(method, args)
    }

    @discardableResult
    func sendArgs(_ method: String, _ args: [AnyEncodable]) async -> Bool {
        do {
            let h = try await connection()
            if let error = try await h.invoke(method, args, as: String.self) {
                notice = error
                return false
            }
            return true
        } catch {
            notice = error.localizedDescription
            return false
        }
    }
}
