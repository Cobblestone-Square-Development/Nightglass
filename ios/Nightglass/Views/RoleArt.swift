// A role's character as drawn for its card: the same pictures as the web app's cards (wwwroot/cards), from the app's
// bundle, or from the server when the app was built without the web assets.

import SwiftUI
import UIKit

struct RoleArt: View {
    @EnvironmentObject private var client: GameClient
    let role: RoleId
    /// Picks one of the role's looks (the Villager has two); a seat always gets the same one, as at the table.
    var seat = 0

    var body: some View {
        Group {
            if let image = Self.bundled(path) {
                Image(uiImage: image).resizable().scaledToFit()
            } else if let url = client.baseURL?.appendingPathComponent(path) {
                AsyncImage(url: url) { $0.resizable().scaledToFit() } placeholder: { Color.clear }
            }
        }
        .shadow(color: .black.opacity(0.45), radius: 8, y: 6)
        .accessibilityHidden(true)
    }

    /// Roles with more than one look; keep in step with RoleModels.Looks on the web.
    private static let looks: [RoleId: Int] = [.villager: 2]

    /// "cards/nightwatch.webp", "cards/villager-2.webp" (the second look), and so on.
    var path: String {
        let look = abs(seat) % (Self.looks[role] ?? 1)
        return "cards/\(role.rawValue.lowercased())\(look == 0 ? "" : "-\(look + 1)").webp"
    }

    private static let cache = NSCache<NSString, UIImage>()

    private static func bundled(_ path: String) -> UIImage? {
        if let hit = cache.object(forKey: path as NSString) { return hit }
        guard let root = BundledWeb.root, let image = UIImage(contentsOfFile: root.appendingPathComponent(path).path) else { return nil }
        cache.setObject(image, forKey: path as NSString)
        return image
    }
}
