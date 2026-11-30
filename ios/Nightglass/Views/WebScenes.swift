// The 3D scenes are web pages the server already serves (src/Nightglass.Web/wwwroot/scene), shown in a
// WKWebView so the web app and the iOS app draw exactly the same table and role models.
//   /scene/table.html?room=CODE&you=SEAT&embed=1   the shared table (public information only)
//   /scene/role.html?role=Seer                      one role's animated model, transparent background

import SwiftUI
import WebKit

struct WebPage: UIViewRepresentable {
    let url: URL?
    var transparent = false
    var interactive = true

    func makeUIView(context: Context) -> WKWebView {
        let config = WKWebViewConfiguration()
        config.allowsInlineMediaPlayback = true
        config.mediaTypesRequiringUserActionForPlayback = []
        let web = WKWebView(frame: .zero, configuration: config)
        web.isOpaque = !transparent
        web.backgroundColor = transparent ? .clear : UIColor(Color.ink0)
        web.scrollView.backgroundColor = web.backgroundColor
        web.scrollView.isScrollEnabled = false
        web.scrollView.bounces = false
        web.scrollView.contentInsetAdjustmentBehavior = .never
        web.isUserInteractionEnabled = interactive
        if let url { web.load(URLRequest(url: url)) }
        context.coordinator.loaded = url
        return web
    }

    func updateUIView(_ web: WKWebView, context: Context) {
        guard url != context.coordinator.loaded else { return }
        context.coordinator.loaded = url
        if let url { web.load(URLRequest(url: url)) }
    }

    func makeCoordinator() -> Coordinator { Coordinator() }
    final class Coordinator { var loaded: URL? }
}

/// The candlelit table for this room, with your seat marked.
struct TableScene: View {
    @EnvironmentObject private var client: GameClient
    let code: String
    let seat: Int?

    var body: some View {
        WebPage(url: url)
            .background(Color.ink0)
            .accessibilityLabel("The table, with every player")
    }

    private var url: URL? {
        guard let base = client.baseURL else { return nil }
        var c = URLComponents(url: base.appendingPathComponent("scene/table.html"), resolvingAgainstBaseURL: false)
        c?.queryItems = [URLQueryItem(name: "room", value: code), URLQueryItem(name: "embed", value: "1")]
            + (seat.map { [URLQueryItem(name: "you", value: String($0))] } ?? [])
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
        guard let base = client.baseURL, role != .unknown else { return nil }
        var c = URLComponents(url: base.appendingPathComponent("scene/role.html"), resolvingAgainstBaseURL: false)
        c?.queryItems = [URLQueryItem(name: "role", value: role.rawValue)]
        return c?.url
    }
}
