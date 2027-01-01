using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Mascot
{
    /// VOICEVOX に声を頼む。もう動いていればそれを使い、動いていなければ裏で起動する。
    /// 出ている子みんなで1つを使う。止めるのは、マスコットが起動したものだけ(VOICEVOXのアプリが動かしているものは止めない)
    public partial class Voice
    {
        public string url = "", speaker = "";
        /// 気持ちごとに使うスタイルの名前。その人が持っている、最初のものを使う
        public Dictionary<string, string[]> styles = new Dictionary<string, string[]>();
        public class Person { public string name; public List<(string name, int id)> styles = new List<(string, int)>(); }
        /// 話せる人たち。まだ聞いていなければ null
        [JsonIgnore] public List<Person> People { get; private set; }
        /// 起動を待つ秒数。AivisSpeech は、初めてのときに自分で声のデータ(約900MB)を取ってくるので、長くする
        public float startSeconds = 80;
        /// 準備ができていて、すぐ頼めるか
        [JsonIgnore] public bool Ready { get; private set; }
        [JsonIgnore] public bool Picks => kind == "voicevox";
        /// 使っている人の表示。VOICEVOX は、使うときに名前を出す決まりがある
        [JsonIgnore] public string Credit => name + "：" + speaker.Split('/')[0];
        static readonly HttpClient web = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        /// マスコットが起動したもののプロセス番号。起動した子がいなくなっても、ほかの子が止められるように残す
        string Started => Path.Combine(Path.GetTempPath(), "madomate_" + Key + "_engine");
        string Used => Path.Combine(Path.GetTempPath(), "madomate_" + Key + "_used");
        void Touch() { try { File.WriteAllText(Used, ""); } catch (IOException) { } }

        /// 入口が開いているか。Windowsでは、だれもいない入口は断られるまでに2秒ほどかかるので、先にこれだけで見分ける
        bool Listening()
        {
            try { var u = new Uri(url); using var c = new System.Net.Sockets.TcpClient(); var t = c.ConnectAsync(u.Host, u.Port); return t.Wait(500) && c.Connected; }
            catch (Exception) { return false; }
        }
        /// 途中でやめた頼みのつながりが残っていると、次の頼みが「disposed」で失敗することがある。そのときだけ、もう一度頼む
        static T Again<T>(Func<T> ask) { for (var i = 0; ; i++) try { return ask(); } catch (Exception e) when (i < 2 && e.GetBaseException() is ObjectDisposedException) { Thread.Sleep(200); } }
        bool Alive()
        {
            if (!Listening()) return false;
            try { using (var c = new CancellationTokenSource(1500)) using (var r = web.GetAsync(url + "/version", c.Token).GetAwaiter().GetResult()) return r.IsSuccessStatusCode; }
            catch (Exception) { return false; }
        }
        /// マスコットが起動したものが、まだ動いているか
        bool Starting()
        {
            try { using (var q = Process.GetProcessById(int.Parse(File.ReadAllText(Started)))) 
                // 起動した直後は、名前がまだ変わっていないことがある
                return !q.HasExited && (q.ProcessName == "run" || (DateTime.UtcNow - File.GetLastWriteTimeUtc(Started)).TotalSeconds < 10); }
            catch (Exception) { return false; }
        }
        /// 起動する。みんなが同時に来ても1つだけになるように、鍵のファイルを作れた子だけが起動する
        void Launch()
        {
            var key = Started + ".lock";
            while (true)
            {
                try { using (new FileStream(key, FileMode.CreateNew)) { } break; }
                catch (IOException)
                {
                    if (File.Exists(key) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(key)).TotalSeconds > 10) File.Delete(key);
                    Thread.Sleep(100);
                }
            }
            try
            {
                if (Starting()) return;
                var info = new ProcessStartInfo(Exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetTempPath() };
                foreach (var a in args) info.ArgumentList.Add(Fill(a));
                var q = Process.Start(info); q.OutputDataReceived += (_, __) => { }; q.ErrorDataReceived += (_, __) => { }; q.BeginOutputReadLine(); q.BeginErrorReadLine(); p = q;
                File.WriteAllText(Started, q.Id.ToString());
            }
            finally { File.Delete(key); }
        }
        void OpenVoicevox()
        {
            if (!Alive())
            {
                Ready = false; Touch();
                if (Exe == null) throw new Exception(name + "が動いていない");
                Launch(); var seen = DateTime.UtcNow;
                for (var end = seen.AddSeconds(startSeconds); !Alive(); Thread.Sleep(300))
                {
                    // 起動の途中で休ませないように、使っている印を付け続ける
                    Touch(); if (Starting()) seen = DateTime.UtcNow;
                    if (DateTime.UtcNow > end || DateTime.UtcNow > seen.AddSeconds(5)) { Kill(); throw new Exception(name + "が起動しない"); }
                }
            }
            People ??= JArray.Parse(Again(() => web.GetStringAsync(url + "/speakers").GetAwaiter().GetResult())).Select(s => new Person
            {
                name = (string)s["name"],
                // 歌うためのものは除く(話すものは talk か streaming_talk)
                styles = s["styles"].Where(t => ((string)t["type"] ?? "talk").EndsWith("talk")).Select(t => ((string)t["name"], (int)t["id"])).ToList(),
            }).Where(s => s.styles.Count > 0).ToList();
            if (People.All(s => s.name != speaker.Split('/')[0])) speaker = People[0].name;
            if (Ready) return;
            // 最初の一言で待たせないように、声を先に読み込ませる
            Post("/initialize_speaker?skip_reinit=true&speaker=" + Style(null), "").Dispose();
            Ready = true;
        }
        /// speaker は「名前」か「名前/スタイル」。その名前の人がいなければ、最初の人
        int Style(string mood)
        {
            var want = speaker.Split('/'); var who = People.FirstOrDefault(s => s.name == want[0]) ?? People[0];
            if (mood != null && styles.TryGetValue(mood, out var names)) foreach (var n in names) foreach (var s in who.styles) if (s.name == n) return s.id;
            foreach (var s in who.styles) if (want.Length > 1 && s.name == want[1]) return s.id;
            return who.styles[0].id;
        }
        HttpResponseMessage Post(string path, string body)
        {
            var r = Again(() => web.PostAsync(url + path, new StringContent(body, Encoding.UTF8, "application/json")).GetAwaiter().GetResult());
            if (r.IsSuccessStatusCode) return r;
            var why = r.Content.ReadAsStringAsync().GetAwaiter().GetResult(); r.Dispose();
            throw new Exception($"{name} {(int)r.StatusCode} {why.Substring(0, Math.Min(200, why.Length))}");
        }
        int AskVoicevox(string text, string mood, Action<float[]> got)
        {
            Touch(); OpenVoicevox();
            var id = Style(mood); JObject q;
            using (var r = Post($"/audio_query?speaker={id}&text={Uri.EscapeDataString(text)}", "")) q = JObject.Parse(r.Content.ReadAsStringAsync().GetAwaiter().GetResult());
            q["outputSamplingRate"] = 48000; q["outputStereo"] = false;
            byte[] b; using (var r = Post("/synthesis?speaker=" + id, q.ToString(Formatting.None))) b = r.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
            Touch();
            // WAVの、音の入っている所を探す
            for (var i = 12; i + 8 <= b.Length;)
            {
                var size = BitConverter.ToInt32(b, i + 4);
                if (Encoding.ASCII.GetString(b, i, 4) != "data") { i += 8 + size + (size & 1); continue; }
                var s = new float[Math.Min(size, b.Length - i - 8) / 2];
                for (var k = 0; k < s.Length; k++) s[k] = BitConverter.ToInt16(b, i + 8 + 2 * k) / 32768f;
                got(s); return s.Length;
            }
            throw new Exception(name + "の音が読めない");
        }
        /// だれも3分使わなければ止める。ほかの子が使っている間は待つ
        public static float RestSeconds = 180;
        bool waiting;
        void WaitUnused()
        {
            if (waiting) return;
            waiting = true;
            try
            {
                while (File.Exists(Started))
                {
                    if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(Used)).TotalSeconds < RestSeconds - 5) { Thread.Sleep(3000); continue; }
                    var pid = int.Parse(File.ReadAllText(Started)); File.Delete(Started); Ready = false; p = null;
                    try { using (var q = Process.GetProcessById(pid)) if (q.ProcessName == "run") q.Kill(); } catch (ArgumentException) { }
                    UnityEngine.Debug.Log("[mascot] " + name + "を止めた");
                }
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[mascot] 声 " + e.Message); }
            finally { waiting = false; }
        }
    }
}
