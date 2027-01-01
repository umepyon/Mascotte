using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Mascot
{
    /// うまくいかなかったわけを、そのままふきだしに出せる言葉で持つ
    public class BrainException : Exception { public BrainException(string say) : base(say) { } }
    /// 返事が書きかけのまま終わった。why は記録に残すわけ(会話の文は入れない)
    public class CutException : BrainException { public readonly string why; public CutException(string why) : base("返事が途中で切れちゃったみたい。もう一度、短めに聞いてみてね。") { this.why = why; } }

    /// AIへのつなぎ方。AI フォルダの JSON 1つが、AI 1つ。
    /// kind が command なら、ログイン済みのコマンドを呼ぶ。openai なら、OpenAI と同じ形で話せる所(Ollama、LM Studio など)へ送る。
    /// コマンドを書けるのは AI フォルダだけ。もらったキャラクターのフォルダからは、何も実行できないようにしておく
    public class Brain
    {
        public class Problem { public string[] words = { }; public string say = ""; }
        public string name = "", kind = "command", model = "", stdin = "", reply = "text", error = "", url = "", keyEnv = "";
        /// 鍵のいるAI。keyForm は鍵の形(コピーしたものが鍵かを見分ける)、keyPage は鍵をもらうページ
        public string keyForm = "", keyPage = "";
        /// なくてもよい合言葉をしまう名前。手元のAIのアプリ(LM Studio)で、合言葉を求める設定にしている人だけが使う
        public string token = "";
        /// 設定の画面で、選ぶ人に見せる一言(おすすめなど)。なくてもよい
        public string hint = "";
        /// 使う前に登録のいるAI。needs のファイルがなければ、選んだときに setup のアプリを開く
        public string needs = "", setup = "";
        public bool OpenSetup()
        {
            if (needs == "" || System.IO.File.Exists(Full(needs)) || !Directory.Exists(Full(setup))) return false;
            try { var i = new ProcessStartInfo("/usr/bin/open") { UseShellExecute = false }; i.ArgumentList.Add(Full(setup)); Process.Start(i); return true; } catch (Exception) { return false; }
        }
        static string Full(string p) => p.StartsWith("~/") ? Path.Combine(Home, p.Substring(2)) : p;
        /// kind が openai のとき、返事の長さの上限(トークン)。返事の前に考えるモデルは、考えた分も数えるので長くする
        public int most = 600;
        /// kind が openai のとき、頼むたびに一緒に送る設定。Ollama では、長く考えずにすぐ返事をさせる reasoning_effort に使う
        public JObject extra = new JObject();
        /// 先に起動しておくか。{talk} を標準入力だけで渡すコマンドで使える
        /// kind が openai なら、モデルを先に読み込ませる(手元で動くAIだけに付ける。ネットのAIでは料金がかかることがある)
        public bool early;
        /// reply が lines のとき。出てくる JSON の行のうち、where に合う行の final が返事の全文、delta が書きかけの続き
        public string delta = "", final = ""; public Dictionary<string, string> where = new Dictionary<string, string>();
        public string queueThread = "";             // reply が queue のときに送る、選んだスレッドの UUID
        public string desktopProcess = "";         // 終了しているときは backgroundArgs で同じスレッドを続ける
        public string[] backgroundArgs = { };
        public int backgroundSeconds = 180;
        public int order = 99, seconds = 90;
        public string[] find = { }, args = { }, forget = { };
        public Problem[] problems = { };
        /// いつもアプリで話しているのと同じAIにする設定。なければ、つながるだけの別人
        public SameSelf same;
        /// コマンドの入れ方が書いてあるページ
        public string install = "";
        [JsonIgnore] public string Lack => install == "" ? $"このパソコンには、{name}がまだ入っていないみたい。" : $"{name}と話すには、CLI版（ターミナルで使うもの）が必要だよ。アプリ版だけでは話せないよ。入れて、一度ログインしてね。";
        [JsonIgnore] public string Key;
        [JsonIgnore] public string File;
        [JsonIgnore] public bool Found => Exe != null;
        [JsonIgnore] public bool Queues => reply == "queue";
        /// コマンドの場所。書いてある所になければ、Windowsでは PATH の通った所も探す(入れ方によって場所が違うため)
        string Exe => find.Select(Full).Concat(OnPath()).FirstOrDefault(System.IO.File.Exists);
        IEnumerable<string> OnPath()
        {
#if UNITY_STANDALONE_WIN
            var names = find.Select(Path.GetFileName).Where(n => n.EndsWith(".exe")).Distinct().ToArray();
            // アプリを開いたあとに入れたものも見つかるように、いまの設定を読み直す
            var all = string.Join(";", new[] { EnvironmentVariableTarget.Process, EnvironmentVariableTarget.User, EnvironmentVariableTarget.Machine }.Select(t => { try { return Environment.GetEnvironmentVariable("PATH", t) ?? ""; } catch (Exception) { return ""; } }));
            foreach (var d in all.Split(';')) foreach (var n in names) { string f; try { f = Path.Combine(Environment.ExpandEnvironmentVariables(d.Trim().Trim('"')), n); } catch (ArgumentException) { continue; } if (Path.IsPathRooted(f)) yield return f; }
#else
            yield break;
#endif
        }
        [JsonIgnore] public bool NeedsSetup => needs != "" && !System.IO.File.Exists(Full(needs));
        /// いま入っているモデルの名前。動いていなければ失敗する
        public List<string> Models() { using var w = Web(); w.Timeout = TimeSpan.FromSeconds(4); using var r = w.GetAsync(url + "/models").GetAwaiter().GetResult(); Check(r); return JObject.Parse(r.Content.ReadAsStringAsync().GetAwaiter().GetResult())["data"].Select(m => (string)m["id"]).ToList(); }

        /// own は、このパソコンだけに足したAIの置き場所(配るものには入らない)
        public static List<Brain> All(string root, string own)
        {
            var list = new List<Brain>();
            foreach (var folder in new[] { Path.Combine(root, "AI"), Path.Combine(own, "AI") }) if (Directory.Exists(folder)) foreach (var f in Directory.GetFiles(folder, "*.json"))
            {
                try { var b = JsonConvert.DeserializeObject<Brain>(System.IO.File.ReadAllText(f)); b.Key = Path.GetFileNameWithoutExtension(f); b.File = f; if (list.All(o => o.Key != b.Key)) list.Add(b); }
                catch (Exception e) { UnityEngine.Debug.LogWarning($"[mascot] AIの設定が読めない {Path.GetFileName(f)} {e.Message}"); }
            }
            return list.OrderBy(b => b.order).ThenBy(b => b.Key).ToList();
        }

        /// 1回分の返事をもらう。talk は (自分の言葉か, 文) の並びで、最後が今の言葉
        /// partial には、書きかけの全文が、届くたびに渡る(出せるAIだけ。別の流れから呼ばれる)
        /// 書きかけで終わったら CutException。1文もできていなければ、短い返事を頼んで、1度だけやり直す
        public Task<string> Ask(string system, string you, string me, List<(bool mine, string text)> talk, Action<string> partial) => Task.Run(() =>
        {
            if (Queues)
            {
                if (!Guid.TryParse(queueThread, out _)) throw new BrainException("送る先のスレッドが設定されていないよ。");
                var message = (all: "", said: talk[talk.Count - 1].text);
                if (backgroundArgs.Length > 0 && desktopProcess != "" && !Outside.Running(desktopProcess))
                    return Finish(Start("", message, backgroundArgs), "", message, null, background: true);
                return Command("", message, null);
            }
            if (kind != "openai")
            {
                if (same?.history == "codex" && Exe is string exe)
                    system += Outside.History(LaunchInfo(exe, Path.GetTempPath()), same, you, me);
                return Command(system, (Script(you, me, talk), talk[talk.Count - 1].text), partial);
            }
            var soFar = ""; system += "\n- " + Now;
            try { return Http(system, talk, s => { soFar = s; partial?.Invoke(s); }); }
            catch (CutException e) when (Talk.Whole(soFar) == "")
            {
                UnityEngine.Debug.Log($"[mascot] 返事が途中で切れたので、頼み直す {Key} {e.why}");
                var again = talk.ToList(); again[again.Count - 1] = (true, again[again.Count - 1].text + "\n(さっきの返事は、途中で切れました。1〜2文で短く答えてください)");
                return Http(system, again, partial);
            }
        });
        /// 手元のAIに渡す、これまでの会話の長さ(文字)。覚えていられる長さが短いので(Ollama は 4096 が普通)、古い方から減らす
        const int Memory = 2500;
        static string Now => $"今の日時: {DateTime.Now:yyyy年M月d日 H時m分}";

        static string Script(string you, string me, List<(bool mine, string text)> talk)
        {
            string Line((bool mine, string text) l) => $"{(l.mine ? you : me)}: {l.text}";
            var past = string.Join("\n", talk.Take(talk.Count - 1).Select(Line));
            return $"{Now}\n\nこれまでの会話:\n{(past == "" ? "なし" : past)}\n\n{Line(talk[talk.Count - 1])}\n\n{me}の返事の文だけを書いてください。";
        }

        static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        /// 起動したコマンド1つ。入力はまだ渡していないことがある
        class Run
        {
            public Process p; public string work, key; public Task<string> err;
            public void Kill() { try { if (!p.HasExited) { p.Kill(); p.WaitForExit(500); } } catch (Exception) { } Clean(); }
            public void Clean() { try { Directory.Delete(work, true); } catch (Exception) { } }
        }
        Run waiting; readonly object gate = new object();
        string KeyOf(string system) => model + "\n" + system;

        /// 話しかけられる前に起動しておく。前と同じ頼み方のものが待っていれば、そのまま使う
        public void Early(string system)
        {
            if (!early) return;
            if (kind == "openai") { WarmUp(system); return; }
            Task.Run(() =>
            {
                lock (gate)
                {
                    if (waiting != null && waiting.key == KeyOf(system) && !waiting.p.HasExited) return;
                    waiting?.Kill(); waiting = null;
                    try { waiting = Start(system, default); } catch (Exception) { }
                }
            });
        }
        /// 待たせているコマンドを終える
        public void Rest() { lock (gate) { waiting?.Kill(); waiting = null; } }
        Run Take(string system)
        {
            lock (gate) { var w = waiting; waiting = null; if (w == null) return null; if (w.key == KeyOf(system) && !w.p.HasExited) return w; w.Kill(); return null; }
        }

        // 1回で置きかえる。会話の中に {model} などと書かれても、中身には触れない
        // {talk} はここまでの会話ごと、{said} は今の言葉だけ(会話を自分で覚えているAIに使う)
        string Fill(string s, string system, (string all, string said) talk, string work) => Regex.Replace(s, @"\{(system|talk|talk:json|said|said:json|model|queueThread|out)\}", m => m.Groups[1].Value switch { "system" => system, "talk" => talk.all ?? "", "talk:json" => JsonConvert.ToString(talk.all ?? ""), "said" => talk.said ?? "", "said:json" => JsonConvert.ToString(talk.said ?? ""), "model" => model, "queueThread" => queueThread, _ => Path.Combine(work, "reply.txt") });
        ProcessStartInfo LaunchInfo(string exe, string work)
        {
            var info = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = work };
            foreach (var k in info.Environment.Keys.Where(k => forget.Any(k.StartsWith)).ToArray()) info.Environment.Remove(k);
#if UNITY_STANDALONE_WIN
            info.Environment["PATH"] = Path.GetDirectoryName(exe) + ";" + Environment.GetEnvironmentVariable("PATH");
#else
            info.Environment["PATH"] = string.Join(":", Path.GetDirectoryName(exe), "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin", "/bin", "/usr/sbin", "/sbin");
#endif
            return info;
        }

        Run Start(string system, (string all, string said) talk, string[] commandArgs = null)
        {
            var exe = Exe;
            if (exe == null) throw new BrainException(Lack + "入れ方は、「設定…」→「AIのつなぎ方」から開けるよ。");
            var work = Path.Combine(Path.GetTempPath(), "mascotte_ai_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(work);
            var info = LaunchInfo(exe, work);
            var arguments = commandArgs ?? args;
            for (var i = 0; i < arguments.Length; i++)
            {
                // モデルを書いていなければ、指定ごと省いて、そのAIのおまかせにする
                if (model == "" && (arguments[i] == "{model}" || i + 1 < arguments.Length && arguments[i + 1] == "{model}")) continue;
                info.ArgumentList.Add(Fill(arguments[i], system, talk, work));
            }
            var q = Process.Start(info);
            return new Run { p = q, work = work, key = KeyOf(system), err = q.StandardError.ReadToEndAsync() };
        }

        string Command(string system, (string all, string said) talk, Action<string> partial)
        {
            var ready = Take(system);
            if (ready != null)
            {
                var said = false;
                try { return Finish(ready, system, talk, s => { said = true; partial?.Invoke(s); }); }
                // 待たせている間に具合が悪くなっていたら、起動し直してもう一度だけ頼む
                catch (Exception e) when (!said && !(e is TimeoutBrainException)) { }
            }
            return Finish(Start(system, talk), system, talk, partial);
        }
        class TimeoutBrainException : BrainException { public TimeoutBrainException() : base("返事に時間がかかりすぎたみたい。もう一度話しかけてね。") { } }
        string Finish(Run r, string system, (string all, string said) talk, Action<string> partial, bool background = false)
        {
            var p = r.p; var late = false; var end = DateTime.UtcNow.AddSeconds(background ? backgroundSeconds : seconds); int Left() => Math.Max(0, (int)(end - DateTime.UtcNow).TotalMilliseconds);
            try
            {
                try { var b = new UTF8Encoding(false).GetBytes(background ? talk.said : Fill(stdin, system, talk, r.work)); p.StandardInput.BaseStream.Write(b, 0, b.Length); p.StandardInput.Close(); } catch (IOException) { }
                var output = ""; var text = ""; var bad = false;
                if (reply == "lines")
                {
                    var log = new StringBuilder(); var soFar = "";
                    while (true)
                    {
                        var next = p.StandardOutput.ReadLineAsync(); if (!next.Wait(Left())) { late = true; throw new TimeoutBrainException(); }
                        if (next.Result == null) break;
                        JObject j; try { j = JObject.Parse(next.Result); } catch (JsonException) { log.AppendLine(next.Result); continue; }
                        if (delta != "" && j.SelectToken(delta) is JValue { Type: JTokenType.String } d) { soFar += (string)d; partial?.Invoke(soFar); continue; }
                        log.AppendLine(next.Result);
                        if (where.All(w => (string)(j.SelectToken(w.Key) as JValue) == w.Value) && j.SelectToken(final) is JValue v) { text = (string)v ?? ""; bad = error != "" && (bool?)j.SelectToken(error) == true; break; }
                    }
                    output = log.ToString();
                }
                else
                {
                    var o = p.StandardOutput.ReadToEndAsync();
                    if (!p.WaitForExit(Left())) { late = true; throw new TimeoutBrainException(); }
                    o.Wait(3000); output = o.IsCompleted ? o.Result : "";
                    var file = Path.Combine(r.work, "reply.txt");
                    if (background)
                    {
                        if (p.ExitCode == 0) text = CompletedCodexReply(output);
                        else bad = true;
                    }
                    else if (Queues)
                    {
                        if (p.ExitCode == 0) return "";
                        bad = true;
                    }
                    else if (reply == "file") text = System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : "";
                    else if (reply.StartsWith("json:"))
                    {
                        int a = output.IndexOf('{'), z = output.LastIndexOf('}');
                        try { var j = JObject.Parse(a >= 0 && z > a ? output.Substring(a, z - a + 1) : "{}"); text = (string)j[reply.Substring(5)] ?? ""; bad = error != "" && (bool?)j[error] == true; }
                        catch (Exception) { bad = true; }
                    }
                    else text = output;
                }
                if (!bad && text.Trim() != "") return text;
                r.err.Wait(1000);
                var err = r.err.IsCompleted ? r.err.Result.Trim() : "";
                // つながらないわけを記録に残す。会話の文は入れない(コマンドの出したエラーだけ)
                UnityEngine.Debug.LogWarning($"[mascot] {Key} のエラー {(p.HasExited ? "番号" + p.ExitCode : "動いたまま")} {Short(err)} {(bad ? Short(text) : "")}");
                throw Trouble(text + output + err);
            }
            // 返事をもらったら、終わるのを待たずに片付ける
            finally { Task.Run(() => { try { if (late || !p.WaitForExit(4000)) { p.Kill(); p.WaitForExit(1000); } } catch (Exception) { } r.Clean(); p.Dispose(); }); }
        }
        static string CompletedCodexReply(string output)
        {
            var response = "";
            foreach (var line in output.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                JObject item;
                try { item = JObject.Parse(line); } catch (JsonException) { continue; }
                var type = (string)item["type"];
                if (type == "item.completed" && (string)item.SelectToken("item.type") == "agent_message")
                    response = (string)item.SelectToken("item.text") ?? "";
                if (type == "turn.completed") return response;
            }
            return "";
        }
        static string Short(string s) => s.Length > 300 ? s.Substring(0, 300) + "…" : s;
        BrainException Trouble(string log)
        {
            var low = log.ToLowerInvariant(); var hit = problems.FirstOrDefault(p => p.words.Any(low.Contains));
            return new BrainException(hit?.say ?? "うまく返事をもらえなかったみたい。もう一度話しかけてね。");
        }


        HttpClient Web()
        {
            var web = new HttpClient { Timeout = TimeSpan.FromSeconds(seconds) };
            var secret = keyEnv != "" ? Secrets.Get(keyEnv) : token != "" ? Secrets.Get(token) : null;
            if (keyEnv != "" && secret == "") throw new BrainException($"{name}の鍵がまだないみたい。鍵をコピーして、メニューの「AI」で{name}を選んでね。");
            if (!string.IsNullOrEmpty(secret)) web.DefaultRequestHeaders.Add("Authorization", "Bearer " + secret);
            return web;
        }
        void Check(HttpResponseMessage r) { if ((int)r.StatusCode == 401 && token != "") throw new BrainException($"{name}は、合言葉がいる設定になっているみたい。「設定…」→「AIのつなぎ方」で入れてね。"); if (!r.IsSuccessStatusCode) throw Trouble((int)r.StatusCode + " " + r.Content.ReadAsStringAsync().GetAwaiter().GetResult()); }
        /// 使うモデルの名前。書いていなければ、入っているもののうち、話せる最初のものを使う(文を数字にするだけのモデルは除く)
        string Use(HttpClient web)
        {
            if (model != "" && !missing) return model;
            // LM Studio なら、話せるモデルだけを見分けられる。読み込んであるものを先に使う
            if (url.EndsWith("/v1")) try
            {
                using var a = web.GetAsync(url.Substring(0, url.Length - 3) + "/api/v1/models").GetAwaiter().GetResult();
                if (a.IsSuccessStatusCode && JObject.Parse(a.Content.ReadAsStringAsync().GetAwaiter().GetResult())["models"] is JArray all)
                {
                    var llm = all.Where(m => (string)m["type"] == "llm").ToList(); if (llm.Count == 0) throw new BrainException($"{name}に、まだ話せるモデルが入っていないみたい。");
                    return (string)llm.Select(m => m.SelectToken("loaded_instances[0].id")).FirstOrDefault(i => i != null) ?? (string)llm[0]["key"];
                }
            }
            catch (JsonException) { }
            using var r = web.GetAsync(url + "/models").GetAwaiter().GetResult(); Check(r); if (missing) UnityEngine.Debug.Log($"[mascot] {model} が入っていないので、入っているモデルを使う");
            var use = (string)JObject.Parse(r.Content.ReadAsStringAsync().GetAwaiter().GetResult())["data"]?.Select(m => (string)m["id"]).FirstOrDefault(i => i != null && i.IndexOf("embed", StringComparison.OrdinalIgnoreCase) < 0);
            return string.IsNullOrEmpty(use) ? throw new BrainException($"{name}に、まだモデルが入っていないみたい。入れてから、もう一度話しかけてね。") : use;
        }
        static JObject Message(string role, string content) => new JObject { ["role"] = role, ["content"] = content };
        /// 書いてあるモデルが、手元のAIのアプリに入っていなかった。入っているもので代わりをする
        volatile bool missing;
        HttpResponseMessage Post(HttpClient web, JArray messages, int most, bool stream)
        {
            var body = new JObject { ["model"] = Use(web), ["messages"] = messages, ["stream"] = stream, ["max_tokens"] = most }; body.Merge(extra);
            var q = new HttpRequestMessage(HttpMethod.Post, url + "/chat/completions") { Content = new StringContent(body.ToString(), Encoding.UTF8, "application/json") };
            var r = web.SendAsync(q, stream ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead).GetAwaiter().GetResult();
            if (r.StatusCode == System.Net.HttpStatusCode.NotFound && keyEnv == "" && model != "" && !missing) { r.Dispose(); missing = true; try { return Post(web, messages, most, stream); } catch (Exception) { missing = false; throw; } }
            Check(r); return r;
        }

        int warming; DateTime warmed;
        /// 1文字だけ返事をさせて、モデルと性格を先に読み込ませる
        void WarmUp(string system)
        {
            if (DateTime.UtcNow < warmed.AddSeconds(60) || System.Threading.Interlocked.Exchange(ref warming, 1) == 1) return;
            Task.Run(() =>
            {
                try { using var web = Web(); using var r = Post(web, new JArray(Message("system", system), Message("user", "やあ")), 1, false); warmed = DateTime.UtcNow; }
                // 動いていなければ、話しかけたときに知らせる
                catch (Exception) { }
                finally { System.Threading.Volatile.Write(ref warming, 0); }
            });
        }

        static string NoThought(string s) => Regex.Replace(s, @"<think>.*?(</think>|$)", "", RegexOptions.Singleline).TrimStart();
        string Http(string system, List<(bool mine, string text)> talk, Action<string> partial)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            try
            {
                using var web = Web();
                var from = 0; if (keyEnv == "") { var sum = talk.Sum(l => l.text.Length); while (sum > Memory && from + 2 < talk.Count) { sum -= talk[from].text.Length + talk[from + 1].text.Length; from += 2; } }
                var messages = new JArray(Message("system", system)); foreach (var l in talk.Skip(from)) messages.Add(Message(l.mine ? "user" : "assistant", l.text));
                using var r = Post(web, messages, most, true);
                using var lines = new StreamReader(r.Content.ReadAsStreamAsync().GetAwaiter().GetResult(), Encoding.UTF8);
                var soFar = ""; string finish = null; var done = false;
                while (true)
                {
                    var next = lines.ReadLineAsync();
                    if (!next.Wait(Math.Max(0, (int)(end - DateTime.UtcNow).TotalMilliseconds))) throw new TimeoutBrainException();
                    var l = next.Result; if (l == null) break;
                    if (!l.StartsWith("data:", StringComparison.Ordinal)) continue;
                    l = l.Substring(5).Trim(); if (l == "[DONE]") { done = true; break; }
                    JObject j; try { j = JObject.Parse(l); } catch (JsonException) { continue; }
                    if (j["error"] != null) throw Trouble(l);
                    finish = (string)j.SelectToken("choices[0].finish_reason") ?? finish;
                    var more = (string)j.SelectToken("choices[0].delta.content"); if (string.IsNullOrEmpty(more)) continue;
                    soFar += more; var shown = NoThought(soFar);
                    // 同じ字ばかり並べ始めたら、終わるのを待たずにやめる
                    var stuck = Talk.Stuck(shown); if (stuck >= 0) { partial?.Invoke(shown.Substring(0, stuck)); throw new CutException("同じ字の繰り返し"); }
                    // 「<think>」が書きかけの間は渡さない
                    if (shown != "" && !"<think>".StartsWith(shown, StringComparison.Ordinal)) partial?.Invoke(shown);
                }
                var text = NoThought(soFar).Trim();
                if (finish == "length") throw new CutException("長さの上限");
                if (text != "" && finish == null && !done) throw new CutException("つながりが切れた");
                return text != "" ? text : throw Trouble("");
            }
            catch (HttpRequestException) { throw new BrainException(keyEnv != "" ? $"{name}につながらなかったみたい。ネットを確かめて、もう一度話しかけてね。" : $"{name}が動いていないみたい。アプリを開いてから、もう一度話しかけてね。"); }
            catch (AggregateException e) when (e.GetBaseException() is IOException) { throw new CutException("つながりが切れた"); }
            catch (OperationCanceledException) { throw new TimeoutBrainException(); }
        }
    }
}
