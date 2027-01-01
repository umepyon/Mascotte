using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UniVRM10;
using UnityEngine;

namespace Mascot
{
    public static class Talk
    {
        public static readonly Vector2 AskSize = new Vector2(500, 56);
        /// 返事の中の [ ] に書ける言葉。表情
        public static readonly Dictionary<string, ExpressionKey> Moods = new Dictionary<string, ExpressionKey>
        { ["笑顔"] = ExpressionKey.Happy, ["悲しい"] = ExpressionKey.Sad, ["怒る"] = ExpressionKey.Angry, ["驚く"] = ExpressionKey.Surprised };
        /// しぐさ
        public static readonly Dictionary<string, Gesture> Gestures = new Dictionary<string, Gesture>
        {
            ["手を振る"] = Gesture.Wave, ["グッジョブ"] = Gesture.Thumb, ["ウインク"] = Gesture.ThumbWink, ["指ハート"] = Gesture.FingerHeart, ["両手ハート"] = Gesture.BothHeart,
            ["投げキッス"] = Gesture.Kiss, ["万歳"] = Gesture.Banzai, ["あくび"] = Gesture.Yawn, ["伸び"] = Gesture.Stretch,
        };
        /// 今の子だけのしぐさ(character.json の motions の signs)
        public static string[] Extras = { };
        /// 頼まれたときの動き
        public static string[] Asks = { "座る", "窓に座る", "寝る", "立つ", "散歩", "スキップ" };

        // 「窓に座って」「ウィンドウのふちにちょこんと腰かけて」など。「窓じゃなくて床に」「窓に座らないで」は除く
        static readonly Regex onWindow = new Regex(@"(窓|まど|ウィンドウ|ウインドウ)(?:(?!じゃな|ではな|でな|ない|なく|床|ゆか|椅子|いす|イス)[^。！？!?\n]){0,12}?(座|すわ|腰を?[か掛])(?!らないで|らなくて|らず|けないで|けなくて|るな(?![らん])|るのは?(やめ|だめ|ダメ|なし|いや)|らせな|って?(は|ちゃ)?(だめ|ダメ|いけ|ほしくな)|っちゃ|りたくな)");
        /// 返事の合図のうち、する動き。「窓に座る」は「座る」より先。窓に座ってと頼まれたのに「座る」だけが付いたら、窓のほうにする
        public static string Pick(string asked, List<string> signs)
        {
            var all = signs.Where(s => Asks.Contains(s) || DuetScript.Names.Contains(s)).ToList(); var first = all.FirstOrDefault();
            return first == "座る" && (all.Contains("窓に座る") || onWindow.IsMatch(asked ?? "")) ? "窓に座る" : first;
        }

