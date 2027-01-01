// 声で話しかける(Mac版)。macOS 26 からの Speech の聞き取り(SpeechAnalyzer)を使う。
// Macの中だけで処理し、音は保存も送信もしない。MascotTalk.m の「話す」ボタンから呼ばれる。
import AVFoundation
import AppKit
import Foundation
import Speech

/// 音を渡すと文字を返す
@available(macOS 26.0, *)
final class Listener {
    private var analyzer: SpeechAnalyzer?
    private var feed: AsyncStream<AnalyzerInput>.Continuation?
    private var converter: AVAudioConverter?
    private var format: AVAudioFormat?
    private var reading: Task<Void, Never>?
    private var fixed = "", loose = ""
    var text: String { fixed + loose }

    /// 日本語の聞き取りの部品が入っていなければ false(勝手にダウンロードはしない)
    func begin(from source: AVAudioFormat, names: [String], heard: @escaping (String) -> Void) async throws -> Bool {
        guard let ja = await SpeechTranscriber.supportedLocale(equivalentTo: Locale(identifier: "ja-JP")),
              await SpeechTranscriber.installedLocales.contains(where: { $0.identifier == ja.identifier }) else { return false }
        let t = SpeechTranscriber(locale: ja, preset: .progressiveTranscription)
        guard let f = await SpeechAnalyzer.bestAvailableAudioFormat(compatibleWith: [t]), let c = AVAudioConverter(from: source, to: f) else { return false }
        let a = SpeechAnalyzer(modules: [t])
        let words = AnalysisContext()
        words.contextualStrings[.general] = names
        try await a.setContext(words)
        let (stream, input) = AsyncStream.makeStream(of: AnalyzerInput.self)
        format = f; converter = c; analyzer = a; feed = input
        reading = Task {
            do {
                for try await r in t.results {
                    let s = String(r.text.characters)
                    if r.isFinal { self.fixed += s; self.loose = "" } else { self.loose = s }
                    heard(self.text)
                }
            } catch { NSLog("[ear] 聞き取りの失敗: %@", error.localizedDescription) }
        }
        try await a.start(inputSequence: stream)
        return true
    }
    /// マイクの音を渡す(音の処理の流れから呼ばれる)
    func add(_ b: AVAudioPCMBuffer) {
        guard let c = converter, let f = format, let feed = feed,
              let out = AVAudioPCMBuffer(pcmFormat: f, frameCapacity: AVAudioFrameCount(Double(b.frameLength) * f.sampleRate / b.format.sampleRate) + 64) else { return }
        var used = false
        var e: NSError?
        c.convert(to: out, error: &e) { _, s in
            if used { s.pointee = .noDataNow; return nil }
            used = true; s.pointee = .haveData; return b
        }
        if e == nil && out.frameLength > 0 { feed.yield(AnalyzerInput(buffer: out)) }
    }
    /// 終える。まだ確定していない分も確定させて返す
    func end() async -> String {
        feed?.finish(); feed = nil
        try? await analyzer?.finalizeAndFinishThroughEndOfInput()
        await reading?.value
        analyzer = nil
        return text.trimmingCharacters(in: .whitespacesAndNewlines)
    }
}

/// マイクを開き、黙ると自動で止まる。知らせは C の関数で返す
final class Ear {
    typealias Tell = @convention(c) (Int32, UnsafePointer<CChar>) -> Void
    enum Kind: Int32 { case state, partial, final, notice }
    enum State: String { case off, preparing, on, finishing }
    static let shared = Ear()
    var tell: Tell?
    private(set) var state = State.off { didSet { send(.state, state.rawValue) } }
    private var engine: AVAudioEngine?
    private var listener: AnyObject?
    private var watch: Timer?
    private var last = Date()
    private var any = false
    private var round = 0
    private func send(_ k: Kind, _ s: String) { s.withCString { tell?(k.rawValue, $0) } }

