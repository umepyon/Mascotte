using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Mascot
{
    /// 一緒に出る子たち。Characters フォルダにいる子はみんな呼べる。1人ずつ別のプロセスで動かす。
    /// settings.json の start に並べた子だけが、アプリを開いたときに出る。characters は並び順
    public static class Crew
    {
        /// この子のフォルダ名。起動のときの -character で決まる。なければ、並びの最初の子
        public static string Me { get; private set; }
        static string root; static string[] all = { };
        static bool chosen;

        /// 子の一覧を読み直す
        public static void Look(string home)
        {
            root = home;
            var j = JObject.Parse(File.ReadAllText(Path.Combine(root, "settings.json")));
            var order = j["characters"] is JArray a ? a.Select(v => (string)v).ToList() : new List<string>();
            all = order.Concat(Directory.GetDirectories(Path.Combine(root, "Characters")).Select(Path.GetFileName).OrderBy(w => w, StringComparer.Ordinal)).Distinct().Where(w => File.Exists(Path.Combine(root, "Characters", w, "character.json"))).ToArray();
            if (all.Length == 0) throw new FileNotFoundException("Characters フォルダに、出せる子がいません");
            Others = all.Where(w => w != Me).ToList();
        }
        public static string Choose(string home)
        {
            Look(home); if (Me != null) return Me;
            var args = Environment.GetCommandLineArgs(); var i = Array.IndexOf(args, "-character");
            chosen = i > 0 && i + 1 < args.Length;
            Me = chosen ? args[i + 1] : Starts()[0];
            Others = all.Where(w => w != Me).ToList();
            return Me;
        }
#if UNITY_STANDALONE_OSX
        [System.Runtime.InteropServices.DllImport("libc")] static extern int kill(int pid, int signal);
#endif
        static string Note(string who) => Path.Combine(Path.GetTempPath(), "mascotte_crew_" + who);
        /// 「呼んだ」の印。出てくるまでの間に、もう一度呼ばないようにする。90秒たっても来なければ、また呼べる
        static string Called(string who) => Note(who) + ".call";
        public static bool Coming(string who) { try { return File.Exists(Called(who)) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(Called(who))).TotalSeconds < 90 && !Here(who); } catch (IOException) { return false; } }
        /// 同じ子が、もう出ているか(自分は数えない)
        public static bool Twin() { try { return File.Exists(Note(Me)) && File.ReadAllText(Note(Me)) != Process.GetCurrentProcess().Id.ToString() && Here(Me); } catch (IOException) { return false; } }
        public static void Arrive() { File.Delete(Called(Me)); File.Delete(Bye(Me)); File.WriteAllText(Note(Me), Process.GetCurrentProcess().Id.ToString()); }
        /// 「帰ってもらう」の合図。相手が自分で気づいて終わる
        static string Bye(string who) => Note(who) + ".bye";
        public static void SendHome(string who) { if (Here(who)) File.WriteAllText(Bye(who), ""); }
        public static bool ToldToGo() { if (!File.Exists(Bye(Me))) return false; File.Delete(Bye(Me)); return true; }
        /// 出直すときは、もう次の自分が来ているかもしれないので、自分の番号のときだけ消す
        public static void Leave() { try { if (File.Exists(Note(Me)) && File.ReadAllText(Note(Me)) == Process.GetCurrentProcess().Id.ToString()) File.Delete(Note(Me)); } catch (IOException) { } }
        /// 出直すときに、いまの場所を書いておく。2分以内に出てきた次の自分が読んで、消す
        static string Spot(string who) => Note(who) + ".at";
        public static void LeaveSpot(Vector2 p) { try { File.WriteAllText(Spot(Me), FormattableString.Invariant($"{p.x} {p.y}")); } catch (IOException) { } }
        public static Vector2? TakeSpot()
        {
            try
            {
                if (!File.Exists(Spot(Me))) return null;
                var fresh = (DateTime.UtcNow - File.GetLastWriteTimeUtc(Spot(Me))).TotalSeconds < 120; var v = File.ReadAllText(Spot(Me)).Split(' '); File.Delete(Spot(Me)); if (!fresh) return null;
                var c = System.Globalization.CultureInfo.InvariantCulture; return new Vector2(float.Parse(v[0], c), float.Parse(v[1], c));
            }
            catch (Exception) { return null; }
        }
        /// 絵を出す係が止まっていると、ふつうの終わり方では終わりきれずに残る。少し待って、まだいたら自分を止める
        public static void EndSoon() => new System.Threading.Thread(() =>
        {
            System.Threading.Thread.Sleep(2500);
#if UNITY_STANDALONE_OSX
            kill(System.Diagnostics.Process.GetCurrentProcess().Id, 9);
#endif
        }) { IsBackground = true }.Start();
        static bool Here(string who)
        {
#if UNITY_STANDALONE_OSX
            // 0 は、止めずに、いるかどうかだけを聞く合図
            try { return File.Exists(Note(who)) && kill(int.Parse(File.ReadAllText(Note(who))), 0) == 0; }
            catch (Exception) { return false; }
#else
            // 番号は使い回されることがあるので、名前も同じかを見る
            try { if (!File.Exists(Note(who))) return false; using var p = Process.GetProcessById(int.Parse(File.ReadAllText(Note(who)))); using var me = Process.GetCurrentProcess(); return !p.HasExited && p.ProcessName == me.ProcessName; }
            catch (Exception) { return false; }
#endif
        }
        public static IReadOnlyList<string> All => all;
        /// アプリを開いたときに出る子。書いていなければ、並びの最初の子だけ
        public static List<string> Starts()
        {
            List<string> s = null;
            try { s = (JObject.Parse(File.ReadAllText(Path.Combine(root, "settings.json")))["start"] as JArray)?.Select(v => (string)v).Where(all.Contains).Distinct().ToList(); } catch (Exception) { }
            return s == null || s.Count == 0 ? all.Take(1).ToList() : s;
        }
        /// 最初から出すか、出さないかを切り替える。1人もいなくなるときは変えずに false
        public static bool FlipStart(string who)
        {
            var s = Starts(); if (!s.Remove(who)) s.Add(who); if (s.Count == 0) return false;
            var p = Path.Combine(root, "settings.json");
            CharacterSettings.Edit(p, o => o["start"] = new JArray(all.Where(s.Contains))); return true;
        }
        /// 自分のほかの子(出ていない子も)
        public static List<string> Others { get; private set; } = new List<string>();
        /// いま出ている、自分のほかの子
        public static List<string> Present() => Others.Where(Here).ToList();
        /// まだ出ていない子。呼んだばかりで、いま向かっている子は入れない
        public static List<string> Missing() => all.Where(w => w != Me && !Here(w) && !Coming(w)).ToList();
        public static string NameOf(string who)
        {
            try { return (string)JObject.Parse(File.ReadAllText(Path.Combine(root, "Characters", who, "character.json")))["name"] ?? who; }
            catch (Exception) { return who; }
        }
        /// 声で呼ばれるときの言い方。character.json の callNames
        public static IEnumerable<string> CallNames(string who)
        {
            try { return JObject.Parse(File.ReadAllText(Path.Combine(root, "Characters", who, "character.json")))["callNames"]?.Select(n => (string)n).ToArray() ?? new string[0]; }
            catch (Exception) { return new string[0]; }
        }
        /// 最初の子が起動したときだけ、最初から出す子も呼ぶ
        public static void CallAtStart() { if (!chosen) foreach (var w in Missing().Where(Starts().Contains)) Call(w); }
        public static void Call(string who) { if (Coming(who)) return; try { File.WriteAllText(Called(who), ""); } catch (IOException) { } Open(who + ".log", "-g", "-character", who); }
        /// 設定の画面を、その子のページで開く
        public static void OpenSettings(string page = null) => Open("settings.log", null, "-settings", page ?? Me);
#if UNITY_STANDALONE_OSX
        static ProcessStartInfo again;
        /// 出直すための用意。本体が固まってからでは調べられないことがあるので、先に作っておく
        public static void Ready() => again = Command(Me + ".log", "-g", "-character", Me);
        /// 本体が固まって動けないとき、見張りの方から次の自分を呼んで、自分を止める
        public static void Rescue(Vector2 at) { LeaveSpot(at); try { File.WriteAllText(Called(Me), ""); } catch (IOException) { } if (again != null) { Process.Start(again)?.WaitForExit(5000); kill(Process.GetCurrentProcess().Id, 9); } }
        static ProcessStartInfo Command(string logName, string quiet, params string[] more)
        {
            var app = Directory.GetParent(Application.dataPath).FullName;
            var log = Path.Combine(Path.GetDirectoryName(Application.consoleLogPath), logName);
            var p = new ProcessStartInfo("/usr/bin/open") { UseShellExecute = false };
            var list = new List<string> { "-n" }; if (quiet != null) list.Add(quiet);
            // 試しているときは、同じ試し用の置き場所を使わせる
            if (Environment.GetEnvironmentVariable("MASCOT_HOME") != null) foreach (var k in new[] { "MASCOT_HOME", "NAKAMA_DIR", "TMPDIR", "MASCOT_KEYCHAIN", "MASCOT_DEBUG" }) if (Environment.GetEnvironmentVariable(k) is string v) { list.Add("--env"); list.Add(k + "=" + v); }
            list.Add(app); list.Add("--args"); list.AddRange(more); list.Add("-logFile"); list.Add(log);
            foreach (var a in list) p.ArgumentList.Add(a);
            return p;
        }
#endif
        static void Open(string logName, string quiet, params string[] more)
        {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            Process.Start(Command(logName, quiet, more));
            UnityEngine.Debug.Log("[mascot] 呼んだ " + string.Join(" ", more.Take(2)));
#elif UNITY_STANDALONE_WIN && !UNITY_EDITOR
            // 試し用の置き場所(環境変数)は、そのまま引き継がれる
            using var self = Process.GetCurrentProcess();
            var p = new ProcessStartInfo(self.MainModule.FileName) { UseShellExecute = false };
            foreach (var a in more.Concat(new[] { "-logFile", Path.Combine(Path.GetDirectoryName(Application.consoleLogPath), logName) })) p.ArgumentList.Add(a);
            Process.Start(p)?.Dispose();
            UnityEngine.Debug.Log("[mascot] 呼んだ " + string.Join(" ", more.Take(2)));
#endif
        }
    }
}
