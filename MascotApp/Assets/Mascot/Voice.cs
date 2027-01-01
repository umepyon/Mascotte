using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Mascot
{
    /// 声の作り方。TTS フォルダの JSON 1つが、声の仕組み1つ。AI と同じで、コマンドを書けるのは TTS フォルダだけ。
    /// kind が worker なら、コマンドを起動したままにして、標準入出力の JSON の行でやりとりする(irodori-cpu、speech.cpp)
    /// voicevox なら、VOICEVOX と同じ形で話せる所(VOICEVOX、AivisSpeech など)へ頼む。中身は Voicevox.cs
    public partial class Voice
    {
        public string name = "", kind = "worker", model = "";
        public string[] find = { }, args = { };
        public Dictionary<string, string> moods = new Dictionary<string, string>();
        /// 声のデータを、選んだときに取ってくる場所
        public Fetch get;
        [JsonIgnore] public string Key;
        string root, data, file; Process p; int no; readonly object gate = new object();

        /// 選べる声の仕組み。アプリと一緒に配るもの(worker)が先。(ファイル名、名前)
        public static List<(string key, string name)> List(string root)
        {
            var list = new List<(string, string, bool)>(); var d = Path.Combine(root, "TTS");
            if (Directory.Exists(d)) foreach (var f in Directory.GetFiles(d, "*.json").OrderBy(f => f))
                try { { var j = JObject.Parse(File.ReadAllText(f)); list.Insert((string)j["kind"] == "worker" ? list.Count(v => v.Item3) : list.Count, (Path.GetFileNameWithoutExtension(f), (string)j["name"], (string)j["kind"] == "worker")); } } catch (Exception e) { UnityEngine.Debug.LogWarning($"[mascot] 声の設定が読めない {f} {e.Message}"); }
            return list.Select(v => (v.Item1, v.Item2)).ToList();
        }
        /// このパソコンだけに足した声(voices フォルダの 名前.gguf)。配るものには入らない
        static string Owns(string data) => Path.Combine(data, "voices");
        public static List<string> OwnVoices(string data) => Directory.Exists(Owns(data)) ? Directory.GetFiles(Owns(data), "*.gguf").Select(f => Path.GetFileNameWithoutExtension(f).Normalize()).OrderBy(n => n).ToList() : new List<string>();
        public static string Missing(string root, string key)
        {
            try { return (string)JObject.Parse(File.ReadAllText(Path.Combine(root, "TTS", key + ".json")))["missing"] ?? "その声の部品が見つからないよ。"; } catch (Exception) { return "その声の設定が読めないよ。"; }
        }
        /// その声の仕組みの、取ってくるデータ。取るものがないか、部品そのものがなければ null
        public static Fetch Data(string root, string data, string key)
        {
            try
            {
                var v = JsonConvert.DeserializeObject<Voice>(File.ReadAllText(Path.Combine(root, "TTS", Path.GetFileName(key) + ".json"))); v.root = root; v.data = data; v.file = "";
                if (v.get == null || v.get.size <= 0 || v.get.sha256.Length != 64 || v.Exe == null) { if (v.kind == "worker") UnityEngine.Debug.Log($"[mascot] 声の部品がない {key} {string.Join(" ", v.find.Select(v.Fill))}"); return null; }
                v.get.To = v.Fill(v.model); return v.get;
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning($"[mascot] 声の設定が読めない {key} {e.GetBaseException()}"); return null; }
        }
        public static Voice Load(string root, string data, string key, string file, string speaker = null)
        {
            var f = Path.Combine(root, "TTS", Path.GetFileName(key) + ".json");
            if (string.IsNullOrEmpty(key) || !File.Exists(f)) return null;
            try
            {
                var v = JsonConvert.DeserializeObject<Voice>(File.ReadAllText(f)); v.Key = key; v.root = root; v.data = data; v.file = file;
                if (!string.IsNullOrEmpty(speaker)) v.speaker = speaker;
                if (v.kind == "voicevox") { if (v.Exe != null || v.Alive()) return v; UnityEngine.Debug.Log("[mascot] 声の部品がない " + key); return null; }
                // 自分だけの声を選んでいれば、その子の声の代わりに使う。ファイルがなくなっていたら、その子の声に戻る
                var own = Path.Combine(Owns(data), Path.GetFileName(v.speaker) + ".gguf"); if (v.speaker != "" && File.Exists(own)) v.file = own; else v.speaker = "";
                if (!File.Exists(v.file)) return null;
                // 声のデータがなければ、黙って大きなダウンロードを始めずに、声なしで話す
                if (v.kind != "worker" || v.Exe == null || !File.Exists(v.Fill(v.model))) { UnityEngine.Debug.Log("[mascot] 声の部品がない " + key); return null; }
                return v;
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning($"[mascot] 声の設定が読めない {key} {e.Message}"); return null; }
        }
        string Fill(string s) => s.Replace("{model}", model).Replace("{root}", root).Replace("{data}", data).Replace("{home}", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)).Replace("{voice}", file);
        string Exe => find.Select(Fill).FirstOrDefault(File.Exists);

        /// 先に起動しておく(話しかける入力欄が開いたとき)
        public void Warm() => Task.Run(() => { lock (gate) try { Open(); } catch (Exception e) { UnityEngine.Debug.LogWarning("[mascot] 声 " + e.Message + "\n" + e.GetType().Name + " " + e.StackTrace); } });
        void Open()
        {
            if (kind == "voicevox") { OpenVoicevox(); return; }
            if (p != null && !p.HasExited) return;
            Ready = false; var at = DateTime.UtcNow; var said = new Queue<string>();
            var info = new ProcessStartInfo(Exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Path.GetTempPath() };
            foreach (var a in args) info.ArgumentList.Add(Fill(a));
            var q = Process.Start(info); q.ErrorDataReceived += (_, e) => { if (string.IsNullOrWhiteSpace(e.Data)) return; lock (said) { said.Enqueue(e.Data); if (said.Count > 6) said.Dequeue(); } }; q.BeginErrorReadLine(); p = q;
            JObject r;
            // 部品が何も言わずに止まったら、部品の言い残しと、終わりの番号を記録に残す
            try { r = Read(q); } catch (IOException) { q.WaitForExit(2000); string last; lock (said) last = string.Join(" / ", said); throw new Exception($"起動の途中で止まった 0x{(q.HasExited ? q.ExitCode : 0):X} {last}"); }
            if ((string)r["type"] != "ready") { Kill(); throw new Exception("起動できない " + r["error"]?["message"]); }
            Ready = true; UnityEngine.Debug.Log($"[mascot] 声の準備 {(DateTime.UtcNow - at).TotalSeconds:0.0}秒");
        }
        static JObject Read(Process q) => JObject.Parse(q.StandardOutput.ReadLine() ?? throw new IOException("声の仕組みが止まった"));

        /// 文を声にする。got には、できた分の音(48kHz、モノラル)が、届くたびに渡る(別の流れから呼ばれる)。返すのは音の長さ
        public Task<int> Speak(string text, string mood, Action<float[]> got) => Task.Run(() =>
        {
            lock (gate)
            {
                if (kind == "voicevox") return AskVoicevox(text, mood, got);
                Open(); var q = p; var id = (++no).ToString();
                var ask = new JObject { ["type"] = "synthesize", ["id"] = id, ["text"] = text, ["voice"] = "me" };
                if (mood != null && moods.TryGetValue(mood, out var how)) ask["instructions"] = how;
                var b = new UTF8Encoding(false).GetBytes(ask.ToString(Formatting.None) + "\n"); q.StandardInput.BaseStream.Write(b, 0, b.Length); q.StandardInput.BaseStream.Flush();
                var all = 0;
                while (true)
                {
                    var r = Read(q); var type = (string)r["type"];
                    if ((string)r["id"] != id) { if (type == "error" || type == "fatal") throw new Exception((string)r["error"]?["message"]); continue; }
                    if (type == "chunk") { var c = Convert.FromBase64String((string)r["pcm"]); var s = new float[c.Length / 2]; for (var i = 0; i < s.Length; i++) s[i] = (short)(c[2 * i] | c[2 * i + 1] << 8) / 32768f; all += s.Length; got(s); }
                    else if (type == "end") return all;
                    else if (type == "error") throw new Exception((string)r["error"]?["message"]);
                }
            }
        });
        /// 止めて、メモリを返す
        public void Close() { if (p != null || Picks) Task.Run(() => { if (Picks) WaitUnused(); else Kill(); }); }
        public void Kill() { var q = p; p = null; if (!Picks) Ready = false; try { if (q != null && !q.HasExited) q.Kill(); } catch (Exception) { } }
    }
}