    /// file は試すとき用(マイクの代わりに音のファイルを聞かせる)
    func start(file: String?, names: [String]) {
        guard state == .off else { return }
        guard #available(macOS 26.0, *) else { send(.notice, "声の入力は macOS 26 から使えます"); return }
        if file == nil {
            switch AVCaptureDevice.authorizationStatus(for: .audio) {
            case .authorized: break
            case .notDetermined:
                AVCaptureDevice.requestAccess(for: .audio) { ok in DispatchQueue.main.async { ok ? self.start(file: nil, names: names) : self.send(.notice, "マイクが許可されていません") } }
                return
            default:
                send(.notice, "設定でマイクを許可してください")
                NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Microphone")!)
                return
            }
        }
        state = .preparing
        round += 1
        let mine = round, l = Listener()
        listener = l
        var e: AVAudioEngine?, f: AVAudioFile?, format: AVAudioFormat?
        if let p = file { f = try? AVAudioFile(forReading: URL(fileURLWithPath: p)); format = f?.processingFormat }
        else { e = AVAudioEngine(); format = e!.inputNode.outputFormat(forBus: 0) }
        guard let source = format, source.sampleRate > 0, source.channelCount > 0 else { state = .off; send(.notice, "マイクが見つかりません"); return }
        Task { @MainActor in
            do {
                let ok = try await l.begin(from: source, names: names) { s in
                    DispatchQueue.main.async {
                        guard mine == self.round, self.state == .on, !s.isEmpty else { return }
                        self.last = Date(); self.any = true
                        self.send(.partial, s)
                    }
                }
                guard mine == self.round, self.state == .preparing else { _ = await l.end(); return }
                guard ok else { self.state = .off; self.send(.notice, "日本語の聞き取りの部品がありません"); return }
                if let e = e { try Self.open(e, source, l); self.engine = e }
                self.any = false; self.last = Date(); self.state = .on
                self.watchSilence()
                if let f = f {
                    Task.detached {
                        while f.framePosition < f.length, let b = AVAudioPCMBuffer(pcmFormat: source, frameCapacity: 4096), (try? f.read(into: b)) != nil {
                            l.add(b); try? await Task.sleep(nanoseconds: UInt64(Double(b.frameLength) / source.sampleRate * 1e9))
                        }
                    }
                }
            } catch {
                NSLog("[ear] 声の入力に失敗: %@", error.localizedDescription)
                guard mine == self.round else { return }
                self.shut(); self.listener = nil; self.state = .off; self.send(.notice, "マイクを使えませんでした")
            }
        }
    }
    /// 音は別の流れから届くので、画面の流れ(MainActor)に属さない所で受ける
    @available(macOS 26.0, *)
    private nonisolated static func open(_ e: AVAudioEngine, _ f: AVAudioFormat, _ l: Listener) throws {
        e.inputNode.installTap(onBus: 0, bufferSize: 4096, format: f) { b, _ in l.add(b) }
        e.prepare()
        try e.start()
    }
    private func watchSilence() {
        watch?.invalidate()
        let t = Timer(timeInterval: 0.2, repeats: true) { _ in
            if Date().timeIntervalSince(self.last) > (self.any ? 1.8 : 8) { self.stop() }
        }
        watch = t
        RunLoop.main.add(t, forMode: .common)
    }
    private func shut() {
        watch?.invalidate(); watch = nil
        engine?.inputNode.removeTap(onBus: 0); engine?.stop(); engine = nil
    }
    /// 聞くのをやめて、最後の文字まで確定させる
    func stop() {
        guard state == .on, #available(macOS 26.0, *), let l = listener as? Listener else { if state == .preparing { cancel() }; return }
        shut()
        state = .finishing
        let mine = round
        Task { @MainActor in
            let s = await l.end()
            guard mine == self.round else { return }
            self.listener = nil; self.state = .off
            if s.isEmpty { self.send(.notice, "聞き取れませんでした") } else { self.send(.final, s) }
        }
    }
    /// 結果を捨ててやめる
    func cancel() {
        if state == .off { return }
        round += 1
        shut()
        if #available(macOS 26.0, *), let l = listener as? Listener { Task { _ = await l.end() } }
        listener = nil
        state = .off
    }
}

@_cdecl("EarSetup") public func earSetup(_ tell: @convention(c) (Int32, UnsafePointer<CChar>) -> Void) { Ear.shared.tell = tell }
@_cdecl("EarStart") public func earStart(_ file: UnsafePointer<CChar>?, _ names: UnsafePointer<CChar>) {
    Ear.shared.start(file: file.map { String(cString: $0) }, names: String(cString: names).split(separator: "\n").map(String.init))
}
@_cdecl("EarStop") public func earStop() { Ear.shared.stop() }
@_cdecl("EarCancel") public func earCancel() { Ear.shared.cancel() }