        /// 書きかけの返事のうち、もう話してよい、最後の文の終わりまでの長さ。
        /// 「！？」や「。」」の途中で切らないように、次の字が来るまでは待つ
        public static int Ready(string s)
        {
            for (var i = s.Length - 1; i > 0; i--)
            {
                if (Tail.IndexOf(s[i]) >= 0) continue;
                var k = i; while (k > 0 && Tail.IndexOf(s[k - 1]) >= 0) { k--; if (Ends.IndexOf(s[k]) >= 0) return i; }
            }
            return 0;
        }
        /// AIが壊れて、同じ字や言葉を並べ続けている所の始まり。なければ -1 (例: 「初代の総理大臣は--------…」)。
        /// 「ーーー」「！！！」「www」くらいは、ふつうの返事にもあるので、記号は10個、ほかは16回続いたときだけ
        public static int Stuck(string s)
        {
            var from = Math.Max(0, s.Length - 400);
            var m = Regex.Match(s.Substring(from), @"([-‐‑–—−_=*#~|+/\.])(?:\s?\1){9,}|(\S.{0,11}?)\2{15,}", RegexOptions.Singleline);
            return m.Success ? from + m.Index : -1;
        }
        /// 途中で切れた返事のうち、最後まで書けている文まで。1文もなければ空
        public static string Whole(string s) { var t = s.Substring(0, Ready(s + " ")); return Split(t, new List<string>()) == "" ? "" : t; }
        /// 声にするときの区切り。1つの文ずつ作ると、早く話し始められる。短すぎる文は、次の文とまとめる
        public static List<string> Sentences(string s)
        {
            var all = new List<string>(); var part = "";
            foreach (Match m in Regex.Matches(s, @"[^。！？!?\n]*[。！？!?\n」』）)…]*"))
            {
                part += m.Value; if (part.Trim().Length < 8) continue;
                all.Add(part.Trim()); part = "";
            }
            // 残りが短ければ、前の文に付ける
            if (part.Trim() != "") { if (all.Count > 0) all[all.Count - 1] += part.TrimEnd(); else all.Add(part.Trim()); }
            return all;
        }
        const string Ends = "。！？!?\n", Tail = Ends + "」』）)…";
        /// 返事から [ ] の合図を抜き出し、読む文だけを返す
        public static string Split(string reply, List<string> signs)
        {
            var known = Moods.Keys.Concat(Gestures.Keys).Concat(Extras).Concat(Asks).Concat(DuetScript.Names).ToArray();
            var t = Regex.Replace(reply, @"[\[［【]\s*([^\[\]［］【】\n]{1,14}?)\s*[\]］】]", m =>
            {
                foreach (var s in m.Groups[1].Value.Split('、', ',', '，', '・', ' ', '/')) if (known.Contains(s)) signs.Add(s);
                return "";
            });
            // 飾りの記号、リンク、絵文字を外す
            t = Regex.Replace(t, @"\[([^\]]+)\]\([^)]*\)", "$1"); t = Regex.Replace(t, @"https?://\S+", "");
            t = Regex.Replace(t, @"(?m)^\s*(#{1,6}|[-*•]|>)\s+", ""); t = Regex.Replace(t, @"\*\*|__|`+", "");
            t = Regex.Replace(t, @"[\uD83C-\uD83E][\uDC00-\uDFFF]|[\u2600-\u27BF\uFE0F\u200D]", "");
            return Regex.Replace(t, @"\s*\n\s*", "\n").Trim();
        }
    }

    /// 話しかけられて、AIの返事を、ふきだしと表情としぐさで返す
    public partial class Actor
    {
        public ITalkWindow talk = new NoTalkWindow();
        public string root = "";
        class Line { public bool mine; public string text; public string signs = ""; }
        List<Line> lines; List<Brain> brains; Task<string> asking; string asked; int askNo; float askedAt;
        string saying = ""; Vector2 sayBox; float sayUntil, mouthUntil, lookUntil; Look sayLook; string doing; float doAt;
        const int Keep = 40;
        bool Thinking => asking != null;
        bool Talking => Thinking || saying != "" || talk.IsOpen || doing != null;
        List<Brain> Brains => brains ??= Brain.All(root, Application.persistentDataPath);
        Brain Mind => Brains.FirstOrDefault(b => b.Key == settings.ai) ?? Brains.FirstOrDefault();
        string TalkFile
        {
            get
            {
                // 会話は、キャラクターのフォルダには入れない。フォルダごと人に渡しても、会話が付いていかないようにする
                var home = Environment.GetEnvironmentVariable("MASCOT_HOME");
                return Path.Combine(string.IsNullOrEmpty(home) ? Application.persistentDataPath : home, "talk", Crew.Me + ".json");
            }
        }
        List<Line> Lines
        {
            get
            {
                if (lines != null) return lines;
                try { lines = File.Exists(TalkFile) ? JsonConvert.DeserializeObject<List<Line>>(File.ReadAllText(TalkFile)) : null; DropStuck(); } catch (Exception e) { Debug.LogWarning("[mascot] 会話が読めない " + e.Message); }
                return lines ??= new List<Line>();
            }
        }
        /// 前の版で覚えてしまった、壊れた返事を、聞いたことごと除く。残すと、次の返事もまねをして壊れる
        void DropStuck()
        {
            if (lines == null) return;
            for (var i = lines.Count - 1; i >= 0; i--) if (!lines[i].mine && Talk.Stuck(lines[i].text ?? "") >= 0) { lines.RemoveAt(i); if (i > 0 && lines[i - 1].mine) lines.RemoveAt(--i); }
        }
        void Remember()
        {
            if (Lines.Count > Keep) Lines.RemoveRange(0, Lines.Count - Keep);
            try { Directory.CreateDirectory(Path.GetDirectoryName(TalkFile)); File.WriteAllText(TalkFile, JsonConvert.SerializeObject(Lines, Formatting.Indented)); } catch (IOException e) { Debug.LogWarning("[mascot] " + e.Message); }
        }
        void Forget() { Hush(); flow = new Flow(); Lines.Clear(); Remember(); askNo++; asking = null; Say("ここまでの会話は忘れたよ。", 3); }

