// Irodoriの声: irodori-cpuで、文字を声にしたり、新しい声を作ったりする小さなアプリ。
import SwiftUI
import AppKit
import AVFoundation
import UniformTypeIdentifiers

struct KoeError: LocalizedError { let errorDescription: String?; init(_ s: String) { errorDescription = s } }

struct Voice: Identifiable, Hashable { let name: String; let url: URL; let mine: Bool; var id: String { url.path } }

/// irodori-cpuを呼ぶところ。
enum Engine {
    static let fm = FileManager.default
    static let home = fm.homeDirectoryForCurrentUser
    static let support = home.appendingPathComponent("Library/Application Support/nurubo")
    static let testDir = ProcessInfo.processInfo.environment["KOE_TEST"].map { URL(fileURLWithPath: $0) }
    /// 声のファイル(gguf)は、マスコッテが読む声のフォルダに置く。ここに入れた声は、マスコッテの「話す人」にそのまま出る。
    static let myVoices = testDir?.appendingPathComponent("voices") ?? support.appendingPathComponent("Mascotte/voices")
    /// 画面に出す場所の名前。マスコッテのフォルダに入り口(リンク)があれば、見つけやすいそちらを書く。
    static let voicePlace: String = {
        let link = Bundle.main.bundleURL.resolvingSymlinksInPath().deletingLastPathComponent().appendingPathComponent("声のファイル(gguf)")
        if link.resolvingSymlinksInPath().path == myVoices.resolvingSymlinksInPath().path {
            return link.path.replacingOccurrences(of: home.path + "/", with: "").split(separator: "/").joined(separator: " ▸ ")
        }
        return "ライブラリ ▸ Application Support ▸ nurubo ▸ Mascotte ▸ voices"
    }()
    /// 凛子、ネロ、アイリスの写しがなければ、アプリの中から置く。
    static func prepare() {
        try? fm.createDirectory(at: myVoices, withIntermediateDirectories: true)
        for d in [res.appendingPathComponent("Voices")] {
            for f in (try? fm.contentsOfDirectory(at: d, includingPropertiesForKeys: nil)) ?? [] where f.pathExtension == "gguf" {
                let to = myVoices.appendingPathComponent(f.lastPathComponent)
                if !fm.fileExists(atPath: to.path) { try? fm.copyItem(at: f, to: to) }
            }
        }
    }
    static let output = testDir?.appendingPathComponent("out") ?? home.appendingPathComponent("Music/Irodoriの声")
    static let res = Bundle.main.resourceURL!
    static let temp: URL = {
        let u = fm.temporaryDirectory.appendingPathComponent("irodori-koe-\(getpid())")
        try? fm.createDirectory(at: u, withIntermediateDirectories: true); return u
    }()
    static let order = ["アイリス", "凛子", "ネロ"]

    static func model() throws -> String {
        let f = "models/Irodori-TTS-1.3B-PDD-4step-v5-Q8_0.gguf"
        for d in ["Mascotte", "NuruboMascot"] {
            let u = support.appendingPathComponent(d).appendingPathComponent(f)
            if fm.fileExists(atPath: u.path) { return u.path }
        }
        throw KoeError("声のデータが見つかりません。マスコッテの設定の「声のつなぎ方」で、irodori-cpu のデータを取ってから、もう一度試してください。")
    }

    static func voices() -> [Voice] {
        ((try? fm.contentsOfDirectory(at: myVoices, includingPropertiesForKeys: nil)) ?? [])
            .filter { $0.pathExtension == "gguf" }
            .map { u in
                let n = u.deletingPathExtension().lastPathComponent.precomposedStringWithCanonicalMapping
                return Voice(name: n, url: u, mine: !order.contains(n))
            }
            .sorted { a, b in
                let x = order.firstIndex(of: a.name) ?? 99, y = order.firstIndex(of: b.name) ?? 99
                return x == y ? a.name < b.name : x < y
            }
    }

