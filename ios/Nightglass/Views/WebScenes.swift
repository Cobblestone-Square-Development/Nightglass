// The 3D scenes are the same web pages the server serves (src/Nightglass.Web/wwwroot/scene), so the web app and
// the iOS app draw exactly the same table and role models. The app ships that folder in its bundle (see
// project.yml) and serves it to its web views itself, so models load instantly and are never downloaded; only
// the live game state comes from the server.
//   nightglass-app://bundle/scene/table.html?room=CODE&you=SEAT&embed=1&server=URL   the shared table
//   nightglass-app://bundle/scene/role.html?role=Seer                                 one role's model

import SwiftUI
import UniformTypeIdentifiers
import WebKit

/// Serves files from the app bundle's copy of wwwroot to the web views.
final class BundledWeb: NSObject, WKURLSchemeHandler {
    static let scheme = "nightglass-app"
    static let root = Bundle.main.url(forResource: "wwwroot", withExtension: nil)?.standardizedFileURL

    /// A page in the bundle, or nil if the app was built without the web assets.
    static func url(_ path: String, query: [URLQueryItem]) -> URL? {
        guard let root, FileManager.default.fileExists(atPath: root.appendingPathComponent(path).path) else { return nil }
        var c = URLComponents()
        c.scheme = scheme
        c.host = "bundle"
        c.path = "/" + path
        c.queryItems = query
        return c.url
    }

    func webView(_ webView: WKWebView, start task: WKURLSchemeTask) {
        guard let url = task.request.url else { return }
        guard let root = Self.root else { return fail(task, url) }
        let file = root.appendingPathComponent(url.path.removingPercentEncoding ?? url.path).standardizedFileURL
        // Only files inside wwwroot.
        guard file.path.hasPrefix(root.path + "/"), let data = try? Data(contentsOf: file) else { return fail(task, url) }
        let headers = [
            "Content-Type": Self.mime(file.pathExtension),
            "Content-Length": String(data.count),
            "Access-Control-Allow-Origin": "*",
        ]
        task.didReceive(HTTPURLResponse(url: url, statusCode: 200, httpVersion: "HTTP/1.1", headerFields: headers)!)
        task.didReceive(data)
        task.didFinish()
    }

    func webView(_ webView: WKWebView, stop task: WKURLSchemeTask) {}

    private func fail(_ task: WKURLSchemeTask, _ url: URL) {
        task.didReceive(HTTPURLResponse(url: url, statusCode: 404, httpVersion: "HTTP/1.1", headerFields: nil)!)
        task.didFinish()
    }

    private static func mime(_ ext: String) -> String {
        switch ext.lowercased() {
        case "html": return "text/html; charset=utf-8"
        case "js", "mjs": return "text/javascript; charset=utf-8"   // ES modules need a JavaScript type
        case "css": return "text/css; charset=utf-8"
        case "glb": return "model/gltf-binary"
        case "json": return "application/json"
        case "svg": return "image/svg+xml"
        default: return UTType(filenameExtension: ext)?.preferredMIMEType ?? "application/octet-stream"
        }
    }
}

struct WebPage: UIViewRepresentable {
    let url: URL?
    var transparent = false
    var interactive = true
    /// JavaScript run once the page has loaded, and again whenever it changes.
    var script: String? = nil
    /// Messages the page posts to `window.webkit.messageHandlers.nightglass`.
    var onMessage: ((String) -> Void)? = nil

    func makeUIView(context: Context) -> WKWebView {
        let config = WKWebViewConfiguration()
        config.setURLSchemeHandler(BundledWeb(), forURLScheme: BundledWeb.scheme)
        let web = WKWebView(frame: .zero, configuration: config)
        web.isOpaque = !transparent
        web.backgroundColor = transparent ? .clear : UIColor(Color.ink0)
        web.scrollView.backgroundColor = web.backgroundColor
        web.scrollView.isScrollEnabled = false
        web.scrollView.bounces = false
        web.scrollView.contentInsetAdjustmentBehavior = .never
        web.isUserInteractionEnabled = interactive
        web.navigationDelegate = context.coordinator
        context.coordinator.script = script
        context.coordinator.onMessage = onMessage
        if onMessage != nil { web.configuration.userContentController.add(context.coordinator, name: "nightglass") }
        if let url { web.load(URLRequest(url: url)) }
        context.coordinator.loaded = url
        return web
    }

