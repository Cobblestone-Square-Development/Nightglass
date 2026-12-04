// A small ASP.NET Core SignalR client: the JSON hub protocol over a WebSocket, which is all the
// Nightglass hub needs (invocations with results, server-to-client calls, pings). No dependencies.
// Protocol: https://github.com/dotnet/aspnetcore/blob/main/src/SignalR/docs/specs/HubProtocol.md

import Foundation

enum HubError: LocalizedError {
    case notConnected
    case negotiate(String)
    case handshake(String)
    case server(String)
    case closed

    var errorDescription: String? {
        switch self {
        case .notConnected: return "Not connected to the server."
        case .negotiate(let m): return "Can't reach the server (\(m))."
        case .handshake(let m): return "The server refused the connection (\(m))."
        case .server(let m): return m
        case .closed: return "The connection closed."
        }
    }
}

/// A value of any Encodable type, so invocation arguments of mixed types can be encoded together.
/// A SignalR invocation message (a type can't be nested in a generic function, so it lives here).
private struct HubInvocation: Encodable {
    var type = 1
    var invocationId: String
    var target: String
    var arguments: [AnyEncodable]
}

struct AnyEncodable: Encodable {
    private let encodeValue: (Encoder) throws -> Void
    init<T: Encodable>(_ value: T) { encodeValue = value.encode }
    func encode(to encoder: Encoder) throws { try encodeValue(encoder) }
}

@MainActor
final class HubConnection: NSObject {
    private static let separator: Character = "\u{1e}"

    let baseURL: URL
    private let path: String
    private var socket: URLSessionWebSocketTask?
    private lazy var session = URLSession(configuration: .default)
    private var handlers: [String: (Data) -> Void] = [:]
    private var pending: [String: CheckedContinuation<Data?, Error>] = [:]
    private var handshake: CheckedContinuation<Void, Error>?
    private var nextId = 0
    private var pingTask: Task<Void, Never>?
    /// When we last heard anything from the server. It pings every 15 seconds, so 30 seconds of silence means the
    /// socket is dead even if iOS hasn't said so (typical after the phone was locked or the app was in the background).
    private var lastHeard = Date()
    private var generation = 0

    private(set) var isConnected = false
    /// Called when an established connection drops (not when `stop()` is called).
    var onClose: ((Error?) -> Void)?

    init(baseURL: URL, path: String = "hub") {
        self.baseURL = baseURL
        self.path = path
    }

    /// Register a handler for a server-to-client method. The handler gets the JSON of the first argument.
    func on(_ method: String, _ handler: @escaping (Data) -> Void) {
        handlers[method.lowercased()] = handler
    }

    // MARK: Connect