    @discardableResult
    static func run(_ tool: String, _ args: [String]) throws -> String {
        let p = Process(), pipe = Pipe()
        p.executableURL = URL(fileURLWithPath: tool); p.arguments = args
        p.standardOutput = pipe; p.standardError = pipe; p.standardInput = FileHandle.nullDevice
        try p.run()
        let s = String(decoding: pipe.fileHandleForReading.readDataToEndOfFile(), as: UTF8.self)
        p.waitUntilExit()
        if p.terminationStatus != 0 { throw KoeError("うまく作れませんでした。\n" + String(s.suffix(300))) }
        return s
    }
    /// 声の部品。ダウンロードしたアプリの中のものは「インターネットから来た」という印のために macOS に止められるので、
    /// 中身だけを自分の場所に書いて、そちらを動かす(マスコッテ本体と同じやり方)。
    static let cpu: String = {
        let from = res.appendingPathComponent("irodori-cpu")
        let dir = support.appendingPathComponent("Mascotte/irodori-koe"), to = dir.appendingPathComponent("irodori-cpu")
        guard let d = try? Data(contentsOf: from) else { return from.path }
        if (try? Data(contentsOf: to)) != d {
            try? fm.createDirectory(at: dir, withIntermediateDirectories: true)
            try? d.write(to: to, options: .atomic)
        }
        try? fm.setAttributes([.posixPermissions: 0o755], ofItemAtPath: to.path)
        return fm.isExecutableFile(atPath: to.path) ? to.path : from.path
    }()
    static func newFile(_ ext: String) -> URL { temp.appendingPathComponent(UUID().uuidString + "." + ext) }

    static func say(_ text: String, voice: URL?, caption: String = "", mood: String = "", speed: Double = 1, fine: Bool = false) throws -> URL {
        let out = newFile("wav")
        var a = ["say", try model(), "--text", text, "-o", out.path, "--seed", String(Int.random(in: 1...999_999))]
        if let voice { a += ["--voice", voice.path] } else { a += ["--voice", "none", "--voice-caption", caption] }
        if fine { a += ["--precision", "f32"] }   // 見本は、ていねいな計算で作る
        if !mood.isEmpty { a += ["--instructions", mood] }
        if speed != 1 { a += ["--speed", String(speed)] }
        try run(cpu, a); return out
    }

    static func cleanName(_ s: String) -> String {
        String(s.components(separatedBy: CharacterSet(charactersIn: "/:\\\n\r\t")).joined(separator: " ")
            .trimmingCharacters(in: CharacterSet(charactersIn: " .")).prefix(40))
    }

    /// 録音(1つ以上)から声を作って、名前をつけてしまう。
    static func makeVoice(from files: [URL], name raw: String) throws -> Voice {
        let name = cleanName(raw)
        if name.isEmpty { throw KoeError("声の名前を入れてください。") }
        if voices().contains(where: { $0.name == name.precomposedStringWithCanonicalMapping }) {
            throw KoeError("「\(name)」はもうあります。ちがう名前にしてください。")
        }
        var wavs: [String] = [], total = 0.0
        for f in files {
            let w = newFile("wav")
            do { try run("/usr/bin/afconvert", ["-f", "WAVE", "-d", "LEI16@48000", "-c", "1", f.path, w.path]) }
            catch { throw KoeError("「\(f.lastPathComponent)」は読めませんでした。別の録音で試してください。") }
            if let a = try? AVAudioFile(forReading: w) { total += Double(a.length) / a.fileFormat.sampleRate }
            wavs.append(w.path)
        }
        if total > 115 { throw KoeError("録音が長すぎます。合わせて2分より短くしてください(10秒から30秒くらいで十分です)。") }
        if total < 3 { throw KoeError("録音が短すぎます。10秒から30秒くらいの録音を選んでください。") }
        let tmp = newFile("voice.gguf")
        try run(cpu, ["voice", "--model", try model()] + wavs + [tmp.path])
        try fm.createDirectory(at: myVoices, withIntermediateDirectories: true)
        let dst = myVoices.appendingPathComponent(name + ".gguf")
        try fm.moveItem(at: tmp, to: dst)
        return Voice(name: name, url: dst, mine: true)
    }