        public void OpenTalk()
        {
            if (state == State.Walk) { neighbors.goal = null; Stand(); }
            WakeToTalk(); WarmVoice(); Recall(); Mind?.Early(Persona()); HintVoice();
            talk.Names(Crew.Others.Append(Crew.Me).SelectMany(w => Crew.CallNames(w).Prepend(Crew.NameOf(w))).Append(settings.you).Where(n => !string.IsNullOrEmpty(n)).Distinct());
            talk.Open($"{settings.name}に話しかける");
        }
        /// 眠っているときに話しかけられたら起きる(床なら立つ、窓の上なら座る)。座っているときと、ただ寝転がっているときは、そのままの姿で話す
        void WakeToTalk()
        {
            if (state != State.Sit || !Sleeps(lieNext ?? sitting)) return;
            if (seat == 0) { GetUp("起きる"); lieNext = null; }
            else SitDown(Seat.Edge);
        }
        /// 鍵のいるAIなら、鍵がそろっているか。コピーしてある鍵は、選んだときにだけ受け取って、しまう
        bool HasKey(Brain b)
        {
            if (b.keyEnv == "" || b.keyForm == "") return true;
            // 試すとき用。MASCOT_COPIED を、コピーしてあるものの代わりにする
            var fake = debug ? Environment.GetEnvironmentVariable("MASCOT_COPIED") : null;
            var copied = (fake ?? GUIUtility.systemCopyBuffer ?? "").Trim();
            if (Regex.IsMatch(copied, b.keyForm))
            {
                if (!Secrets.Put(b.keyEnv, copied)) { Say("鍵をしまえなかったみたい。もう一度選んでね。", 6); return false; }
                if (fake == null) GUIUtility.systemCopyBuffer = ""; return true;
            }
            if (Secrets.Get(b.keyEnv) != "") return true;
            Say($"{b.name}には鍵がいるよ。開いたページで鍵を作ってコピーしたら、もう一度{b.name}を選んでね。", 12);
            if (!debug && b.keyPage.StartsWith("https://")) Application.OpenURL(b.keyPage);
            return false;
        }
        void UseBrain(Brain b) { if (!HasKey(b)) return; Mind?.Rest(); settings.ai = b.Key; settings.Save("ai", b.Key); askNo++; asking = null; Hush(); if (b.OpenSetup()) Say($"{b.name}の登録の画面を開いたよ。終わったら、話しかけてね。", 10); else Say($"これからは{b.name}で話すね。", 3); }

