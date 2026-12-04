// Join a room or host one, with the ☰ menu for How to play and All roles: the same screen as the web app's home
// page (Home.razor). The server is set at build time
// (NIGHTGLASS_SERVER in ios/project.yml).

import SwiftUI

struct HomeView: View {
    @EnvironmentObject private var client: GameClient
    @State private var joining = true
    @State private var name = ""
    @State private var code = ""
    @State private var busy = false
    @State private var sheet: MenuSheet?

    var body: some View {
        ScrollView {
            VStack(spacing: 18) {
                // The moon and the name, centred, as on the web.
                VStack(spacing: 14) {
                    Circle()
                        .fill(RadialGradient(colors: [Color(hex: 0xfbf6e6), Color(hex: 0xd9cfae)], center: .topLeading,
                                             startRadius: 4, endRadius: 70))
                        .frame(width: 84, height: 84)
                        .shadow(color: Color.moon.opacity(0.45), radius: 30)
                    Text("Nightglass").font(.serif(44)).foregroundStyle(Color.moon)
                }
                .padding(.top, 56)
                .padding(.bottom, 18)

                // Join a room | Host a game
                HStack(spacing: 0) {
                    tab("Join a room", selected: joining) { joining = true }
                    tab("Host a game", selected: !joining) { joining = false }
                }
                .padding(4)
                .background(Color.ink2, in: Capsule())
                .overlay(Capsule().stroke(Color.line))

                VStack(alignment: .leading, spacing: 14) {
                    if joining {
                        field("Room code") {
                            TextField("", text: $code)
                                .textInputAutocapitalization(.characters)
                                .autocorrectionDisabled()
                                .font(.system(size: 24, weight: .bold).monospaced())
                                .tracking(6)
                                .onChange(of: code) { _, v in code = String(v.uppercased().filter { $0.isLetter || $0.isNumber }.prefix(4)) }
                        }
                    }
                    field("Your name") {
                        TextField("", text: $name)
                            .textInputAutocapitalization(.words)
                            .autocorrectionDisabled()
                            .submitLabel(.go)
                            .onSubmit { Task { await submit() } }
                    }
                    Button(busy ? "One moment…" : joining ? "Join" : "Create room") { Task { await submit() } }
                        .buttonStyle(PrimaryButton())
                        .disabled(!canSubmit)
                }

            }
            .padding(.horizontal, 20)
            .padding(.bottom, 30)
            .frame(maxWidth: 480)
            .frame(maxWidth: .infinity)
        }
        .scrollDismissesKeyboard(.interactively)
        // ☰: How to play and All roles, before you're in a room.
        .overlay(alignment: .topTrailing) {
            GameMenu(view: nil) { sheet = $0 }.padding(.trailing, 20).padding(.top, 4)
        }
        .sheet(item: $sheet) { which in
            switch which {
            case .roles: RolesSheet(view: nil)
            default: GuideSheet(view: nil)
            }
        }
        .onAppear { if name.isEmpty { name = client.savedName } }
    }

    private var trimmedName: String { name.trimmingCharacters(in: .whitespacesAndNewlines) }
    private var canSubmit: Bool { !busy && !trimmedName.isEmpty && (!joining || code.count == 4) }

    private func submit() async {
        guard canSubmit else { return }
        busy = true
        _ = joining ? await client.join(code: code, name: trimmedName) : await client.create(name: trimmedName)
        busy = false
    }

    private func tab(_ title: String, selected: Bool, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text(title)
                .font(.system(size: 15, weight: .semibold))
                .frame(maxWidth: .infinity, minHeight: 42)
                .foregroundStyle(selected ? Color.text : Color.textDim)
                .background(selected ? Color.ink4 : Color.clear, in: Capsule())
        }
        .buttonStyle(.plain)
    }

    private func field<Content: View>(_ label: String, @ViewBuilder _ content: () -> Content) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            Text(label).font(.footnote).foregroundStyle(Color.textDim)
            content()
                .font(.system(size: 18, weight: .semibold))
                .foregroundStyle(Color.text)
                .padding(.horizontal, 14)
                .frame(minHeight: 52)
                .background(Color.ink2, in: RoundedRectangle(cornerRadius: 10))
                .overlay(RoundedRectangle(cornerRadius: 10).stroke(Color.line))
        }
    }
}