    static func save(_ wav: URL, voice: String, text: String) throws -> URL {
        try fm.createDirectory(at: output, withIntermediateDirectories: true)
        let d = DateFormatter(); d.locale = Locale(identifier: "en_US_POSIX"); d.dateFormat = "yyyy-MM-dd_HHmmss"
        let base = "\(d.string(from: Date()))_\(voice)_\(cleanName(String(text.prefix(12))))"
        var dst = output.appendingPathComponent(base + ".wav"), n = 2
        while fm.fileExists(atPath: dst.path) { dst = output.appendingPathComponent("\(base)_\(n).wav"); n += 1 }
        try fm.copyItem(at: wav, to: dst); return dst
    }
}

let moods: [(String, String)] = [
    ("ふつう", ""), ("うれしい", "明るく、うれしそうに話す。"), ("やさしい", "落ち着いた、やさしくおっとりした話し方。"),
    ("かなしい", "少し沈んだ、さみしそうな声で話す。"), ("おこる", "怒って、強い口調で話す。"),
    ("おどろく", "驚いた声で話す。"), ("ひそひそ", "小さな声で、ささやくように話す。")]
let speeds: [(String, Double)] = [("ゆっくり", 0.85), ("ふつう", 1), ("はやい", 1.15)]
let captionSamples = ["中学生くらいの女の子。お嬢さまのような、上品でおっとりした、鈴のような声。", "十代後半の女の子。少し勝ち気で、はきはきした、張りのある声。",
                      "十代後半の男の子。低めで気だるげな、落ち着いた声。", "三十代くらいの男性。低くてあたたかみのある、やわらかい声。"]

/// 見本に話させるセリフ。お話の朗読だと抑揚のない声になり、それがそのまま声のファイルに残る。
/// そこで、アイリスのときと同じように、性格の出る会話と話し方の指示で作る。[ ] はIrodoriのタグ(英語で書く決まり)。
struct Chara { let name: String, style: String, text: String }
let charas = [
    Chara(name: "元気", style: "くだけた明るい話し方。よく笑って、人なつっこい。表情豊か。",
          text: "[cheerful, animated]あっ、やっと来てくれた！ずっと待ってたんだよ。[breathy giggle]ねえねえ、今日は何して遊ぶ？[pause][surprised, disappointed]えっ、もう帰っちゃうの？つまんないなあ。[pause][gentle, affectionate]……じゃあ、次に来たときは、たくさんお話ししてね。約束だよ！"),
    Chara(name: "おっとり", style: "落ち着いた、やさしくおっとりした話し方。ときどき、ふふっと笑う。",
          text: "[gentle, affectionate]ふふっ、来てくれたんだね。今夜は、月がとってもきれいだよ。[pause]いっしょに、お散歩しよう？[soft inhalation]となりにいると、なんだか落ち着くなあ。[pause][surprised, soft]あれ、もうこんな時間？[gentle, affectionate]もう少しだけ、ここにいてもいい？"),
    Chara(name: "クール", style: "短めでくだけた、少しぶっきらぼうな話し方。照れて強がる。",
          text: "[cool, nonchalant]なんだ、来たのか。べつに、待ってないけど。[pause]まあ、ひまだったから、ちょうどいいかな。[surprised, flustered]えっ、これ、くれるの？[pause][shy, soft]……ありがと。[cool, nonchalant]ほら、ぼーっとしてないで、行くよ。"),
    Chara(name: "いたずら", style: "いたずらっぽく、楽しそうにからかう話し方。表情豊か。",
          text: "[playful, teasing]ねえねえ、びっくりした？[breathy giggle]さっきから、ずっと後ろにいたんだよ。[pause]ふふん、ぜんぜん気がつかなかったでしょ。[surprised]えっ、怒った？[pause][gentle, affectionate]ごめんごめん。おわびに、とっておきの秘密を教えてあげる！"),
    Chara(name: "落ち着き", style: "落ち着いた、あたたかい話し方。親しい人に、ゆっくり語りかける。",
          text: "[warm, conversational]おかえり。今日も一日、おつかれさま。[pause]外は寒かったでしょう。あたたかいお茶を、いれておいたよ。[soft chuckle]そんなにあわてなくても、大丈夫。[pause]それで、今日はどんなことがあったの？ゆっくり、聞かせてほしいな。"),
]

