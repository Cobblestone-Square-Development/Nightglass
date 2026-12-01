// The night, step by step. Every phone gets a prompt of the same shape; players who aren't awake get a
// decoy and tap along, and decoy taps never leave the phone (see Prompt.cs and NightScreen.razor).

import SwiftUI

struct NightView: View {
    @EnvironmentObject private var client: GameClient
    let view: PlayerView

    @State private var selected: [Int] = []
    @State private var key = ""
    @State private var seenSeq = -1
    @State private var lastSeq = -1
    @State private var busy = false
    @State private var decoyTapped = false

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            if let step = view.step {
                VStack(alignment: .leading, spacing: 6) {
                    Eyebrow("Night · \(step.index + 1) of \(step.count)")
                    Text(Words.stepTitle(step.role)).font(.serif(30)).foregroundStyle(Color.moon)
                    StepDots(index: step.index, count: step.count)
                }
            }

            let held = client.heldLines(view, onlyAfterStep: true)
            if !held.isEmpty {
                HeldResults(lines: held) { client.readResults() }
            } else if view.paused || view.prompt == nil {
                Text("The night holds its breath…").foregroundStyle(Color.textDim).frame(maxWidth: .infinity)
            } else if let prompt = view.prompt {
                Panel { promptBody(prompt) }
            }

            if view.youAreHost, view.step?.overdue == true {
                VStack(alignment: .leading, spacing: 10) {
                    Text("Someone hasn't finished this step. Their phone may have locked.").foregroundStyle(Color.text)
                    Button("Skip their turn") { Task { await client.send("ForceStep") } }.buttonStyle(QuietButton())
                }
                .padding(14)
                .background(Color.wolves.opacity(0.15), in: RoundedRectangle(cornerRadius: 14))
            }