        string Persona()
        {
            var you = settings.you; var others = Crew.Present().Select(Crew.NameOf).ToArray();
            var can = Talk.Asks.Concat(others.Length > 0 ? DuetScript.Names : new string[0]);
            return $@"あなたは「{settings.name}」。パソコンの画面にいる小さなデスクトップマスコットとして、{you}と話します。
{string.Join("\n", (settings.persona ?? new string[0]).Select(p => "- " + p))}
- 相手のことは「{you}」と呼ぶ。{(others.Length > 0 ? $"同じ画面に{string.Join("、", others)}がいる。" : "")}
- 相手の言葉は、声を聞き取って文字にしたものかもしれない。名前はよく聞き違えられる(「{you}」「{settings.name}」{string.Concat(others.Select(o => $"「{o}」"))}が、似た音の別の言葉になる。例: 「ネロ」が「寝ろ」、「凛子」が「リンゴ」)。似た音なら黙ってその名前として受け取り、聞き違いのことは話題にしない。
- 返事は話し言葉で1〜3文、80文字くらいまで。長い説明を頼まれたときだけ少し長くする。
- 声に出して読める文にする。箇条書き、URL、絵文字、見出しは使わない。
- 返事の最初に、気持ちに合う合図を1つか2つ、[ ] に入れて付ける。例: [笑顔][手を振る]おかえり！
  - 表情: {string.Join("、", Talk.Moods.Keys)}
  - しぐさ(合うときだけ): {string.Join("、", own.signs.Keys.Concat(Talk.Gestures.Keys.Where(k => settings.signs == null || settings.signs.Contains(k))).Distinct())}
  - 動き({you}に頼まれたときだけ): {string.Join("、", can)}
  - 「座る」は床、「窓に座る」は画面のウィンドウの上。窓に座ってと頼まれたら「窓に座る」を付ける
  - 動きを頼まれて引き受けるときは、その動きの合図を必ず付ける。合図がないと体は動かない。ここにない合図は作らない。
- できるのは会話と、上の動きだけ。道具は使わない。ファイルやアプリの操作を頼まれたら、できないと正直に言う。知らないことは知らないと言う。" + About;
        }