@MainActor final class Model: NSObject, ObservableObject, AVAudioPlayerDelegate {
    @Published var tab = 0
    @Published var size = min(2, max(0, UserDefaults.standard.integer(forKey: "size"))) {
        willSet { scale = scales[newValue] }
        didSet { UserDefaults.standard.set(size, forKey: "size"); onSize?() }
    }
    var onSize: (() -> Void)?
    @Published var voices: [Voice] = { Engine.prepare(); return Engine.voices() }()
    @Published var voiceID = ""
    @Published var text = "こんにちは。今日はとてもいいお天気ですね。"
    @Published var mood = 0
    @Published var speed = 1
    @Published var made: URL?
    @Published var madeVoice = ""
    @Published var madeText = ""
    @Published var saved = false
    @Published var savedFile: URL?
    @Published var busy = ""
    @Published var note = ""
    @Published var error = ""
    @Published var playing: URL?
    @Published var way = 0
    @Published var caption = captionSamples[0]
    @Published var chara = 1
    @Published var candidates: [URL] = []
    @Published var pick = 0
    @Published var files: [URL] = []
    @Published var allowed = false
    @Published var newName = ""
    private var player: AVAudioPlayer?

    override init() { super.init(); scale = scales[size]; voiceID = voices.first?.id ?? "" }
    var voice: Voice? { voices.first { $0.id == voiceID } }

    func play(_ u: URL) {
        stop()
        do { player = try AVAudioPlayer(contentsOf: u); player?.delegate = self; player?.play(); playing = u }
        catch { self.error = "音を鳴らせませんでした。" }
    }
    func stop() { player?.stop(); player = nil; playing = nil }
    nonisolated func audioPlayerDidFinishPlaying(_ p: AVAudioPlayer, successfully: Bool) {
        Task { @MainActor in if self.player === p { self.playing = nil } }
    }

    private func work<T: Sendable>(_ label: String, _ job: @escaping @Sendable () throws -> T, done: @escaping @MainActor (T) -> Void) {
        guard busy.isEmpty else { return }
        stop(); busy = label; note = ""
        Task {
            do { let r = try await Task.detached(operation: job).value; busy = ""; done(r) }
            catch { busy = ""; self.error = error.localizedDescription }
        }
    }

    func speak() {
        let t = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard let v = voice, !t.isEmpty else { return }
        let m = moods[mood].1, s = speeds[speed].1
        work("声を作っています…", { try Engine.say(t, voice: v.url, mood: m, speed: s) }) {
            self.made = $0; self.madeVoice = v.name; self.madeText = t; self.saved = false; self.play($0)
        }
    }
    func save() {
        guard let m = made else { return }
        do { savedFile = try Engine.save(m, voice: madeVoice, text: madeText); saved = true; note = "音声を保存しました。すぐ上の「開いて見る」で見られます。" }
        catch { self.error = error.localizedDescription }
    }
    func openFolder() {
        try? FileManager.default.createDirectory(at: Engine.output, withIntermediateDirectories: true)
        if let f = savedFile, FileManager.default.fileExists(atPath: f.path) { NSWorkspace.shared.activateFileViewerSelecting([f]) }
        else { NSWorkspace.shared.open(Engine.output) }
    }
    func makeCandidates() {
        let c = caption.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !c.isEmpty else { return }
        candidates = []; pick = 0
        let k = charas[chara]
        work("6つの声を作っています…(20秒ほど)", { try (0..<6).map { _ in try Engine.say(k.text, voice: nil, caption: c, mood: k.style, fine: true) } }) { self.candidates = $0 }
    }
    func choose() {
        let p = NSOpenPanel(); p.allowsMultipleSelection = true; p.allowedContentTypes = [.audio]
        p.message = "1人だけが話している録音を選んでください(10秒から30秒くらい)"; p.prompt = "選ぶ"
        if p.runModal() == .OK { files = p.urls }
    }
    func register() {
        let src = way == 0 ? (candidates.indices.contains(pick) ? [candidates[pick]] : []) : files
        guard !src.isEmpty, way == 0 || allowed else { return }
        let n = newName
        work("声を登録しています…", { try Engine.makeVoice(from: src, name: n) }) { v in
            self.voices = Engine.voices()
            self.voiceID = self.voices.first { $0.name == v.name && $0.mine }?.id ?? self.voiceID
            self.newName = ""; self.candidates = []; self.files = []; self.allowed = false
            self.tab = 0; self.note = "「\(v.name)」ができました。マスコッテの「話す人」でも選べます。"
        }
    }
    func trash() {
        guard let v = voice, v.mine else { return }
        do { try FileManager.default.trashItem(at: v.url, resultingItemURL: nil)
            voices = Engine.voices(); voiceID = voices.first?.id ?? ""; note = "「\(v.name)」をゴミ箱に入れました。"
        } catch { self.error = error.localizedDescription }
    }
}

