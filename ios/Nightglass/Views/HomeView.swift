// Start a room or join one with its code.

import SwiftUI

struct HomeView: View {
    @EnvironmentObject private var client: GameClient
    @State private var name = ""
    @State private var code = ""
    @State private var busy = false
    @State private var showServer = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                VStack(alignment: .leading, spacing: 6) {
                    Eyebrow("One night. One vote.")
                    Text("Nightglass").font(.serif(46)).foregroundStyle(Color.moon)
                    Text("Someone is lying.").foregroundStyle(Color.textDim)
                }
                .padding(.top, 40)

                Panel {
                    Eyebrow("Your name", color: .textDim)
                    TextField("", text: $name, prompt: Text("Name").foregroundStyle(Color.textFaint))
                        .textInputAutocapitalization(.words)
                        .autocorrectionDisabled()
                        .font(.system(size: 20, weight: .semibold))
                        .foregroundStyle(Color.text)
                        .submitLabel(.done)
                }

                Button("Start a room") { Task { await go { await client.create(name: trimmedName) } } }
                    .buttonStyle(PrimaryButton())
                    .disabled(trimmedName.isEmpty || busy)

                Panel {
                    Eyebrow("Join with a code", color: .textDim)
                    HStack(spacing: 12) {
                        TextField("", text: $code, prompt: Text("ABCD").foregroundStyle(Color.textFaint))
                            .textInputAutocapitalization(.characters)
                            .autocorrectionDisabled()
                            .font(.system(size: 26, weight: .bold).monospaced())
                            .tracking(4)
                            .foregroundStyle(Color.text)
                            .onChange(of: code) { _, v in code = String(v.uppercased().filter { $0.isLetter || $0.isNumber }.prefix(6)) }
                        Button("Join") { Task { await go { await client.join(code: code, name: trimmedName) } } }
                            .buttonStyle(QuietButton())
                            .frame(width: 100)
                            .disabled(trimmedName.isEmpty || code.count < 4 || busy)
                    }
                }

                DisclosureGroup(isExpanded: $showServer) {
                    TextField("", text: $client.serverURL, prompt: Text("https://nightglass.example.com"))
                        .keyboardType(.URL)
                        .textInputAutocapitalization(.never)
                        .autocorrectionDisabled()
                        .foregroundStyle(Color.text)
                        .padding(.top, 8)
                    Text("The Nightglass server everyone plays on. On your Wi-Fi it's http://<computer's IP>:5099.")
                        .font(.footnote).foregroundStyle(Color.textFaint)
                } label: {
                    Text("Server").foregroundStyle(Color.textDim)
                }
                .tint(Color.textDim)

                HowToPlay().padding(.top, 8)
            }
            .padding(20)
        }
        .scrollDismissesKeyboard(.interactively)
        .onAppear { if name.isEmpty { name = client.savedName } }
    }

    private var trimmedName: String { name.trimmingCharacters(in: .whitespacesAndNewlines) }

    private func go(_ action: () async -> Bool) async {
        busy = true
        _ = await action()
        busy = false
    }
}