    func updateUIView(_ web: WKWebView, context: Context) {
        let c = context.coordinator
        c.onMessage = onMessage
        if url != c.loaded {
            c.loaded = url
            c.script = script
            if let url { web.load(URLRequest(url: url)) }
            return
        }
        if script != c.script {
            c.script = script
            if let script, !web.isLoading { web.evaluateJavaScript(script) }
        }
    }

    func makeCoordinator() -> Coordinator { Coordinator() }

    final class Coordinator: NSObject, WKNavigationDelegate, WKScriptMessageHandler {
        var loaded: URL?
        var script: String?
        var onMessage: ((String) -> Void)?

        func userContentController(_ controller: WKUserContentController, didReceive message: WKScriptMessage) {
            if let text = message.body as? String { onMessage?(text) }
        }

        func webView(_ web: WKWebView, didFinish navigation: WKNavigation!) {
            if let script { web.evaluateJavaScript(script) }
        }
    }
}

/// The candlelit table for this room, filling the screen, with your seat marked. The insets are the points covered
/// by the instructions (top) and the tray (bottom); the scene frames the table between them. Both are sent to the
/// page as they change, so it never reloads.
struct TableScene: View {
    @EnvironmentObject private var client: GameClient
    let code: String
    let seat: Int?
    var insetTop: CGFloat = 0
    var insetBottom: CGFloat = 0
    /// Your role and whether it's your turn: your figure changes into your role while you act at night. Only this
    /// phone's own table hears it.
    var myRole: RoleId? = nil
    var myTurn = false

    /// Until the scene has drawn its first frame (three.js and the figures take a moment), a moon instead of a blank screen.
    @State private var ready = false

    var body: some View {
        WebPage(url: url, script: script, onMessage: { message in
            if message == "ready" { withAnimation(.easeOut(duration: 0.6)) { ready = true } }
        })
        .background(Color.ink0)
        .overlay {
            if !ready {
                ZStack {
                    Color.ink0
                    VStack(spacing: 18) {
                        Circle()
                            .fill(RadialGradient(colors: [Color(hex: 0xfbf6e6), Color(hex: 0xd9cfae)], center: .topLeading, startRadius: 4, endRadius: 70))
                            .frame(width: 84, height: 84)
                            .shadow(color: Color.moon.opacity(0.45), radius: 30)
                        Text("Setting the table…").foregroundStyle(Color.textDim)
                    }
                }
                .transition(.opacity)
            }
        }
        .accessibilityLabel("The table, with every player")
    }

    private var script: String {
        let role = myRole.map { "'\($0.rawValue)'" } ?? "null"
        return "window.nightglassScene && (nightglassScene.setYou(\(seat.map(String.init) ?? "null")), "
            + "nightglassScene.setInsets(\(Int(insetTop.rounded())), \(Int(insetBottom.rounded()))), "
            + "nightglassScene.setMe(\(role), \(myTurn)))"
    }

    private var url: URL? {
        guard let base = client.baseURL else { return nil }
        let query = [URLQueryItem(name: "room", value: code), URLQueryItem(name: "embed", value: "1")]
        // From the bundle, telling the page which server runs the game; else straight from the server.
        if let bundled = BundledWeb.url("scene/table.html", query: query + [URLQueryItem(name: "server", value: base.absoluteString)]) {
            return bundled
        }
        var c = URLComponents(url: base.appendingPathComponent("scene/table.html"), resolvingAgainstBaseURL: false)
        c?.queryItems = query
        return c?.url
    }
}

/// A role's animated 3D model.
struct RoleModel: View {
    @EnvironmentObject private var client: GameClient
    let role: RoleId

    var body: some View {
        WebPage(url: url, transparent: true, interactive: false)
            .accessibilityHidden(true)
    }

    private var url: URL? {
        guard role != .unknown else { return nil }
        let query = [URLQueryItem(name: "role", value: role.rawValue)]
        if let bundled = BundledWeb.url("scene/role.html", query: query) { return bundled }
        guard let base = client.baseURL else { return nil }
        var c = URLComponents(url: base.appendingPathComponent("scene/role.html"), resolvingAgainstBaseURL: false)
        c?.queryItems = query
        return c?.url
    }
}