    func start() async throws {
        stop()
        generation += 1
        let gen = generation

        // 1. Negotiate (gives the connection token for the WebSocket URL).
        var negotiate = URLComponents(url: baseURL.appendingPathComponent(path).appendingPathComponent("negotiate"), resolvingAgainstBaseURL: false)!
        negotiate.queryItems = [URLQueryItem(name: "negotiateVersion", value: "1")]
        var request = URLRequest(url: negotiate.url!)
        request.httpMethod = "POST"
        request.timeoutInterval = 15
        let (data, response) = try await session.data(for: request)
        guard (response as? HTTPURLResponse)?.statusCode == 200 else {
            throw HubError.negotiate("HTTP \((response as? HTTPURLResponse)?.statusCode ?? 0)")
        }
        struct Negotiation: Decodable { var connectionToken: String?; var connectionId: String?; var error: String? }
        let n = try JSONDecoder().decode(Negotiation.self, from: data)
        if let e = n.error { throw HubError.negotiate(e) }
        guard let token = n.connectionToken ?? n.connectionId else { throw HubError.negotiate("no connection token") }

        // 2. Open the WebSocket.
        var ws = URLComponents(url: baseURL.appendingPathComponent(path), resolvingAgainstBaseURL: false)!
        ws.scheme = (ws.scheme == "https") ? "wss" : "ws"
        ws.queryItems = [URLQueryItem(name: "id", value: token)]
        let socket = session.webSocketTask(with: ws.url!)
        self.socket = socket
        socket.resume()
        receive(gen)

        // 3. Handshake: ask for the JSON protocol and wait for the empty reply.
        try await withCheckedThrowingContinuation { (c: CheckedContinuation<Void, Error>) in
            handshake = c
            send(#"{"protocol":"json","version":1}"#)
        }
        isConnected = true
        lastHeard = Date()
        startPings(gen)
    }

    func stop() {
        generation += 1
        pingTask?.cancel()
        pingTask = nil
        socket?.cancel(with: .normalClosure, reason: nil)
        socket = nil
        isConnected = false
        if let c = handshake { handshake = nil; c.resume(throwing: HubError.closed) }
        failAll(HubError.closed)
    }

    // MARK: Invoke

    /// Call a hub method and decode its result (nil if the method returned null).
    func invoke<T: Decodable>(_ method: String, _ args: [AnyEncodable] = [], as type: T.Type = T.self) async throws -> T? {
        guard isConnected else { throw HubError.notConnected }
        nextId += 1
        let id = String(nextId)
        let body = try JSONEncoder().encode(HubInvocation(invocationId: id, target: method, arguments: args))
        let data: Data? = try await withCheckedThrowingContinuation { (c: CheckedContinuation<Data?, Error>) in
            pending[id] = c
            send(String(decoding: body, as: UTF8.self))
        }
        guard let data else { return nil }
        return try JSONDecoder().decode(T.self, from: data)
    }

    // MARK: Wire

    private func send(_ json: String) {
        socket?.send(.string(json + String(Self.separator))) { [weak self] error in
            guard let error else { return }
            Task { @MainActor in self?.dropped(error) }
        }
    }

    private func receive(_ gen: Int) {
        socket?.receive { [weak self] result in
            Task { @MainActor in
                guard let self, gen == self.generation else { return }
                switch result {
                case .failure(let error):
                    self.dropped(error)
                case .success(let message):
                    switch message {
                    case .string(let text): self.handle(text)
                    case .data(let data): self.handle(String(decoding: data, as: UTF8.self))
                    @unknown default: break
                    }
                    self.receive(gen)
                }
            }
        }
    }

    private func handle(_ text: String) {
        lastHeard = Date()
        for frame in text.split(separator: Self.separator, omittingEmptySubsequences: true) {
            guard let data = frame.data(using: .utf8),
                  let obj = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else { continue }

            if let c = handshake {
                handshake = nil
                if let error = obj["error"] as? String { c.resume(throwing: HubError.handshake(error)) } else { c.resume() }
                continue
            }

            switch obj["type"] as? Int {
            case 1: // Invocation from the server
                guard let target = (obj["target"] as? String)?.lowercased(), let handler = handlers[target] else { break }
                let args = obj["arguments"] as? [Any] ?? []
                if let first = args.first, let json = try? JSONSerialization.data(withJSONObject: first, options: [.fragmentsAllowed]) {
                    handler(json)
                }
            case 3: // Completion
                guard let id = obj["invocationId"] as? String, let c = pending.removeValue(forKey: id) else { break }
                if let error = obj["error"] as? String {
                    c.resume(throwing: HubError.server(error))
                } else if let result = obj["result"], !(result is NSNull),
                          let json = try? JSONSerialization.data(withJSONObject: result, options: [.fragmentsAllowed]) {
                    c.resume(returning: json)
                } else {
                    c.resume(returning: nil)
                }
            case 7: // Close
                dropped(HubError.server(obj["error"] as? String ?? "The server closed the connection."))
            default: // 6 = ping, others ignored
                break
            }
        }
    }

    private func startPings(_ gen: Int) {
        pingTask = Task { [weak self] in
            var tick = 0
            while !Task.isCancelled {
                try? await Task.sleep(for: .seconds(5))
                guard let self, gen == self.generation else { return }
                tick += 1
                if tick % 3 == 0 { self.send(#"{"type":6}"#) }
                if self.checkAlive(within: 30) == false { return }
            }
        }
    }

    /// Drop the connection (so the client reconnects and rejoins) if the server has been silent for too long.
    /// Returns whether the connection is still considered alive.
    @discardableResult
    func checkAlive(within seconds: TimeInterval = 20) -> Bool {
        guard isConnected else { return false }
        guard Date().timeIntervalSince(lastHeard) > seconds else { return true }
        dropped(HubError.server("The connection went quiet."))
        return false
    }

    private func dropped(_ error: Error) {
        guard socket != nil else { return }
        let wasConnected = isConnected
        generation += 1
        pingTask?.cancel()
        socket?.cancel(with: .goingAway, reason: nil)
        socket = nil
        isConnected = false
        if let c = handshake { handshake = nil; c.resume(throwing: error) }
        failAll(error)
        if wasConnected { onClose?(error) }
    }

    private func failAll(_ error: Error) {
        let waiting = pending
        pending.removeAll()
        waiting.values.forEach { $0.resume(throwing: error) }
    }
}
