// The tray's upper part (slid up): your card and what you know, the lobby setup, or the review. Mirrors
// TrayDetails.razor and KnownSheet.razor in the web app. Everything else is in the ☰ menu (MenuViews.swift).

import SwiftUI

struct TrayDetails: View {
    let view: PlayerView
    let open: (MenuSheet) -> Void

    var body: some View {
        VStack(spacing: 18) {
            switch view.phase {
            case .lobby:
                LobbyView(view: view, details: true)
            case .results where view.classic != nil:
                ClassicResultsView(view: view, details: true)
            case .results:
                ResultsView(view: view, details: true)
            default:
                if let role = view.startingRole { RoleCard(role: role, seat: view.yourSeat ?? 0) }
            }

            if view.yourSeat != nil, view.startingRole != nil, view.phase != .lobby, view.phase != .results {
                // What you've learned goes with your card.
                Button("What you know") { open(.known) }.buttonStyle(QuietButton())
            }
        }
    }
}

/// What you know: everything you know so far (your card as dealt, what you saw at night, your pack). Mirrors KnownSheet.razor.
struct KnownSheet: View {
    @Environment(\.dismiss) private var dismiss
    let view: PlayerView

    var body: some View {
        let lines = view.knowledge.compactMap { Words.describe($0.event, names: view.seatNames, me: view.yourSeat) }
        ScrollView {
            VStack(alignment: .leading, spacing: 12) {
                Text("What you know").font(.serif(28)).foregroundStyle(Color.moon)
                if lines.isEmpty {
                    Text("Nothing yet.").foregroundStyle(Color.textDim)
                }
                ForEach(lines, id: \.self) { line in
                    Text(line).font(.system(size: 17, weight: .semibold)).foregroundStyle(Color.moon)
                        .padding(10).frame(maxWidth: .infinity, alignment: .leading)
                        .background(Color.village.opacity(0.12), in: RoundedRectangle(cornerRadius: 10))
                }
                Button("Done") { dismiss() }.buttonStyle(QuietButton()).padding(.top, 6)
            }
            .padding(20)
        }
        .background(Color.ink1)
        .presentationDetents([.medium, .large])
    }
}