/// 字の大きさ(小・中・大)。余白もいっしょに変わる。
let scales: [CGFloat] = [0.62, 0.78, 1]
nonisolated(unsafe) var scale: CGFloat = scales[0]
func z(_ n: CGFloat) -> CGFloat { (n * scale).rounded() }

struct Big: ButtonStyle {
    var color: Color = .accentColor; var filled = true
    @Environment(\.isEnabled) var on
    func makeBody(configuration c: Configuration) -> some View {
        c.label.font(.system(size: z(24), weight: .bold)).padding(.horizontal, z(24)).padding(.vertical, z(12))
            .foregroundStyle(filled ? Color.white : Color.primary)
            .background(RoundedRectangle(cornerRadius: 12).fill(filled ? color : Color.gray.opacity(0.22)))
            .opacity(on ? (c.isPressed ? 0.7 : 1) : 0.35)
    }
}
struct Small: ButtonStyle {
    func makeBody(configuration c: Configuration) -> some View {
        c.label.font(.system(size: z(20))).fixedSize().padding(.horizontal, z(14)).padding(.vertical, z(8))
            .background(RoundedRectangle(cornerRadius: 9).fill(Color.gray.opacity(c.isPressed ? 0.4 : 0.2)))
    }
}
struct Chips: View {
    let items: [String]; @Binding var sel: Int
    var body: some View {
        HStack(spacing: z(8)) {
            ForEach(items.indices, id: \.self) { i in
                Button { sel = i } label: {
                    Text(items[i]).font(.system(size: z(21), weight: sel == i ? .bold : .regular)).fixedSize()
                        .padding(.horizontal, z(14)).padding(.vertical, z(9))
                        .foregroundStyle(sel == i ? Color.white : Color.primary)
                        .background(RoundedRectangle(cornerRadius: 10).fill(sel == i ? Color.accentColor : Color.gray.opacity(0.18)))
                }.buttonStyle(.plain)
            }
        }
    }
}
struct Head: View { let t: String; init(_ t: String) { self.t = t }
    var body: some View { Text(t).font(.system(size: z(23), weight: .bold)) } }

