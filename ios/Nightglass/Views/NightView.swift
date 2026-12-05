// The night, step by step. Players who aren't awake get a decoy prompt, and their phone offers the mini games
// (NightGamesView) so there's still something to tap; none of it leaves the phone (see Prompt.cs and
// NightScreen.razor).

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
    /// This step, you tapped a center card blind (paired Werewolves don't see it).
    @State private var blindTapped = false

    var body: some View {
        let held = client.heldLines(view, onlyAfterStep: true)
        return VStack(alignment: .leading, spacing: 18) {
            if !held.isEmpty {
                HeldResults(lines: held) { client.readResults() }
            } else if !view.paused, let prompt = view.prompt {
                if prompt.isDecoy {
                    // Not your turn: what you just saw, then the mini games, so a tapping phone gives nothing away.
                    VStack(alignment: .leading, spacing: 12) {
                        if !fresh.isEmpty || blindTapped {
                            VStack(alignment: .leading, spacing: 10) {
                                ForEach(fresh, id: \.self) { line in
                                    Text(line).font(.system(size: 17, weight: .semibold)).foregroundStyle(Color.moon)
                                        .padding(10).frame(maxWidth: .infinity, alignment: .leading)
                                        .background(Color.village.opacity(0.12), in: RoundedRectangle(cornerRadius: 10))
                                }
                                if blindTapped {
                                    // Paired Werewolves tap a center card without seeing it: say so, so nobody waits for a card.
                                    Text("No center card for you: there's more than one wolf.").foregroundStyle(Color.textDim)
                                }
                            }
                        }
                        NightGamesView(belowResult: !fresh.isEmpty)
                    }
                } else {
                    VStack(alignment: .leading, spacing: 12) { promptBody(prompt) }
                }
            }

            if view.youAreHost, view.step?.overdue == true {
                Button("Skip their turn") { Task { await client.send("ForceStep") } }.buttonStyle(QuietButton())
                    // Under the mini games it needs the taller tray, or they'd scroll on a small phone.
                    .preference(key: NightGamesRoomKey.self, value: view.prompt?.isDecoy == true && held.isEmpty ? .tall : .none)
            }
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
        // What to do is written over the table (TableHud); the bar holds the choices.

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
            if newStep || key.isEmpty { seenSeq = lastSeq; blindTapped = false }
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
        if p.blind { blindTapped = true }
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