        void Send(string text)
        {
            var b = Mind;
            if (b == null) { Say("つなぐAIが見つからないよ。AI のフォルダを見てね。", 6); return; }
            if (Thinking) return;
            WakeToTalk(); Hush(); WarmVoice();
            asked = text; askedAt = now; askNo++;
            var all = Lines.Skip(Math.Max(0, Lines.Count - 20)).Select(l => (l.mine, l.signs + l.text)).Append((true, text)).ToList();
            var f = flow = new Flow();
            asking = b.Ask(Persona(), settings.you, settings.name, all, s => f.text = s);
            Say("…", 999); lookUntil = Mathf.Min(lookUntil, now + LookFade);
        }
        /// 書きかけの返事。文が1つできるたびに、ふきだしに足して声にする
        class Flow { public volatile string text = ""; public string seen = "", said = ""; public bool begun; public string mood; }
        Flow flow = new Flow();
        string Clean(string reply, List<string> signs) => Regex.Replace(Talk.Split(reply, signs), $"^{Regex.Escape(settings.name)}[:：]\\s*", "");
        void Flowing()
        {
            var s = flow.text; if (s == flow.seen) return; flow.seen = s;
            var z = Talk.Ready(s); if (z == 0) return;
            var signs = new List<string>(); Add(Clean(s.Substring(0, z), signs), signs, false);
        }
        /// text はここまでの全文。まだ話していない続きだけを話す
        void Add(string text, List<string> signs, bool all)
        {
            if (!text.StartsWith(flow.said, StringComparison.Ordinal)) { if (all) Say(text, 3 + 0.17f * text.Length); return; }
            var more = text.Substring(flow.said.Length).Trim();
            if (more == "" || !all && more.Length < 5) return;
            if (!flow.begun)
            {
                flow.begun = true; Debug.Log($"[mascot] 最初の文 {now - askedAt:0.0}秒");
                var mood = flow.mood = signs.FirstOrDefault(Talk.Moods.ContainsKey);
                sayLook = mood == null ? new Look { mood = ExpressionKey.Relaxed, weight = 0.4f } : new Look { mood = Talk.Moods[mood], weight = 0.75f };
                mouthUntil = Voiced ? 0 : now + 0.4f;
            }
            flow.said = text; Say(text, 3 + 0.17f * text.Length);
            if (Voiced) Speak(more, flow.mood); else mouthUntil = Mathf.Max(now, mouthUntil) + 0.11f * more.Length;
            lookUntil = Mathf.Max(lookUntil, Mathf.Max(now, mouthUntil) + 1.4f);
        }
        void Answer()
        {
            var t = asking; asking = null; var signs = new List<string>(); string reply = t.IsFaulted ? null : t.Result;
            // 途中で切れたら、書けている文までを返事にする。切れた文は、見せず、話さず、覚えない(覚えると、次の返事もまねをして切れる)
            var cut = false;
            if (t.IsFaulted) { var whole = Talk.Whole(flow.text); if (whole != "") { reply = whole; cut = true; var e = t.Exception.GetBaseException(); Debug.Log($"[mascot] 返事が途中で切れた {Mind?.Key} {(e as CutException)?.why ?? e.GetType().Name} {flow.text.Length}文字のうち{whole.Length}文字"); } }
            if (talk.IsOpen) { Recall(); Mind?.Early(Persona()); }
            if (reply == null)
            {
                var e = t.Exception.GetBaseException();
                if (!(e is BrainException)) Debug.LogWarning("[mascot] AI " + e.GetType().Name + " " + e.Message);
                Debug.Log($"[mascot] AIの返事なし {Mind?.Key} {now - askedAt:0}秒 {(e is BrainException ? e.Message : "")}"); sayLook = default; Say(e is BrainException ? e.Message : "うまく返事をもらえなかったみたい。", 7); return;
            }
            if (Mind.Queues)
            {
                if (reply == "")
                {
                    Debug.Log($"[mascot] スレッドへの送信受付 {Mind.Key}");
                    Say("スレッドへの送信を受け付けたよ。", 5);
                }
                else
                {
                    Debug.Log($"[mascot] バックグラウンドのスレッドから返事 {reply.Length}文字");
                    Add(reply, signs, true);
                }
                return;
            }
            var text = Clean(reply, signs);
            // 会話の中身は記録に残さない
            Debug.Log($"[mascot] AIの返事 {Mind.Key} {now - askedAt:0.0}秒 {text.Length}文字 合図[{string.Join(" ", signs)}]");
            if (text == "") text = "うん。";
            Lines.Add(new Line { mine = true, text = asked }); Lines.Add(new Line { text = text, signs = string.Concat(signs.Select(s => $"[{s}]")) }); Remember();
            Add(text, signs, true);
            // 声には出さない
            if (cut) Say(text + "\n（ここで切れちゃった。「続けて」で続きを話すよ）", 6 + 0.17f * text.Length);
            var ask = Talk.Pick(asked, signs);
            var sign = signs.FirstOrDefault(s => Talk.Gestures.ContainsKey(s) || extras.Contains(s));
            if (ask != null) { doing = ask; doAt = now + Mathf.Clamp(0.09f * text.Length, 1.2f, 4); }
            else if (sign != null && extras.Contains(sign)) { if (state == State.Stand) DoOwn(sign); }
            else if (sign != null && !Lying && (state == State.Stand || state == State.Sit) && !(state == State.Sit && Talk.Gestures[sign] == Gesture.Banzai)) Do(Talk.Gestures[sign]);
        }
        void Say(string text, float seconds) { saying = text; sayBox = talk.Say(text); sayUntil = now + seconds; if (text == "…") mouthUntil = 0; }

        /// 撮影で試すとき用。AIの返事に合図が付いていたのと同じことをする
        public void TryAsk(string what) { doing = what; doAt = now; }
        void DoAsked()
        {
            var what = doing; doing = null; var n = Array.IndexOf(DuetScript.Names, what);
            void After(Action a) { if (state == State.Sit) { wish = a; GetUp("頼まれた"); } else a(); }
            if (n >= 0)
            {
                talk.Close();
                After(() => { if (!Propose((DuetScript.Play)n)) Say("いまは、となりに並んでいないみたい。近くに来たら遊ぼう。", 5); });
            }
            else if (what == "座る" && settings.calm) { if (state != State.Sit || Lying) After(() => { if (!VisitWindow(Seat.Edge)) SitDown(Sits[0]); }); }
            else if (what == "座る") { if (state != State.Sit || Lying) SitDown(Sits[UnityEngine.Random.Range(0, Sits.Length)]); }
            else if (what == "窓に座る")
            {
                if (state != State.Sit || seat == 0 || Lying) After(() => { if (!VisitWindow(Seat.Edge)) Say("近くに座れそうな窓がないみたい。つまんで、窓の上のふちまで運んでくれる？", 7); });
            }
            else if (what == "寝る") SitDown(UnityEngine.Random.value < 0.5f ? Seat.Curl : Seat.Flop);
            else if (what == "立つ") { if (state == State.Sit) GetUp("頼まれた"); }
            else { talk.Close(); After(() => { if (what == "スキップ") Play(Act.Skip); else if (what == SnackAsk) Play(Act.SnackSkip); else Stroll(); }); }
        }