struct ContentView: View {
    @ObservedObject var m: Model
    @State private var askTrash = false
    var body: some View {
        VStack(alignment: .leading, spacing: z(16)) {
            HStack(spacing: z(8)) {
                Chips(items: ["文字を読ませる", "新しい声を作る"], sel: $m.tab)
                Spacer()
                Text("字の大きさ").font(.system(size: z(18))).foregroundStyle(.secondary)
                Chips(items: ["小", "中", "大"], sel: $m.size)
            }
            Divider()
            ScrollView { VStack(alignment: .leading, spacing: z(16)) { if m.tab == 0 { read } else { create } }
                .frame(maxWidth: .infinity, alignment: .leading).padding(.trailing, z(6)) }
            HStack(spacing: z(12)) {
                if !m.busy.isEmpty { ProgressView(); Text(m.busy) } else { Text(m.note) }
            }.font(.system(size: z(21))).frame(minHeight: z(34))
        }
        .padding(z(24)).frame(minWidth: z(860), minHeight: z(640)).background(Color(nsColor: .windowBackgroundColor)).id(m.size)
        .disabled(!m.busy.isEmpty)
        .alert("お知らせ", isPresented: Binding(get: { !m.error.isEmpty }, set: { if !$0 { m.error = "" } })) { Button("はい") {} } message: { Text(m.error) }
        .confirmationDialog("「\(m.voice?.name ?? "")」をゴミ箱に入れますか？マスコッテでこの声を使っている子は、この声で話さなくなります。", isPresented: $askTrash) {
            Button("ゴミ箱に入れる", role: .destructive) { m.trash() }; Button("やめる", role: .cancel) {} }
    }

    @ViewBuilder var read: some View {
        Head("1. だれの声？")
        HStack(spacing: z(14)) {
            Picker("", selection: $m.voiceID) { ForEach(m.voices) { Text($0.name).font(.system(size: z(22))).tag($0.id) } }
                .labelsHidden().controlSize(m.size == 0 ? .regular : m.size == 1 ? .large : .extraLarge).font(.system(size: z(22))).fixedSize()
            if m.voice?.mine == true {
                Button("この声を消す") { askTrash = true }.buttonStyle(Small())
            }
        }
        if let v = m.voice {
            place("声のファイル", "\(Engine.voicePlace) ▸ \(v.name).gguf") {
                NSWorkspace.shared.activateFileViewerSelecting([v.url]) }
        }
        Head("2. 読ませる文字")
        TextEditor(text: $m.text).font(.system(size: z(24))).frame(height: z(170)).padding(z(8))
            .overlay(RoundedRectangle(cornerRadius: 10).stroke(Color.gray.opacity(0.5)))
        Head("3. 話し方と速さ")
        Chips(items: moods.map(\.0), sel: $m.mood)
        Chips(items: speeds.map(\.0), sel: $m.speed)
        HStack(spacing: z(14)) {
            Button("▶ 声にする") { m.speak() }.buttonStyle(Big())
                .disabled(m.text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty || m.voice == nil)
            if let u = m.made {
                Button(m.playing == u ? "■ 止める" : "もう一度聞く") { m.playing == u ? m.stop() : m.play(u) }.buttonStyle(Big(filled: false))
                Button(m.saved ? "保存ずみ" : "保存する") { m.save() }.buttonStyle(Big(color: .green)).disabled(m.saved)
            }
        }.padding(.top, z(6))
        place("保存した音声", "ミュージック ▸ Irodoriの声" + (m.savedFile.map { " ▸ " + $0.lastPathComponent } ?? "")) { m.openFolder() }
    }

    /// 「何が、どこにあるか」と、そこを開くボタン。
    func place(_ what: String, _ path: String, open: @escaping () -> Void) -> some View {
        HStack(spacing: z(12)) {
            VStack(alignment: .leading, spacing: z(3)) {
                Text(what + "の場所").font(.system(size: z(19), weight: .bold))
                Text(path).font(.system(size: z(19))).lineLimit(2).truncationMode(.middle)
            }
            Spacer(minLength: 0)
            Button("開いて見る", action: open).buttonStyle(Small())
        }
        .padding(z(12)).background(RoundedRectangle(cornerRadius: z(10)).fill(Color.gray.opacity(0.12)))
    }

