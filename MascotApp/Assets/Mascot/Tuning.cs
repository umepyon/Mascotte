using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mascot
{
    /// 設定の画面。JSON を開かなくても、ほとんどのことをここから変えられる。
    /// 右クリックの「設定」で、マスコットとは別のプロセスとして開く(-settings 子の名前)。
    /// 書きかえるのは JSON の1項目ずつ。出ている子は、ファイルが変わったのに気づいて、自分で取り入れる(Tune.cs)
    public class Tuning : MonoBehaviour
    {
        const string Common = "*", Minds = "?"; public const string Voices = "!";
        string root, data, page; VisualElement window, side, pane; Label saved; PanelSettings panel; float savedUntil, lookAt; UnityEngine.TextCore.Text.FontAsset font;
        readonly Dictionary<object, (float at, Action save)> later = new Dictionary<object, (float, Action)>();
        DateTime seen; Action tick; Voice voice; Fetch fetch; readonly System.Collections.Concurrent.ConcurrentQueue<Action> back = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        static string NoteFile => Path.Combine(Path.GetTempPath(), "mascotte_settings"); string me;

        public static bool Wanted(out string who)
        {
            var a = Environment.GetCommandLineArgs(); var i = Array.IndexOf(a, "-settings"); who = i > 0 && i + 1 < a.Length ? a[i + 1] : "";
            return i > 0;
        }
        public void Begin(string who)
        {
            root = CharacterSettings.FindRoot(); data = Application.persistentDataPath; Crew.Look(root);
            Application.targetFrameRate = 60; me = Guid.NewGuid().ToString("N"); File.WriteAllText(NoteFile, me);
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.97f, 0.945f, 0.918f, 1); cam.cullingMask = 0;
            panel = ScriptableObject.CreateInstance<PanelSettings>(); panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("Tuning"); panel.scaleMode = PanelScaleMode.ConstantPixelSize; Fit(); Screen.SetResolution((int)(980 * panel.scale), (int)(740 * panel.scale), FullScreenMode.Windowed);
            var doc = gameObject.AddComponent<UIDocument>(); doc.panelSettings = panel;
            // 日本語の文字は、パソコンに入っているものを使う
            foreach (var (family, style) in new[] { ("Hiragino Sans", "W4"), ("Hiragino Sans", "W3"), ("Yu Gothic UI", "Regular"), ("Meiryo UI", "Regular") }) if (font == null) font = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(family, style, 48);
            if (font != null) font.isMultiAtlasTexturesEnabled = true; Debug.Log("[settings] 文字 " + (font == null ? "なし" : font.faceInfo.familyName));
            var top = doc.rootVisualElement; top.style.flexGrow = 1;
            // 選ぶ欄を開いたときの一覧は、画面のいちばん外側に出るので、そこにも見た目を付ける
            foreach (var v in new[] { top, top.panel.visualTree }) { v.styleSheets.Add(Resources.Load<StyleSheet>("TuningLook")); v.style.unityFontDefinition = FontDefinition.FromSDFFont(font); }
            window = Box(top, "window"); side = Box(window, "side"); pane = Box(window, "page");
            saved = new Label("保存したよ"); saved.AddToClassList("saved"); saved.style.display = DisplayStyle.None; window.Add(saved);
            Show(Whole(who) || Crew.All.Contains(who) ? who : Crew.All[0]);
            Debug.Log("[settings] 開いた " + page);
        }
        void Fit()
        {
#if UNITY_STANDALONE_WIN
            var s = 1.15f * Win.Scale;
#else
            var s = Screen.dpi > 150 ? 2.3f : 1.15f;
#endif
            if (panel.scale != s) panel.scale = s; }

        void Update()
        {
            while (back.TryDequeue(out var a)) a();
            foreach (var k in later.Where(l => Time.unscaledTime > l.Value.at).Select(l => l.Key).ToArray()) Flush(k);
            if (savedUntil > 0 && Time.unscaledTime > savedUntil) { savedUntil = 0; saved.style.display = DisplayStyle.None; }
            Application.targetFrameRate = Application.isFocused ? 60 : 10;
            if (Time.unscaledTime < lookAt) return;
            lookAt = Time.unscaledTime + 1; Fit();
            // もう1つ開かれたら、新しい方にゆずる
            try { if (File.ReadAllText(NoteFile) != me) { Application.Quit(); return; } } catch (IOException) { }
            tick?.Invoke();
            // 右クリックのメニューで変えられたら、書いている途中でなければ、見え方をそろえる
            if (later.Count == 0 && Stamp() > seen && !Typing) Show(page);
        }
        bool Typing => window.focusController?.focusedElement is TextField || window.focusController?.focusedElement is TextElement;
        DateTime Stamp() => new[] { FileOf(page), Path.Combine(root, "settings.json") }.Select(File.GetLastWriteTimeUtc).Max();
        void OnApplicationQuit()
        {
            foreach (var f in new Action[] { FlushAll, () => fetch?.Leave(), Drop }) try { f(); } catch (Exception e) { Debug.LogException(e); }
#if UNITY_STANDALONE_WIN
            Win.End();
#endif
        }
        /// 話す人を聞くために動かした声の仕組みを止める。出ている子が使っているものは、止めずに任せる
        void Drop()
        {
            if (voice != null && (CommonTts != voice.Key || !Crew.All.Except(Crew.Missing()).Any())) voice.Kill();
            voice = null;
        }

        // ── 書きかえる ──
        string CommonTts => CharacterSettings.CommonVoice(Read(FileOf(Common)));
        static bool Whole(string p) => p == Common || p == Minds || p == Voices;
        string FileOf(string who) => Whole(who) ? Path.Combine(root, "settings.json") : Path.Combine(root, "Characters", who, "character.json");
        JObject Read(string file) { try { return JObject.Parse(File.ReadAllText(file)); } catch (Exception e) { Debug.LogWarning("[settings] 読めない " + e.Message); return new JObject(); } }
        void Put(string file, Action<JObject> change)
        {
            try { CharacterSettings.Edit(file, change); seen = Stamp(); Note("保存したよ"); }
            catch (Exception e) { Debug.LogWarning("[settings] " + e.Message); Note("保存できなかったみたい。もう一度やってみてね"); }
        }
        void Note(string s) { saved.text = s; saved.style.display = DisplayStyle.Flex; saved.BringToFront(); savedUntil = Time.unscaledTime + 2.2f; }
        /// 書いている間は待って、手が止まったら保存する
        void Later(object who, Action save) => later[who] = (Time.unscaledTime + 0.8f, save);
        void Flush(object k) { if (later.Remove(k, out var l)) l.save(); }
        void FlushAll() { foreach (var k in later.Keys.ToArray()) Flush(k); }

        // ── 部品 ──
        static VisualElement Box(VisualElement to, params string[] looks) { var v = new VisualElement(); foreach (var l in looks) v.AddToClassList(l); to.Add(v); return v; }
        static Label Text(VisualElement to, string s, string look = null) { var l = new Label(s); if (look != null) l.AddToClassList(look); to.Add(l); return l; }
        static VisualElement Card(VisualElement to, string title, string note = null) { var c = Box(to, "card"); Text(c, title, "card-title"); if (note != null) Text(c, note, "note"); return c; }
        static VisualElement Row(VisualElement to, string name, VisualElement body) { var r = Box(to, "row"); Text(r, name, "row-name"); body.AddToClassList("row-body"); r.Add(body); return r; }
        static Button Press(VisualElement to, string s, Action a, bool main = false) { var b = new Button(a) { text = s }; b.AddToClassList("btn"); if (main) b.AddToClassList("main"); to.Add(b); return b; }
        TextField Write(VisualElement to, string name, string value, Action<string> save, bool lines = false)
        {
            var t = new TextField { value = value, multiline = lines };
            if (lines) { t.AddToClassList("lines"); t.style.minHeight = 34; }
            t.RegisterValueChangedCallback(e => { if (e.target == t) Later(t, () => save(t.value)); });
            t.RegisterCallback<FocusOutEvent>(_ => Flush(t));
            if (name == null) to.Add(t); else Row(to, name, t);
            return t;
        }
        static string[] Lines(string s) => s.Split('\n').Select(l => l.Trim()).Where(l => l != "").ToArray();
        static Toggle Check(VisualElement to, string s, bool on, Action<bool> save) { var t = new Toggle { text = s, value = on }; t.RegisterValueChangedCallback(e => save(e.newValue)); to.Add(t); return t; }
        static DropdownField Pick(VisualElement to, string name, List<(string key, string name)> list, string now, Action<string> save)
        {
            // 同じ名前があっても選び分けられるように、何番目かで見る
            var names = new List<string>(); foreach (var l in list) { var n = l.name.Replace("/", "／"); while (names.Contains(n)) n += "　"; names.Add(n); }
            var d = new DropdownField(names, Mathf.Max(-1, list.FindIndex(l => l.key == now))); d.RegisterValueChangedCallback(e => { if (d.index >= 0) save(list[d.index].key); });
            Row(to, name, d); return d;
        }
        void Slide(VisualElement to, string name, float lo, float hi, float value, Func<float, string> tell, Action<float> save)
        {
            var b = new VisualElement(); b.style.flexDirection = FlexDirection.Row; b.style.alignItems = Align.Center; var s = new Slider(lo, hi) { value = value }; s.style.flexGrow = 1; b.Add(s); var l = Text(b, tell(value)); l.style.width = 110; l.style.marginLeft = 14;
            s.RegisterValueChangedCallback(e => { l.text = tell(e.newValue); Later(s, () => save(s.value)); }); Row(to, name, b);
        }

        // ── 画面 ──
        void Show(string to)
        {
            FlushAll(); tick = null; if (to != page) { Drop(); }
            var same = to == page; var at = same ? pane.Q<ScrollView>()?.scrollOffset ?? Vector2.zero : Vector2.zero;
            Crew.Look(root); if (!Whole(to) && !Crew.All.Contains(to)) to = Crew.All[0];
            page = to; seen = Stamp(); side.Clear(); pane.Clear();
            void Tab(string key, string name) { var b = new Button(() => Show(key)) { text = name }; b.AddToClassList("tab"); if (key == page) b.AddToClassList("tab-on"); side.Add(b); }
            Text(side, "みんな", "side-title"); foreach (var w in Crew.All) Tab(w, Crew.NameOf(w));
            var add = new Button(AddOne) { text = "＋ 新しい子" }; add.AddToClassList("tab"); side.Add(add);
            Text(side, "全体", "side-title"); Tab(Common, "あなたのこと"); Tab(Minds, "AIのつなぎ方"); Tab(Voices, "声のつなぎ方");
            var s = new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden, mouseWheelScrollSize = 60 }; s.style.flexGrow = 1; pane.Add(s);
            if (page == Common) CommonPage(s); else if (page == Minds) MindsPage(s); else if (page == Voices) VoicesPage(s); else OnePage(s, page);
            if (same) s.schedule.Execute(() => s.scrollOffset = at).ExecuteLater(30);
        }

        void OnePage(VisualElement s, string who)
        {
            var file = FileOf(who); var j = Read(file); var plain = new CharacterSettings(); var name = (string)j["name"] ?? who;
            void Set(string key, JToken v) => Put(file, o => o[key] = v);
            string[] Many(string key, string[] none) => j[key] is JArray a ? a.Select(v => (string)v).ToArray() : none;
            var title0 = Text(s, name, "title"); var call = Box(s, "wrap"); bool? was = null; Button come = null;
            tick = () => { var coming = Crew.Coming(who); come.SetEnabled(!coming); var here = !Crew.Missing().Contains(who); come.text = coming ? "呼んでいるよ…" : here ? "帰ってもらう" : "いま呼ぶ"; was = here; };
            come = Press(call, "", () => { if (was == true) Crew.SendHome(who); else Crew.Call(who); }, true); tick();
            Toggle start = null; start = Check(call, "アプリを開いたときに出る", Crew.Starts().Contains(who), on => { if (!Crew.FlipStart(who)) { start.SetValueWithoutNotify(true); Note("1人は出るようにしておいてね"); } else { seen = Stamp(); Note("保存したよ"); } });

            var c = Card(s, "基本");
            Write(c, "名前", name, v => { if (v.Trim() != "") { Set("name", v.Trim()); title0.text = v.Trim(); foreach (var b in side.Query<Button>().ToList()) if (b.ClassListContains("tab-on")) b.text = v.Trim(); } });
            Write(c, "ほかの呼び方", string.Join("、", Many("callNames", new string[0])), v => Set("callNames", new JArray(v.Split('、', ',', '，').Select(n => n.Trim()).Where(n => n != ""))));
            Text(c, "声で話しかけるときに聞き取りやすくなるよ。「、」で区切ってね。ひらがなも入れてね", "note");
            Slide(c, "大きさ", Actor.MinSize, Actor.MaxSize, (float?)j["size"] ?? plain.size, v => Mathf.Round(v) + "", v => Set("size", Mathf.Round(v)));
            var m = new VisualElement(); m.AddToClassList("wrap"); Text(m, Path.GetFileName((string)j["model"] ?? "")).style.marginRight = 12; Press(m, "変える…", () => ChooseFile("3Dモデル（VRM）を選んでね", ".vrm", f => ChangeModel(who, f))); Row(c, "3Dモデル", m);

            c = Card(s, "性格と話し方", "1行に1つずつ書いてね。どんな子か、自分を何と呼ぶか、どんな話し方か、だれと仲よしか、など");
            Write(c, null, string.Join("\n", Many("persona", new string[0])), v => Set("persona", new JArray(Lines(v))), true).AddToClassList("tall");

            c = Card(s, "決まったセリフ");
            Text(c, "持ち上げたとき（1行に1つ。どれか1つを言うよ。空にすると黙っているよ）", "note"); Write(c, null, string.Join("\n", Many("grabbed", plain.grabbed)), v => Set("grabbed", new JArray(Lines(v))), true);
            Text(c, "2人遊びの「けんか」のとき", "note"); var q = Many("quarrel", plain.quarrel).Concat(plain.quarrel.Skip(Many("quarrel", plain.quarrel).Length)).Take(4).ToArray(); var title = new[] { "言い分 1", "言い分 2", "そっぽを向く", "あやまる" };
            for (var i = 0; i < 4; i++) { var k = i; Write(c, title[i], q[i], v => { q[k] = v.Trim(); Set("quarrel", new JArray(q)); }); }

            c = Card(s, "AI"); var ais = Brain.All(root, data);
            Pick(c, "話すAI", ais.Select(b => (b.Key, b.name)).Prepend(("", "みんなと同じ（" + (ais.FirstOrDefault(b => b.Key == (string)Read(FileOf(Common))["ai"])?.name ?? "なし") + "）")).ToList(), (string)j["ai"] ?? "", v => { Set("ai", v); Show(page); });
            var ai = ais.FirstOrDefault(b => b.Key == ((string)j["ai"] is string a && a != "" ? a : (string)Read(FileOf(Common))["ai"])); if (ai != null) MindHint(c, ai);
            VoiceCard(s, who, j, Set);

            c = Card(s, "動き");
            var sits = Many("sits", plain.sits).ToList(); var sitBox = new VisualElement(); sitBox.AddToClassList("wrap"); Row(c, "床の座り方", sitBox);
            foreach (var (key, label) in Actor.SitNames) { Toggle t = null; t = Check(sitBox, label, sits.Contains(key), on => { if (on) sits.Add(key); else if (sits.Count > 1) sits.Remove(key); else { t.SetValueWithoutNotify(true); Note("1つは選んでおいてね"); return; } Set("sits", new JArray(Actor.SitNames.Select(w => w.key).Where(sits.Contains))); }); }
            Pick(c, "スキップの腕", new List<(string, string)> { ("swing", "前後にふる"), ("up", "ひじを曲げて横に上げる") }, (string)j["skipArms"] ?? "swing", v => Set("skipArms", v));
            Pick(c, "食べる動き", new List<(string, string)> { ("", "なし"), ("squid", "イカ焼きを食べる"), ("juice", "赤いジュースを飲む"), ("niboshi", "煮干しを食べる") }, (string)j["snack"] ?? "", v => Set("snack", v));
            Text(c, "選ぶと、その動きが「しぐさ」に増えて、ときどき自分からもするよ。イカ焼きは、持ってスキップもするよ。会話に出てくる好物は、ここではなく「性格と話し方」に書いてね", "note");
            Check(c, "落ち着いた子（自分からは、散歩と、窓に腰かけるのと、小さなしぐさだけ）", (bool?)j["calm"] ?? false, on => Set("calm", on));
            float Mid(string key) => j[key] is JArray r && r.Count > 1 ? ((float)r[0] + (float)r[1]) / 2 : 2;
            void Every(string label, string key) => Slide(c, label, 0.5f, 30, Mid(key), v => $"{v:0.#}分くらい", v => Set(key, new JArray(Math.Round(v * 0.5, 1), Math.Round(v * 1.5, 1))));
            Every("次に動くまで", "strollMinutes"); Every("座っている時間", "sitMinutes");

            c = Card(s, "この子をしまう", "フォルダごと「しまった子」に移すよ。消えないから、「Characters」に戻せばまた出せるよ");
            var sure = false; Button away = null; away = Press(c, name + "をしまう…", () => { if (Crew.All.Count < 2) { Note("最後の1人は、しまえないよ"); return; } if (!sure) { sure = true; away.text = "本当にしまう（もう一度押してね）"; away.schedule.Execute(() => { sure = false; away.text = name + "をしまう…"; }).ExecuteLater(5000); return; } PutAway(who); });
        }

        void VoiceCard(VisualElement s, string who, JObject j, Action<string, JToken> set)
        {
            var c = Card(s, "声"); var on = (bool?)j["speak"] ?? true; var tts = CommonTts; var by = j["speakers"] as JObject ?? new JObject(); var now = (string)by[tts] ?? "";
            Check(c, "声を出して話す", on, v => set("speak", v));
            void Who(string v) => Put(FileOf(who), o => { if (!(o["speakers"] is JObject p)) o["speakers"] = p = new JObject(); p[tts] = v; });
            var engineName = Voice.List(root).FirstOrDefault(v => v.key == tts).name ?? tts; if (Voice.Data(root, data, tts) is Fetch lack && !lack.Have) { Text(c, engineName + "の声のデータが、まだ入っていないよ", "note"); Press(c, "声のつなぎ方を開く", () => Show(Voices)); }
            else Text(c, $"いまは{engineName}で話すよ。変えるときは「声のつなぎ方」でね", "note");
            var v0 = Voice.Load(root, data, tts, Path.Combine(root, "Characters", who, Path.GetFileName((string)j["voice"] ?? "voice.gguf")), now); var engine = (string)Read(Path.Combine(root, "TTS", tts + ".json"))["kind"] == "voicevox";
            if (!engine)
            {
                var mine = File.Exists(Path.Combine(root, "Characters", who, Path.GetFileName((string)j["voice"] ?? "voice.gguf")));
                var list = Voice.OwnVoices(data).Select(n => (n, n)).Prepend(("", mine ? "この子の声" : "まだ声がないよ")).ToList();
                Pick(c, "話す人", list, now, Who); Press(c, "声のファイルを足す…", () => ChooseFile("irodori-cpuの声のファイル（gguf）を選んでね", ".gguf", f => { var d = Path.Combine(data, "voices"); Directory.CreateDirectory(d); var to = Path.Combine(d, Path.GetFileName(f)); if (File.Exists(to)) { Note("同じ名前の声が、もう入っているよ"); return; } File.Copy(f, to); Who(Path.GetFileNameWithoutExtension(f).Normalize()); Show(page); }));
            }
            else if (v0 == null) Text(c, Voice.Missing(root, tts), "note");
            else if (voice?.People != null) { var list = voice.People.SelectMany(p => p.styles.Count < 2 ? new[] { (p.name, p.name) } : p.styles.Select((t, i) => (i == 0 ? p.name : p.name + "/" + t.name, $"{p.name}（{t.name}）"))).ToList(); Pick(c, "話す人", list, now == "" ? voice.speaker : now, Who); }
            else
            {
                Row(c, "話す人", new Label(v0.speaker)); Button b = null; b = Press(c, "話す人の一覧を開く", () =>
                {
                    voice ??= v0; voice.Warm(); b.text = "聞いているよ…（はじめは少しかかるよ）"; b.SetEnabled(false); var before = tick; tick = () => { before?.Invoke(); if (voice?.People != null) Show(page); };
                });
            }
        }

        void CommonPage(VisualElement s)
        {
            var file = FileOf(Common); var j = Read(file); Text(s, "あなたのこと", "title"); var c = Card(s, "呼び名");
            Write(c, "何と呼ばれたい？", (string)j["you"] ?? "", v => Put(file, o => o["you"] = v.Trim()));
            c = Card(s, "いつものAI", "「みんなと同じ」を選んでいる子が使うAIだよ");
            Pick(c, "AI", Brain.All(root, data).Select(b => (b.Key, b.name)).ToList(), (string)j["ai"] ?? "", v => Put(file, o => o["ai"] = v));
            c = Card(s, "動きの重さ", "動きがカクカクしたり、パソコンが熱くなったりするときに入れてね"); Check(c, "軽い動きにする（古いパソコン向け）", (bool?)j["light"] ?? false, on => Put(file, o => o["light"] = on));
            c = Card(s, "アプリを開いたときに出る子");
            foreach (var w in Crew.All) { Toggle t = null; t = Check(c, Crew.NameOf(w), Crew.Starts().Contains(w), on => { if (!Crew.FlipStart(w)) { t.SetValueWithoutNotify(true); Note("1人は出るようにしておいてね"); } else { seen = Stamp(); Note("保存したよ"); } }); }
        }

        // ── AI ──
        /// 声の仕組みは、みんなで1つ。だれの声で話すかは、その子のページで選ぶ
        void VoicesPage(VisualElement s)
        {
            Text(s, "声のつなぎ方", "title"); Text(s, "ここで選んだ仕組みを、みんなが使うよ。だれの声で話すかは、その子のページで選んでね", "note"); var all = Voice.List(root);
            Pick(Card(s, "みんなの声"), "声の仕組み", all, CommonTts, v => { Drop(); Put(FileOf(Common), o => o["tts"] = v); });
            foreach (var (tts, name) in all)
            {
                var c = Card(s, name); var engine = (string)Read(Path.Combine(root, "TTS", tts + ".json"))["kind"] == "voicevox"; var get = Voice.Data(root, data, tts);
                if (engine ? Voice.Load(root, data, tts, "") != null : get != null && get.Have) Text(c, "使えるよ", "good");
                else if (get == null) Text(c, Voice.Missing(root, tts), "note");
                else Download(c, get);
            }
        }
        void Download(VisualElement c, Fetch get)
        {
            if (fetch != null && fetch.Mine && fetch.To == get.To) get = fetch; fetch = get;
            var b = Press(c, "", null, true); var l = Text(c, "", "note");
            void Tell() { b.text = get.Mine ? "いったんやめる" : get.Percent > 0 ? "続きをダウンロードする" : $"声のデータ（{get.Size}）をダウンロードする"; l.text = get.Error ?? (get.Checking ? "ダウンロードが終わったよ。正しいか確かめているよ" : get.Busy ? $"ダウンロードしているよ… {get.Far}（この窓を閉じると止まるよ。次は続きからできるよ）" : "この声を使うには、最初に一度だけデータをダウンロードするよ"); }
            b.clicked += () => { if (get.Mine) get.Stop(); else if (!get.Busy) get.Start(); Tell(); }; Tell(); var before = tick; tick = () => { before?.Invoke(); if (get.Have) Show(page); else Tell(); };
        }

        void MindsPage(VisualElement s)
        {
            Text(s, "AIのつなぎ方", "title"); Text(s, "使いたいものだけ用意すれば大丈夫。どの子がどのAIを使うかは、その子のページで選んでね", "note");
            foreach (var b in Brain.All(root, data))
            {
                var c = Card(s, b.name); MindUsers(c, b); MindState(c, b); var f = b.File; if (f == null || b.kind != "openai" && !b.args.Any(a => a.Contains("{model}"))) continue;
                TextField t = null; t = Write(c, "モデルの名前", b.model, v => Put(f, o => o["model"] = v.Trim())); if (b.kind != "openai") { Text(c, "空のままなら、おまかせになるよ", "note"); continue; }
                if (b.keyEnv != "") continue;
                Button look = null; look = Press(c, "入っているモデルから選ぶ", () => { look.SetEnabled(false); Task.Run(() => { List<string> got = null; var why = b.name + "が動いていないみたい"; try { got = b.Models(); } catch (BrainException e) { why = e.Message; } catch (Exception) { } back.Enqueue(() => { look.SetEnabled(true); if (got == null || got.Count == 0) { Note(why); return; } look.RemoveFromHierarchy(); Pick(c, "入っているモデル", got.Select(g => (g, g)).ToList(), t.value, v => t.value = v); }); }); });
            }
        }
        string MindOf(string who) => (string)Read(FileOf(who))["ai"] is string own && own != "" ? own : (string)Read(FileOf(Common))["ai"] ?? "";
        /// このAIで話している子。モデルを選んだだけでは話すAIは変わらないので、ここで気づけて、その場で切り替えられるようにする
        void MindUsers(VisualElement c, Brain b)
        {
            var on = Crew.All.Where(w => MindOf(w) == b.Key).ToList(); var all = on.Count == Crew.All.Count;
            Text(c, all ? "いま、みんながこのAIで話しているよ" : on.Count > 0 ? "いま、このAIで話す子：" + string.Join("、", on.Select(Crew.NameOf)) : "いまは、だれもこのAIを使っていないよ", on.Count > 0 ? "good" : "note"); if (all) return;
            Press(c, "みんな、このAIで話す", () =>
            {
                FlushAll(); foreach (var w in Crew.All) if (((string)Read(FileOf(w))["ai"] ?? "") != "") Put(FileOf(w), o => o["ai"] = "");
                Put(FileOf(Common), o => o["ai"] = b.Key); var at = pane.Q<ScrollView>().scrollOffset; Show(page); var v = pane.Q<ScrollView>(); v.schedule.Execute(() => v.scrollOffset = at).StartingIn(50); Note("みんな、" + b.name + "で話すよ");
            });
        }
        /// 子のページでは、選んだAIが使えるかだけを見せる。鍵、合言葉、登録は「AIのつなぎ方」の1か所で済ませる
        void MindHint(VisualElement c, Brain b)
        {
            if (b.hint != "") Text(c, b.hint, "note");
            if (b.kind != "command" && b.keyEnv == "") { Text(c, "使うときは、先にそのアプリを動かしておいてね", "note"); return; }
            if (b.keyEnv != "" ? Secrets.Get(b.keyEnv) != "" : b.Found && !b.NeedsSetup) { Text(c, "使えるよ", "good"); return; }
            Text(c, "このAIは、まだ準備ができていないよ", "note"); Press(c, "AIのつなぎ方を開く", () => Show(Minds));
        }
        /// 使える状態か。鍵や登録がいるなら、ここで済ませる
        void MindState(VisualElement c, Brain b)
        {
            if (b.hint != "") Text(c, b.hint, "note");
            if (b.keyEnv != "" && b.keyForm != "")
            {
                if (Secrets.Get(b.keyEnv) != "") { Text(c, "鍵はしまってあるよ", "good"); return; }
                Text(c, "使うには鍵（APIキー）がいるよ。鍵のページで作って、ここに貼り付けてね。鍵は" + Secrets.Place + "にしまうよ", "note"); var t = new TextField { isPasswordField = true }; Row(c, "鍵", t);
                var r = Box(c, "wrap"); if (b.keyPage.StartsWith("https://")) Press(r, "鍵のページを開く", () => Application.OpenURL(b.keyPage));
                Press(r, "しまう", () => { var k = t.value.Trim(); if (!System.Text.RegularExpressions.Regex.IsMatch(k, b.keyForm)) { Note("鍵の形がちがうみたい"); return; } t.value = ""; if (Secrets.Put(b.keyEnv, k)) { Show(page); Note("鍵をしまったよ"); } else Note("鍵をしまえなかったみたい"); }, true);
            }
            else if (b.NeedsSetup) { Text(c, "はじめに登録がいるよ", "note"); Press(c, "登録の画面を開く", () => b.OpenSetup(), true); }
            else if (b.kind == "command")
            {
                Text(c, b.Found ? b.install != "" ? "CLI版が入っているよ" : "使えるよ" : b.Lack, b.Found ? "good" : "note");
                if (!b.Found && b.install.StartsWith("https://")) Press(c, "入れ方のページを開く", () => Application.OpenURL(b.install));
            }
            else Text(c, b.url.Contains("127.0.0.1") ? "このパソコンの中だけで動くAIだよ。先にそのアプリを動かしておいてね" : b.url, "note");
            if (b.token == "") return;
            var saved = Secrets.Get(b.token) != ""; if (saved) Text(c, "合言葉はしまってあるよ", "good");
            Text(c, saved ? "作り直したときは、新しい合言葉をここに貼り付けてね" : "アプリが合言葉（APIトークン）を求める設定のときだけ、ここに貼り付けてね。" + Secrets.Place + "にしまうよ", "note");
            var word = new TextField { isPasswordField = true }; Row(c, "合言葉", word);
            Press(c, "しまう", () => { var k = word.value.Trim(); if (k == "") return; word.value = ""; if (Secrets.Put(b.token, k)) { Show(page); Note("合言葉をしまったよ"); } else Note("しまえなかったみたい。コピーし直してみてね"); });
        }

        // ── 子を足す、変える、しまう ──
        /// ファイルを選ぶ窓。選んだものの種類は、選んだあとに見る
        void ChooseFile(string ask, string kind, Action<string> then)
        {
#if UNITY_STANDALONE_OSX
            Task.Run(() =>
            {
                var i = new System.Diagnostics.ProcessStartInfo("/usr/bin/osascript") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
                foreach (var a in new[] { "-e", "activate", "-e", $"POSIX path of (choose file with prompt \"{ask}\")" }) i.ArgumentList.Add(a);
                using var p = System.Diagnostics.Process.Start(i); var f = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit();
                // 外付けのディスクなどは、macOSが許可を聞くことがある。画面が固まらないように、ここで一度さわって待つ
                try { if (f != "") using (File.OpenRead(f)) { } } catch (Exception e) { Debug.LogWarning("[settings] " + e.Message); f = ""; back.Enqueue(() => Note("そのファイルは開けなかったよ")); }
                back.Enqueue(() => { if (f == "") return; if (!f.EndsWith(kind, StringComparison.OrdinalIgnoreCase)) { Note($"「{kind}」のファイルを選んでね"); return; } try { then(f); } catch (Exception e) { Debug.LogException(e); Note("うまくいかなかったみたい"); } });
            });
#elif UNITY_STANDALONE_WIN
            var f = WinFile.Choose(ask, kind); if (f == "") return;
            try { then(f); } catch (Exception e) { Debug.LogException(e); Note("うまくいかなかったみたい"); }
#endif
        }
        void AddOne() => ChooseFile("新しい子の3Dモデル（VRM）を選んでね", ".vrm", Add);
        public void Add(string vrm)
        {
            if (!VrmName(vrm, out var name)) { Note("このVRMは読めないみたい"); return; }
            // フォルダの名前は半角にしておく。同じものがあれば番号を付ける
            var id = new string(Path.GetFileNameWithoutExtension(vrm).ToLowerInvariant().Where(ch => ch < 128 && char.IsLetterOrDigit(ch)).Take(24).ToArray()); if (id == "") id = "chara";
            var to = id; for (var n = 2; Directory.Exists(Path.Combine(root, "Characters", to)); n++) to = id + n;
            var d = Path.Combine(root, "Characters", to); Directory.CreateDirectory(d); File.Copy(vrm, Path.Combine(d, "model.vrm"));
            if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(vrm);
            File.WriteAllText(Path.Combine(d, "character.json"), new JObject { ["name"] = name, ["callNames"] = new JArray(), ["model"] = "model.vrm", ["size"] = 380, ["persona"] = new JArray("明るくて親切。", "くだけた、やさしい話し方。") } + "\n");
            Put(FileOf(Common), o => { if (!(o["characters"] is JArray a)) o["characters"] = a = new JArray(Crew.All.Where(w => w != to)); a.Add(to); });
            Debug.Log("[settings] 足した " + to); Show(to); Note(name + "が仲間になったよ");
        }
        void ChangeModel(string who, string vrm)
        {
            if (!VrmName(vrm, out _)) { Note("このVRMは読めないみたい"); return; }
            // 前のモデルは消さずに残す
            var d = Path.Combine(root, "Characters", who); var name = Path.GetFileName(vrm); var to = Path.Combine(d, name);
            if (Path.GetFullPath(vrm) != Path.GetFullPath(to)) { for (var n = 2; File.Exists(to); n++) to = Path.Combine(d, $"{Path.GetFileNameWithoutExtension(vrm)}_{n}.vrm"); File.Copy(vrm, to); }
            Put(FileOf(who), o => o["model"] = Path.GetFileName(to)); Show(page);
        }
        void PutAway(string who)
        {
            Crew.SendHome(who); var d = Path.Combine(root, "しまった子"); Directory.CreateDirectory(d); var to = Path.Combine(d, who); for (var n = 2; Directory.Exists(to); n++) to = Path.Combine(d, who + "_" + n);
            later.Clear(); var name = Crew.NameOf(who); Directory.Move(Path.Combine(root, "Characters", who), to);
            page = Common; Put(FileOf(Common), o => { foreach (var k in new[] { "characters", "start" }) if (o[k] is JArray a) o[k] = new JArray(a.Where(v => (string)v != who)); }); Crew.Look(root); Show(Crew.All[0]); Note(name + "をしまったよ");
        }
        /// VRMの中に書いてある名前。VRMでなければ false
        public static bool VrmName(string file, out string name)
        {
            name = "";
            try
            {
                using var b = new BinaryReader(File.OpenRead(file)); if (b.ReadUInt32() != 0x46546C67) return false; b.ReadUInt32(); b.ReadUInt32(); var n = b.ReadInt32(); b.ReadUInt32();
                var e = JObject.Parse(Encoding.UTF8.GetString(b.ReadBytes(n)))["extensions"]; if (e?["VRMC_vrm"] is JObject v1) { name = (string)v1["meta"]?["name"] ?? ""; return true; }
                if (e?["VRM"] is JObject v0) { name = (string)v0["meta"]?["title"] ?? ""; return true; } return false;
            }
            catch (Exception) { return false; }
        }
        /// 試すとき用。画面を順に開いて、写真を撮る(MASCOT_TUNE=保存先)
        public System.Collections.IEnumerator Try(string folder)
        {
            Directory.CreateDirectory(folder); var n = 0;
            System.Collections.IEnumerator Snap(string s) { yield return new WaitForSecondsRealtime(0.6f); yield return new WaitForEndOfFrame(); var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); t.Apply(); File.WriteAllBytes(Path.Combine(folder, $"{n++:00}_{s}.png"), t.EncodeToPNG()); Destroy(t); yield return new WaitForSecondsRealtime(0.4f); }
            foreach (var w in Crew.All.Take(2).Append(Common).Append(Minds).Append(Voices).ToArray())
            {
                Show(w); yield return Snap("a"); var s = pane.Q<ScrollView>();
                for (var y = 560; y < s.contentContainer.layout.height - 100; y += 560) { s.scrollOffset = new Vector2(0, y); yield return Snap("b"); }
            }
            Show(Minds); var use = pane.Query<Button>().Where(b => b.text == "みんな、このAIで話す").ToList().Last(); yield return new WaitForSecondsRealtime(0.3f); pane.Q<ScrollView>().ScrollTo(use); yield return new WaitForSecondsRealtime(0.3f); using (var e = NavigationSubmitEvent.GetPooled()) { e.target = use; use.SendEvent(e); } yield return Snap("everyone"); Debug.Log("[settings] みんなのAI " + string.Join(" ", Crew.All.Select(MindOf)));
            Show(Crew.All[0]); var d = pane.Q<DropdownField>(); pane.Q<ScrollView>().ScrollTo(d); yield return new WaitForSecondsRealtime(0.3f);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = d; d.SendEvent(e); } yield return Snap("dropdown");
            var add = Environment.GetEnvironmentVariable("MASCOT_TUNE_ADD"); if (!string.IsNullOrEmpty(add)) { Add(add); yield return Snap("added"); var t = pane.Q<TextField>(); t.value = "ためし"; yield return new WaitForSecondsRealtime(1.2f); yield return Snap("renamed"); PutAway(page); yield return Snap("away"); }
            Application.Quit();
        }
    }
}