        bool wasOpen; Queue<string> tests; float testAt = 3, keyAt = 3; Queue<string> keys;
        void TalkTick()
        {
            // 試すとき用。MASCOT_ASK に | で区切って書いた言葉を、順に送る
            if (debug && tests == null) tests = new Queue<string>((Environment.GetEnvironmentVariable("MASCOT_ASK") ?? "").Split('|').Where(s => s != ""));
            if (tests != null && tests.Count > 0 && now > testAt && !Thinking && doing == null && (state == State.Stand || state == State.Sit))
            {
                if (!talk.IsOpen) { OpenTalk(); testAt = now + 1; }
                else { Debug.Log($"[mascot] 試しに送る キーボード{talk.HasKeyboard}"); talk.Type(tests.Dequeue()); testAt = now + 9; }
            }
            // 試すとき用。MASCOT_KEYTEST に / で区切って書いた操作を、0.4秒おきに流す(open、click、field、key:文字、state、sit:番号、mind:AI、grab、crew、crew:番号、starts、start:番号、tone:声、tones、people、person:番号。ほかの字は待つだけ)
            if (debug && keys == null) keys = new Queue<string>((Environment.GetEnvironmentVariable("MASCOT_KEYTEST") ?? "").Split('/').Where(k => k != ""));
            if (keys != null && keys.Count > 0 && now > keyAt) { var k = keys.Dequeue(); keyAt = now + 0.4f; if (k == "open") OpenTalk(); else if (k == "grab") PickUp(); else if (k == "crew" || k == "starts") { menuAt = feet + new Vector2(Height * 0.2f, Height * 0.8f); items = k == "crew" ? crew = CrewPage() : starts = StartPage(); menu = true; } else if (k.StartsWith("crew:")) { crew = CrewPage(); ChooseCrew(int.Parse(k.Substring(5))); } else if (k.StartsWith("start:")) { starts = StartPage(); ChooseStart(int.Parse(k.Substring(6))); } else if (k == "openclick") { OpenTalk(); talk.Debug("click"); } else if (k == "close") talk.Close(); else if (k.StartsWith("sit:")) SitDown((Seat)int.Parse(k.Substring(4))); else if (k.StartsWith("mind:")) UseBrain(Brains.First(b => b.Key == k.Substring(5))); else if (k.StartsWith("tone:")) CharacterSettings.Edit(Path.Combine(root, "settings.json"), o => o["tts"] = k.Substring(5)); else if (k == "tones") { items = tones = TonePage(); menuAt = feet + new Vector2(Height * 0.2f, Height * 0.8f); menu = true; } else if (k == "people") { menuAt = feet + new Vector2(Height * 0.2f, Height * 0.8f); ShowPeople(); } else if (k.StartsWith("person:")) { ShowPeople(); menu = false; ChoosePerson(int.Parse(k.Substring(7))); } else talk.Debug(k); }
            // 考えている間に送られた文は、返事のあとで受け取る
            var s = Thinking ? null : talk.Take(); if (s != null) Send(s);
            if (Thinking && !asking.IsCompleted) Flowing();
            if (Thinking && asking.IsCompleted) Answer();
            SpeechTick(); OutsideTick();
            if (Dueting && saying != "" && !Thinking) Say("", 0);
            var open = talk.IsOpen;
            // 閉じても、話している途中なら最後まで話す
            if (wasOpen && !open && !Thinking && !Voicing) sayUntil = Mathf.Min(sayUntil, now + 3);
            wasOpen = open;
            // 入力欄が開いている間は、返事を消さずに置いておく
            if (saying != "" && !Thinking && now > sayUntil && !open) Say("", 0);
            if (doing != null && now > doAt) DoAsked();
            if (Talking) { nextStroll = Mathf.Max(nextStroll, now + 3); nextFidget = Mathf.Max(nextFidget, now + 12); sitUntil = Mathf.Max(sitUntil, now + 3); }
            if (Thinking && !flow.begun && !Lying && !Gesturing && playingClip == null && (state == State.Stand || state == State.Sit))
            {
                // 首をかしげて考える
                var k = Pose.Ease((now - askedAt) / 0.5f);
                target[HumanBodyBones.Neck] *= Pose.Z(5 * k); target[HumanBodyBones.Head] *= Pose.Z(7 * k + 1.5f * Mathf.Sin(now * 1.6f)) * Pose.X(-5 * k);
            }
        }
        // 表情は話し終わって少ししたら戻す。ふきだしは入力欄が開いている間ずっと残るので、ふきだしには合わせない
        // (笑顔などは口も開いた顔なので、残すと口が開いたままに見える)
        const float LookFade = 0.7f;
        float SayLookWeight => sayLook.weight * Pose.Ease((lookUntil - now) / LookFade);
        bool Speaking => now < lookUntil && (state == State.Stand || state == State.Sit || state == State.Walk && Hearing) && asleep < 0.5f;
        float SayMouth => !VoiceIdle ? VoiceMouth : Hearing ? HeardMouth : now < mouthUntil ? Mathf.Max(0, 0.28f + 0.3f * Mathf.Sin(now * 17) + 0.12f * Mathf.Sin(now * 7.3f)) : 0;