            Spacer(minLength: 0)
            if let role = view.startingRole { RoleCard(role: role, hint: "Hold to check your card") }
        }
        .onAppear(perform: track)
        .onChange(of: stateKey) { _, _ in track() }
        .onChange(of: maxSeq) { _, _ in
            lastSeq = maxSeq
            if let step = view.step { client.saw(round: view.round, stepIndex: step.index, knowledgeSeq: maxSeq) }
        }
    }

    // MARK: Prompt

    @ViewBuilder
    private func promptBody(_ p: Prompt) -> some View {
        if !p.isDecoy {
            if let acting = p.actingAs, acting != view.startingRole {
                Eyebrow("You wake as \(acting.withArticle) (Mimic)")
            }
            Text(Words.instruction(p)).font(.serif(19)).foregroundStyle(Color.text)
        } else if !fresh.isEmpty {
            Eyebrow("You're done for this step")
            Text("Keep tapping along so nobody can tell.").foregroundStyle(Color.textDim)
        } else {
            Eyebrow("Not your turn")
            Text("Tap along anyway, so nobody can tell who's awake.").foregroundStyle(Color.textDim)
        }

        ForEach(fresh, id: \.self) { line in
            Text(line).font(.system(size: 17, weight: .semibold)).foregroundStyle(Color.moon)
                .padding(10).frame(maxWidth: .infinity, alignment: .leading)
                .background(Color.village.opacity(0.12), in: RoundedRectangle(cornerRadius: 10))
        }

        switch p.kind {
        case .choosePlayers:
            grid {
                ForEach(view.seatNames.indices, id: \.self) { seat in
                    if seat != view.yourSeat || p.allowSelf {
                        ChoiceButton(title: seat == view.yourSeat ? "You" : view.seatNames[seat], selected: selected.contains(seat)) {
                            toggle(seat, max: p.count)
                        }
                    }
                }
            }
        case .chooseCenter:
            HStack(spacing: 10) {
                ForEach(0..<Words.centerCards, id: \.self) { i in
                    ChoiceButton(title: "\(i + 1)", selected: selected.contains(i)) { toggle(i, max: p.count) }
                        .accessibilityLabel("Center card \(i + 1)")
                }
            }
        case .pickpocketDecide:
            HStack(spacing: 10) {
                ChoiceButton(title: "Take it", selected: false) { Task { await act("PickpocketDecide", AnyEncodable(true)) } }
                ChoiceButton(title: "Keep mine", selected: false) { Task { await act("PickpocketDecide", AnyEncodable(false)) } }
            }
        default:
            EmptyView()
        }

        if p.kind == .choosePlayers || p.kind == .chooseCenter {
            Button(decoyTapped ? "✓" : "Confirm") { Task { await confirm(p) } }
                .buttonStyle(PrimaryButton())
                .disabled(selected.count != p.count || busy)
            if p.canPass {
                Button("Skip my action") { Task { await act("Pass") } }
                    .font(.footnote.weight(.semibold)).tint(Color.textDim).frame(maxWidth: .infinity)
            }
        } else if p.kind == .acknowledge {
            Button(decoyTapped ? "✓" : (p.actingAs == .sleepwalker ? "Sleepwalk" : "Got it")) { Task { await confirm(p) } }
                .buttonStyle(PrimaryButton())
                .disabled(busy)
        }
    }

    private func grid<C: View>(@ViewBuilder _ content: () -> C) -> some View {
        LazyVGrid(columns: [GridItem(.flexible(), spacing: 10), GridItem(.flexible(), spacing: 10)], spacing: 10, content: content)
    }

    // MARK: Results of this step, shown once

    private var maxSeq: Int { view.knowledge.map(\.sequence).max() ?? -1 }

    private var fresh: [String] {
        view.knowledge
            .filter { $0.sequence > seenSeq }
            .filter { if case .roleDealt = $0.event { return false } else { return true } }
            .compactMap { Words.describe($0.event, names: view.seatNames, me: view.yourSeat) }
    }

    private var stateKey: String {
        "\(view.round):\(view.step?.index ?? -1):\(view.prompt?.kind.rawValue ?? "-"):\(view.prompt?.isDecoy ?? false)"
    }

    /// New step (or the prompt changed shape): clear the selection and mark older results as seen.
    private func track() {
        let k = stateKey
        if k != key {
            let oldStep = key.split(separator: ":").dropFirst().first.map(String.init)
            let newStep = oldStep != nil && oldStep != String(view.step?.index ?? -1)
            if newStep || key.isEmpty { seenSeq = lastSeq }
            key = k
            selected = []
            decoyTapped = false
        }
        lastSeq = maxSeq
        if let step = view.step { client.saw(round: view.round, stepIndex: step.index, knowledgeSeq: maxSeq) }
    }

    // MARK: Actions

    private func toggle(_ value: Int, max: Int) {
        decoyTapped = false
        if let i = selected.firstIndex(of: value) { selected.remove(at: i); return }
        if max == 1 { selected = [] }
        if selected.count < max { selected.append(value) }
    }

    private func confirm(_ p: Prompt) async {
        if p.isDecoy {
            decoyTapped = true   // decoy taps never leave the phone
            selected = []
            return
        }
        switch p.kind {
        case .choosePlayers: await act("ChoosePlayers", AnyEncodable(selected))
        case .chooseCenter: await act("ChooseCenter", AnyEncodable(selected))
        default: await act("Acknowledge")
        }
    }

    private func act(_ method: String, _ args: AnyEncodable...) async {
        if view.prompt?.isDecoy == true { decoyTapped = true; return }
        busy = true
        if let step = view.step { client.acted(round: view.round, stepIndex: step.index, knowledgeSeq: lastSeq) }
        await client.sendArgs(method, args)
        busy = false
    }
}

/// What your own night action revealed, kept on screen after the night has moved on until you've read it.
struct HeldResults: View {
    let lines: [String]
    let onRead: () -> Void

    var body: some View {
        Panel {
            Eyebrow("What you saw")
            ForEach(lines, id: \.self) { line in
                Text(line).font(.system(size: 17, weight: .semibold)).foregroundStyle(Color.moon)
                    .padding(10).frame(maxWidth: .infinity, alignment: .leading)
                    .background(Color.village.opacity(0.12), in: RoundedRectangle(cornerRadius: 10))
            }
            Button("Got it", action: onRead).buttonStyle(PrimaryButton())
        }
    }
}