    @ViewBuilder var create: some View {
        Chips(items: ["言葉で作る", "録音から作る"], sel: $m.way)
        if m.way == 0 {
            Head("1. どんな声がいい？")
            TextField("年ごろ、性別、声の高さ、ひびき", text: $m.caption, axis: .vertical).lineLimit(1...3).textFieldStyle(.roundedBorder).font(.system(size: z(24)))
            HStack(spacing: z(8)) {
                Text("例").font(.system(size: z(20)))
                ForEach(captionSamples.indices, id: \.self) { i in
                    Button(["上品な女の子", "勝ち気な女の子", "気だるい男の子", "あたたかい男性"][i]) { m.caption = captionSamples[i]; m.chara = [1, 0, 2, 4][i] }.buttonStyle(Small()) }
            }
            Head("2. どんな性格？")
            Chips(items: charas.map(\.name), sel: $m.chara)
            Button("6つ作ってみる") { m.makeCandidates() }.buttonStyle(Big())
            if !m.candidates.isEmpty {
                Head("3. 聞いて、1つ選ぶ(いまは \(m.pick + 1)番)")
                Grid(alignment: .leading, horizontalSpacing: z(12), verticalSpacing: z(10)) {
                    ForEach(0..<2, id: \.self) { row in GridRow { ForEach(0..<3, id: \.self) { col in
                        let i = row * 3 + col
                        if m.candidates.indices.contains(i) {
                            let u = m.candidates[i]
                            Button(m.playing == u ? "■ 止める" : "▶ \(i + 1)番") { m.pick = i; m.playing == u ? m.stop() : m.play(u) }
                                .buttonStyle(Big(filled: m.pick == i))
                        }
                    } } }
                }
                Text("どれもちがうときは、もう一度「6つ作ってみる」を押してください。").font(.system(size: z(20)))
                nameRow("4. 名前をつける", ok: true)
            }
        } else {
            Head("1. 録音を選ぶ")
            Text("1人だけが話している、雑音や音楽のない録音。10秒から30秒くらい。").font(.system(size: z(20)))
            Button("録音を選ぶ…") { m.choose() }.buttonStyle(Big())
            ForEach(m.files, id: \.self) { Text("・" + $0.lastPathComponent).font(.system(size: z(20))) }
            Head("2. 約束")
            Toggle(isOn: $m.allowed) {
                Text("自分の声か、本人の許可がある声です。\nイレブンラボで作った声は使っていません。").font(.system(size: z(21))) }
                .toggleStyle(.checkbox).controlSize(m.size == 2 ? .large : .regular)
            nameRow("3. 名前をつける", ok: m.allowed && !m.files.isEmpty)
        }
        let n = Engine.cleanName(m.newName)
        place("作った声のファイル", "\(Engine.voicePlace) ▸ \(n.isEmpty ? "つけた名前" : n).gguf") {
            NSWorkspace.shared.open(Engine.myVoices) }
    }
    @ViewBuilder func nameRow(_ title: String, ok: Bool) -> some View {
        Head(title)
        HStack(spacing: z(14)) {
            TextField("例:さくら", text: $m.newName).textFieldStyle(.roundedBorder).font(.system(size: z(24))).frame(width: z(320))
            Button("この声を登録する") { m.register() }.buttonStyle(Big(color: .green))
                .disabled(!ok || Engine.cleanName(m.newName).isEmpty)
        }
    }
}