        float headTop = -1;
        /// 入力欄は頭のすぐ上、ふきだしはその上。上に入らなければ、広い方の横に置く
        void PlaceTalk()
        {
            var open = talk.IsOpen;
            if (!open && saying == "") { headTop = -1; return; }
            var b = BodyAt(feet); var a = Area(); const float gap = 10; var ask = open ? new Vector2(Talk.AskSize.x, talk.AskHeight) : Vector2.zero; var say = saying == "" ? Vector2.zero : sayBox;
            var between = open && saying != "" ? gap : 0; var tall = ask.y + between + say.y; var wide = Mathf.Max(ask.x, say.x);
            // 座ったら、頭の高さに合わせて下げる
            var top = Lying ? b.yMax : Mathf.Min(b.yMax, feet.y + (shown.Joint(Size, HumanBodyBones.Head).at.y + 0.17f * Size.height) * Scale);
            headTop = headTop < 0 ? top - feet.y : Mathf.Lerp(headTop, top - feet.y, 1 - Mathf.Exp(-Time.deltaTime / 0.15f)); top = feet.y + headTop;
            float cx = b.center.x, y = top + gap;
            // となりの子の頭にかからない高さまで上げる
            foreach (var o in neighbors.Around) if (Mathf.Abs(o.center.x - cx) < (wide + o.width) / 2 && o.yMax > b.yMin + b.height * 0.5f && o.yMin < y) y = Mathf.Max(y, Mathf.Min(o.yMax, b.yMax + Height * 0.6f) + gap);
            if (y + tall > a.yMax)
            {
                y = Mathf.Max(a.yMin, Mathf.Min(top, a.yMax) - tall);
                cx = a.xMax - b.xMax > b.xMin - a.xMin ? b.xMax + gap + wide / 2 : b.xMin - gap - wide / 2;
            }
            float X(float w) => Mathf.Clamp(cx - w / 2, a.xMin + 4, Mathf.Max(a.xMin + 4, a.xMax - w - 4));
            talk.Place(new Vector2(X(ask.x), y), new Vector2(X(say.x), y + ask.y + between));
        }
    }
}