@MainActor final class Delegate: NSObject, NSApplicationDelegate {
    var window: NSWindow!; let m = Model()
    func applicationDidFinishLaunching(_ n: Notification) {
        let bar = NSMenu()
        func menu(_ title: String, _ items: [(String, Selector, String)]) {
            let i = NSMenuItem(), s = NSMenu(title: title)
            for (t, a, k) in items { s.addItem(withTitle: t, action: a, keyEquivalent: k) }
            i.submenu = s; bar.addItem(i)
        }
        menu("Irodoriの声", [("Irodoriの声を終わる", #selector(NSApplication.terminate(_:)), "q")])
        menu("編集", [("取り消す", Selector(("undo:")), "z"), ("切り取り", #selector(NSText.cut(_:)), "x"), ("コピー", #selector(NSText.copy(_:)), "c"),
                     ("貼り付け", #selector(NSText.paste(_:)), "v"), ("全部選ぶ", #selector(NSText.selectAll(_:)), "a")])
        NSApp.mainMenu = bar
        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 920, height: 860), styleMask: [.titled, .closable, .miniaturizable, .resizable], backing: .buffered, defer: false)
        window.title = "Irodoriの声"; window.isReleasedWhenClosed = false
        window.contentView = NSHostingView(rootView: ContentView(m: m)); fit(); window.center(); m.onSize = { [weak self] in self?.fit() }; window.makeKeyAndOrderFront(nil)
        NSApp.activate()
        if let d = ProcessInfo.processInfo.environment["KOE_TEST"] { Task { await test(URL(fileURLWithPath: d)) } }
    }
    /// 窓を字の大きさに合わせる。左上の位置は動かさない。
    func fit() {
        let top = window.frame.maxY
        window.setContentSize(NSSize(width: z(920), height: z(1000)))
        window.setFrameTopLeftPoint(NSPoint(x: window.frame.minX, y: top))
    }
    func applicationShouldTerminateAfterLastWindowClosed(_ s: NSApplication) -> Bool { true }
    func applicationWillTerminate(_ n: Notification) { m.stop(); try? FileManager.default.removeItem(at: Engine.temp) }

    /// 確かめ用。ボタンと同じ処理を順に動かし、画面を絵に残す。
    func test(_ dir: URL) async {
        func shot(_ n: String) async {
            try? await Task.sleep(for: .milliseconds(700))
            let v = window.contentView!, r = v.bitmapImageRepForCachingDisplay(in: v.bounds)!
            v.cacheDisplay(in: v.bounds, to: r)
            try? r.representation(using: .png, properties: [:])!.write(to: dir.appendingPathComponent(n + ".png"))
        }
        func wait() async { while !m.busy.isEmpty { try? await Task.sleep(for: .milliseconds(50)) }; m.stop() }
        func log(_ s: String) { print(s); fflush(stdout) }
        let keep = m.size
        for i in 0..<3 { m.size = i; await shot("size\(i)"); log("size\(i) \(window.frame.size)") }
        m.size = 0
        log("voices \(m.voices.map(\.name))")
        for v in m.voices { m.voiceID = v.id; let t = Date(); m.speak(); await wait(); log("\(v.name) \(m.made != nil) \(Date().timeIntervalSince(t)) err=\(m.error)"); m.made = nil }
        m.voiceID = m.voices[0].id; m.text = "- これは試しです。\n二行目の、\"かぎ\"つきの文です。"; m.mood = 1; m.speed = 0
        m.speak(); await wait(); m.save(); await shot("1"); log("save \(m.saved) err=\(m.error)")
        m.tab = 1; m.makeCandidates(); await wait(); await shot("2"); log("cand \(m.candidates.count) err=\(m.error)")
        m.newName = "試しの声"; m.pick = 1; let c = m.candidates; m.register(); await wait(); await shot("3"); log("reg \(m.voice?.name ?? "") err=\(m.error)")
        m.speak(); await wait(); log("speak new \(m.made != nil) \(m.madeVoice) err=\(m.error)")
        m.tab = 1; m.way = 1; m.files = Array(c.prefix(2)); m.allowed = true; m.newName = "試しの声"; await shot("4")
        m.register(); await wait(); log("dup -> \(m.error)"); m.error = ""
        m.newName = "試しの録音"; m.register(); await wait(); log("reg2 \(m.voice?.name ?? "") err=\(m.error)")
        m.size = keep
        try? FileManager.default.removeItem(at: Engine.temp)
        exit(0)   // お知らせの窓が残っていると terminate は止められるため
    }
}
// 確かめ用。画面に出る場所の名前だけを書いて終わる。
if ProcessInfo.processInfo.environment["KOE_PLACE"] != nil { print(Engine.voicePlace, Engine.voices().map(\.name)); exit(0) }
let app = NSApplication.shared
let delegate = MainActor.assumeIsolated { Delegate() }
app.delegate = delegate
app.setActivationPolicy(.regular)
app.run()
