using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Mascot
{
    /// 画面に出さずに、決まった筋書きで動かして写真を撮る(環境変数 MASCOT_SHOTS に保存先)
    public class Shots : MonoBehaviour
    {
        Actor m; FakeDesktop d; string folder; RenderTexture rt;
        const float Step = 1f / 60;

        public void Begin(Actor mascot, FakeDesktop desk, string to)
        {
            m = mascot; d = desk; folder = to;
            Directory.CreateDirectory(folder);
            Time.captureDeltaTime = Step;
            var fine = System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "lids" ? 4 : 1; rt = new RenderTexture(760 * fine, 551 * fine, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            m.cam.targetTexture = rt;
            StartCoroutine(Play());
        }
        IEnumerator Run(float seconds) { for (var t = 0f; t < seconds; t += Step) { m.Tick(Step); yield return null; } }
        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            m.cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), t.EncodeToPNG());
            Destroy(t);
            Debug.Log($"[shots] {name} {m.state} 足元{m.feet}");
        }
        /// 1コマだけの右クリックでメニューが出るか。「窓に座る」を頼むと、窓があれば座り、なければ立ったままか
        IEnumerator Asked()
        {
            var bad = 0;
            foreach (var (said, sign, want) in new[] {
                ("窓に座って", "座る", "窓に座る"), ("窓に座ってくれない？", "座る", "窓に座る"), ("まどにすわって", "座る", "窓に座る"), ("ウィンドウのふちにちょこんと腰かけて", "座る", "窓に座る"), ("床じゃなくて窓に座って", "座る", "窓に座る"), ("窓の上に座ってみて", "座る", "窓に座る"),
                ("座って", "座る,窓に座る", "窓に座る"), ("窓に座って", "窓に座る", "窓に座る"), ("座って", "座る", "座る"), ("窓に座らないで", "座る", "座る"), ("窓じゃなくて床に座って", "座る", "座る"), ("窓に座るのはやめて、床に座って", "座る", "座る"),
                ("窓を閉めて。それから座って", "座る", "座る"), ("窓に座って", "寝る", "寝る"), ("窓に座って", "", null), (null, "座る", "座る") })
            { var got = Talk.Pick(said, sign.Split(',').ToList()); if (got != want) { bad++; Debug.Log($"[ask] ちがう「{said}」[{sign}] {got} ほしいのは {want}"); } }
            Debug.Log($"[ask] 言葉の読み替え 間違い{bad}");
            d.cursor = m.feet + Vector2.up * 150; d.right = true; yield return Run(Step); d.right = false; yield return Run(Step); Debug.Log($"[ask] 1コマの右クリック メニュー{m.MenuOpen}");
            d.right = true; d.cursor = new Vector2(100, 800); yield return Run(Step); d.right = false; yield return Run(0.1f);
            d.cursor = m.feet + new Vector2(-400, 0); d.left = true; yield return Run(Step); d.left = false; yield return Run(0.1f); Debug.Log($"[ask] 外を押したあと メニュー{m.MenuOpen} {m.state}");
            d.ledges.Add(new Ledge { id = 7, frame = new Rect(0, 200, 1440, 300) }); m.TryAsk("窓に座る"); yield return Until(() => m.state == Actor.State.Sit); yield return Run(1.5f);
            Debug.Log($"[ask] 窓あり {m.state} 足元{m.feet} 座り方{m.sitting}"); yield return Shot("95_ask_window");
            m.TryAsk("窓に座る"); yield return Run(1); Debug.Log($"[ask] もう座っている {m.state}");
            m.TryAsk("立つ"); yield return Until(() => m.state == Actor.State.Stand); m.SitDown(Actor.Seat.Flat); d.ledges.Clear(); yield return Run(3); Debug.Log($"[ask] 床 {m.state} {m.feet}");
            d.ledges.Add(new Ledge { id = 8, frame = new Rect(0, 200, 1440, 300) }); m.TryAsk("窓に座る"); yield return Until(() => m.feet.y > 300, 40); yield return Run(3); Debug.Log($"[ask] 床から窓へ {m.state} {m.feet}"); yield return Shot("95_ask_from_floor");
        }
        IEnumerator Until(System.Func<bool> ok, float limit = 25) { for (var t = 0f; t < limit && !ok(); t += Step) yield return Run(Step); }
        /// 2人遊びの片方。MASCOT_DUET=遊び,種,L(左)かR(右) 。左の子がさそった方になる
        IEnumerator Duet()
        {
            var v = System.Environment.GetEnvironmentVariable("MASCOT_DUET").Split(','); yield return Run(0.5f);
            var play = int.Parse(v[0]); var beats = m.TryDuet((DuetScript.Play)play, int.Parse(v[1]), v[2] == "L", v[2] == "L"); var t = 0f;
            for (var i = 0; i < beats.Count; i++)
            {
                var at = beats[i].at + beats[i].len * 0.62f; yield return Run(at - t); t = at;
                yield return Shot($"80_{play}_{i:00}"); var part = v[2] == "L" ? beats[i].a : beats[i].b; Debug.Log($"[duet] {i:00} {part.move} {part.v} {part.say}");
            }
        }
        /// その子の座り方を全部。しぐさ、寝転がる前と後、窓の上も
        IEnumerator SitWays()
        {
            foreach (var s in m.Sits)
            {
                m.SitDown(s); for (var i = 0; i < 4; i++) { yield return Run(i == 3 ? 1.5f : 0.3f); yield return Shot($"70_{s}_{i}"); }
            }
            foreach (var s in new[] { Actor.Seat.Flat, Actor.Seat.TwoHands })
            {
                m.SitDown(s); Debug.Log($"[shots] {s} を頼むと {m.sitting}");
                for (var i = 0; i < 4; i++) { yield return Run(0.4f); yield return Shot($"71_{s}_{i}"); }
            }
            m.GetUp("試し"); yield return Run(0.5f); yield return Shot("72_up_0"); yield return Run(0.6f); yield return Shot("72_up_1"); yield return Run(2);
        }
        IEnumerator Twitches()
        {
            yield return Run(1); yield return Shot("60_ear_0");
            m.twitch.FlickEars(2);
            for (var i = 1; i < 7; i++) { yield return Run(0.08f); yield return Shot($"60_ear_{i}"); }
            yield return Run(1); m.twitch.FlickTail();
            for (var i = 0; i < 9; i++) { yield return Run(0.16f); yield return Shot($"61_tail_{i}"); }
            m.SitDown(Actor.Seat.Curl); yield return Until(() => m.sitting == Actor.Seat.Curl); yield return Run(3);
            m.twitch.FlickEars(2); m.twitch.FlickTail();
            for (var i = 0; i < 9; i++) { yield return Run(0.12f); yield return Shot($"62_curl_{i}"); }
        }
        /// その子だけの動きを全部
        IEnumerator Owns()
        {
            foreach (var s in m.settings.motions.signs.Keys)
            {
                Debug.Log($"[shots] {s} {m.DoOwn(s)}"); yield return Run(0.8f); yield return Shot($"90_{s}_0"); yield return Run(0.8f); yield return Shot($"90_{s}_1"); yield return Run(6);
            }
            m.Stroll(); yield return Run(0.6f); for (var i = 0; i < 4; i++) { yield return Shot("91_walk_" + i); yield return Run(0.3f); }
            yield return Until(() => m.state == Actor.State.Stand); yield return Run(1);
            d.ledges.Add(new Ledge { id = 7, frame = new Rect(500, 200, 940, 300) });
            for (var i = 0; i < 5; i++)
            {
                Debug.Log("[shots] 窓へ " + m.VisitWindow(Actor.Seat.Edge)); yield return Until(() => m.state == Actor.State.Sit); yield return Run(1.5f); yield return Shot("92_sit_" + i);
                m.GetDown("次へ"); yield return Until(() => m.state == Actor.State.Stand); yield return Run(1);
            }
        }
        IEnumerator Curl()
        {
            yield return Run(1); m.SitDown(Actor.Seat.Curl);
            for (var i = 0; i < 600 && m.sitting != Actor.Seat.Curl; i++) yield return Run(Step);
            for (var i = 0; i < 4; i++) { yield return Shot($"50_curl_{i}"); yield return Run(i == 3 ? 4 : 0.25f); }
            yield return Shot("50_curl_9");
            m.GetUp("試し"); yield return Run(0.4f); yield return Shot("51_up_0"); yield return Run(3); yield return Shot("51_up_1");
        }
        /// 伸びを、腕の上げ下げの途中まで細かく撮る
        IEnumerator Stretches()
        {
            m.Do(Gesture.Stretch);
            for (var i = 0; i < 24; i++) { yield return Run(0.2f); yield return Shot($"42_stretch_{i:00}"); }
        }
        IEnumerator Signs(bool seated)
        {
            void One(Gesture g) { if (!m.Do(g)) Debug.LogError("[shots] できない " + g); }
            if (!seated)
                foreach (Gesture g in System.Enum.GetValues(typeof(Gesture)))
                {
                    if (g == Gesture.Snack) continue;       // Snacks で撮る
                    One(g);
                    var at = g == Gesture.Banzai ? new[] { 0.45f, 0.9f, 1.85f } : g == Gesture.Kiss ? new[] { 0.95f, 1.6f, 2.2f } : new[] { 0.5f, 1.2f, 2.0f };
                    var was = 0f; for (var i = 0; i < 3; i++) { yield return Run(at[i] - was); was = at[i]; yield return Shot($"40_{(int)g}{g}_{i}"); }
                    yield return Run(Gestures.Length(g) - was + 0.3f);
                }
            else
                foreach (var s in m.Sits)
                {
                    m.SitDown(s); yield return Run(1.5f);
                    foreach (var g in new[] { Gesture.Yawn, Gesture.Stretch, Gesture.Wave, Gesture.BothHeart }) { One(g); yield return Run(1.7f); yield return Shot($"41_{s}_{(int)g}{g}"); yield return Run(3.2f); }
                }
            if (seated) { m.SitDown(Actor.Seat.Arms); yield return Run(3); One(Gesture.Banzai); yield return Until(() => m.state == Actor.State.Stand); yield return Run(1.4f); yield return Shot("41_x_from_lying"); }
        }
        /// 好物を食べる動き。立ち、座り方ぜんぶ、持ってスキップ。MASCOT_SHOTS_STEP で、何秒ごとに撮るか
        IEnumerator Snacks()
        {
            var each = float.TryParse(System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_STEP"), out var v) ? v : 0.5f;
            IEnumerator Watch(string name, System.Func<bool> on) { for (var i = 0; i < 400 && on(); i++) { yield return Run(each); yield return Shot($"95_{name}_{i:000}"); } }
            var end = 0f; bool Busy() => Time.time < end;
            var only = System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY");
            if (only != "snack2" && only != "snack3") { Debug.Log("[shots] 立って " + m.Do(Gesture.Snack)); end = Time.time + Snack.Length; yield return Watch("stand", Busy); }
            if (only != "snack1" && only != "snack3") { Debug.Log("[shots] スキップ " + m.Play(Actor.Act.SnackSkip)); yield return Watch("skip", () => m.state == Actor.State.Act); end = Time.time + (only == "snack2" ? 2.5f : Snack.Length); yield return Watch("skipend", Busy); }
            if (only == "snack1" || only == "snack2") yield break;
            foreach (var s in m.Sits) { m.SitDown(s); yield return Run(1.5f); Debug.Log($"[shots] {s} {m.Do(Gesture.Snack)}"); end = Time.time + Snack.Length; yield return Watch(s.ToString(), Busy); }
        }
        /// どこかからひょっこり。戻ってくるまでを、0.2秒ごとに撮る。MASCOT_NOOK で出る所を決められる
        IEnumerator Peeks()
        {
            d.ledges.Add(new Ledge { id = 7, frame = new Rect(400, 200, 640, 480) });
            Debug.Log("[shots] ひょっこり " + m.Play(Actor.Act.Peek)); yield return Until(() => m.state == Actor.State.Act);
            for (var i = 0; i < 160 && m.state != Actor.State.Stand; i++) { yield return Run(0.2f); yield return Shot($"96_{i:000}"); Debug.Log($"[peek] {i:000} {m.act} {m.step} {d.window.x} {d.window.y} {d.window.width} {d.window.height}"); }
        }
        IEnumerator Acts1()
        {
            foreach (var a in new[] { Actor.Act.Skip, Actor.Act.Bored })
            {
                Debug.Log($"[shots] {a} {m.Play(a)}"); yield return Run(0.5f);
                for (var i = 0; i < 7; i++) { yield return Run(a == Actor.Act.Skip ? 0.108f : i == 0 ? 1.6f : 0.18f); yield return Shot($"30_{a}_{i}"); }
                yield return Until(() => m.state == Actor.State.Stand);
            }
            Debug.Log("[shots] 端 " + m.Play(Actor.Act.PeekSide));
            yield return Until(() => m.state == Actor.State.Act); yield return Until(() => m.step == 1);
            yield return Run(0.3f); yield return Shot("31_side_0"); yield return Run(1.5f); yield return Shot("31_side_1"); yield return Until(() => m.state == Actor.State.Walk); yield return Run(0.8f); yield return Shot("31_side_2");
            yield return Until(() => m.state == Actor.State.Stand);
            m.Play(Actor.Act.PeekBelow);
            yield return Run(0.35f); yield return Shot("32_below_0"); yield return Until(() => m.step == 2); yield return Run(2); yield return Shot("32_below_1"); yield return Until(() => m.step == 3);
            for (var i = 0; i < 4; i++) { yield return Run(0.45f); yield return Shot("32_below_2" + i); }
            yield return Until(() => m.state == Actor.State.Stand); yield return Run(0.6f); yield return Shot("32_below_3");
        }
        IEnumerator Acts2()
        {
            d.ledges.Add(new Ledge { id = 1, frame = new Rect(300, 100, 1100, 500) });
            d.ledges.Add(new Ledge { id = 2, frame = new Rect(700, 150, 720, 560), finder = true });
            // ファインダーの上が手前の窓に隠れていれば、その窓で遊ぶ。次に、どけてファインダーを試す
            Debug.Log("[shots] ぶら下がる " + m.Play(Actor.Act.Dangle));
            yield return Until(() => m.state == Actor.State.Act); yield return Run(1); yield return Shot("33_dangle_0"); yield return Run(1.3f); yield return Shot("33_dangle_1"); yield return Run(1.6f); yield return Shot("33_dangle_2");
            d.ledges.RemoveAt(0);
            yield return Until(() => m.state == Actor.State.Stand); yield return Run(0.6f);
            foreach (var a in new[] { Actor.Act.StuckTail, Actor.Act.StuckFace })
            {
                Debug.Log($"[shots] {a} {m.Play(a)}");
                yield return Until(() => m.state == Actor.State.Act); yield return Run(0.4f); yield return Shot($"34_{a}_0");
                yield return Until(() => m.step == (a == Actor.Act.StuckTail ? 1 : 2)); yield return Run(0.08f); yield return Shot($"34_{a}_1");
                yield return Run(0.7f); yield return Shot($"34_{a}_2"); yield return Run(1.4f); yield return Shot($"34_{a}_3"); yield return Run(2.3f); yield return Shot($"34_{a}_4");
                yield return Until(() => m.state != Actor.State.Act); yield return Run(0.25f); yield return Shot($"34_{a}_5");
                yield return Until(() => m.state == Actor.State.Stand); yield return Run(0.6f);
            }
        }
        IEnumerator Lie()
        {
            foreach (var s in new[] { Actor.Seat.OneHand, Actor.Seat.TwoHands, Actor.Seat.Flop, Actor.Seat.Arms, Actor.Seat.Sprawl, Actor.Seat.Curl })
            {
                m.SitDown(s);
                for (var i = 0; i < 600 && m.sitting != s; i++) yield return Run(Step);
                yield return Run(0.45f); yield return Shot($"20_{s}_0");
                yield return Run(2.5f); yield return Shot($"20_{s}_1");
                yield return Run(3f); yield return Shot($"20_{s}_2");
            }
            // 広い窓の上で寝転がり、窓が狭くなったら起きる
            m.GetDown("次へ"); yield return Run(1);
            d.ledges.Add(new Ledge { id = 9, frame = new Rect(500, 200, 940, 300) });
            Debug.Log("[shots] 20_ 窓へ " + m.VisitWindow(Actor.Seat.TwoHands));
            for (var i = 0; i < 1500 && m.sitting != Actor.Seat.TwoHands; i++) yield return Run(Step);
            yield return Run(2); yield return Shot("20_window");
            m.SitDown(Actor.Seat.Sprawl); yield return Run(3.5f); yield return Shot("20_window2");
            d.ledges[0] = new Ledge { id = 9, frame = new Rect(1000, 200, 300, 300) };
            yield return Run(0.5f); yield return Shot("20_window3");
            yield return Run(3); yield return Shot("20_up");
            // メニューを実際に押していく。寝転がる → もどる → 寝転がる → 突っ伏して寝る
            d.cursor = m.feet + new Vector2(0, 250);
            var at = d.cursor;
            d.right = true; yield return Run(0.1f); d.right = false; yield return Run(0.1f);
            foreach (var i in new[] { 3, 6, 3, 2 })
            {
                d.cursor = at + new Vector2(40, -(4 + 26 * (i + 0.5f)));
                d.left = true; yield return Run(0.1f); d.left = false; yield return Run(0.1f);
            }
            d.cursor = new Vector2(100, 800); yield return Run(3); yield return Shot("20_x_menu");
            Debug.Log("[shots] 20_ メニューで選んだ形 " + m.sitting);
        }
        /// 表情、口、まばたき、目線を1つずつ。新しいモデルを入れたときの確かめに使う
        IEnumerator Faces()
        {
            IEnumerator Hold(string name, UniVRM10.ExpressionKey? mood, float mouth = 0, float closed = 0, float wink = 0, float pout = 0)
            {
                for (var i = 0; i < 20; i++) { m.Tick(Step); m.body.Face(0, mood, 1, closed, mouth, wink, pout); yield return null; }
                m.Tick(Step); m.body.Face(0, mood, 1, closed, mouth, wink, pout); yield return Shot("90_" + name);
            }
            yield return Hold("0普段", null); yield return Hold("1喜び", UniVRM10.ExpressionKey.Happy); yield return Hold("2怒り", UniVRM10.ExpressionKey.Angry); yield return Hold("3悲しみ", UniVRM10.ExpressionKey.Sad);
            yield return Hold("4ほほえみ", UniVRM10.ExpressionKey.Relaxed); yield return Hold("5驚き", UniVRM10.ExpressionKey.Surprised); yield return Hold("6口", null, 1); yield return Hold("7目を閉じる", null, 0, 1); yield return Hold("8ウインク", null, 0, 0, 1);
            foreach (var (n, x) in new[] { ("a左を見る", -1f), ("b右を見る", 1f) }) { d.cursor = m.feet + new Vector2(x * 260, m.settings.size * 0.9f); yield return Run(1.5f); yield return Hold(n, null); }
        }
        /// 目の形の試し。MASCOT_LIDS=名前:happy=0.7,Fcl_EYE_Joy=0.2;… の1組ごとに1枚
        IEnumerator Lids()
        {
            foreach (var one in System.Environment.GetEnvironmentVariable("MASCOT_LIDS").Split(';'))
            {
                var v = one.Split(':'); var set = v[1].Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=')).ToDictionary(x => x[0], x => float.Parse(x[1], System.Globalization.CultureInfo.InvariantCulture));
                float W(string n) => set.TryGetValue(n, out var w) ? w : 0;
                for (var i = 0; i < 3; i++)
                {
                    m.Tick(0.001f); m.body.Face(0, W("happy") > 0 ? UniVRM10.ExpressionKey.Happy : UniVRM10.ExpressionKey.Relaxed, W("happy") + W("relaxed"), W("blink"), wink: W("wink"), smile: set.ContainsKey("smile") ? W("smile") : 1);
                    foreach (var k in set) if (k.Key.StartsWith("Fcl") || k.Key.StartsWith("Mas")) m.body.Morph(k.Key, k.Value);
                    m.cam.transform.RotateAround(m.body.root.position, Vector3.up, m.body.root.eulerAngles.y);     // 正面から
                    if (i < 2) yield return null;
                }
                yield return Shot("91_" + v[0]); foreach (var k in set.Keys) if (k.StartsWith("Fcl") || k.StartsWith("Mas")) m.body.Morph(k, 0);
            }
        }
        /// 声で話している間の口。MASCOT_SPEECH=表情:文:格好;…(格好は、歩く、スキップ、座り方の名前。なくてもよい) を順に、本当の速さで話して、0.1秒ごとに口の開きを記録に書く(MASCOT_DEBUG=1 なら音は出ない)
        IEnumerator Mouths()
        {
            Time.captureDeltaTime = 0; var no = 0;
            foreach (var one in System.Environment.GetEnvironmentVariable("MASCOT_SPEECH").Split(';'))
            {
                var v = one.Split(':'); if (v.Length > 2) { if (v[2] == "歩く") m.Stroll(); else if (v[2] == "スキップ") m.TryAct(Actor.Act.Skip); else m.SitDown((Actor.Seat)System.Enum.Parse(typeof(Actor.Seat), v[2])); yield return Run(v[2] == "歩く" || v[2] == "スキップ" ? 0.2f : 2); }
                m.TrySpeech(v[1], v[0]); var each = 0f; var shot = 0; no++;
                for (var t = 0f; t < 25 && (t < 1 || m.InSpeech); t += Time.deltaTime)
                {
                    m.Tick(Time.deltaTime); each += Time.deltaTime;
                    if (each > 0.1f) { each = 0; Debug.Log($"[mouth] {v[0]} {t:0.0}秒 {m.MouthNow()}"); if (m.OpenNow > 0.45f && shot++ < 2) yield return Shot($"92_{no}_{v[0]}_{shot}"); }
                    yield return null;
                }
                for (var t = 0f; t < 1; t += Time.deltaTime) { m.Tick(Time.deltaTime); yield return null; }
            }
        }
        IEnumerator Play()
        {
            d.cursor = new Vector2(100, 800);
            yield return Run(1.5f); yield return Shot("01_stand_a");
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "own") { yield return Owns(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") is string sn && sn.StartsWith("snack")) { yield return Snacks(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "peek") { yield return Peeks(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "faces") { yield return Faces(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "lids") { yield return Lids(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "mouth") { yield return Mouths(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "duet") { yield return Duet(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "sits") { yield return SitWays(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "twitch") { yield return Twitches(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "lie") { yield return Lie(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") is string cu && cu == "curl") { yield return Curl(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "stretch") { yield return Stretches(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") is string sg && sg.StartsWith("sign")) { yield return Signs(sg == "sign2"); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") is string part && part.StartsWith("act")) { yield return part == "act1" ? Acts1() : Acts2(); Application.Quit(); yield break; }
            if (System.Environment.GetEnvironmentVariable("MASCOT_SHOTS_ONLY") == "ask") { yield return Asked(); Application.Quit(); yield break; }
            yield return Run(4f); yield return Shot("02_stand_b");
            m.Stroll();
            yield return Run(0.6f);
            for (var i = 0; i < 8; i++) { yield return Shot("03_walk_" + i); yield return Run(0.135f); }
            for (var i = 0; i < 600 && m.state == Actor.State.Walk; i++) yield return Run(Step);
            yield return Run(1);
            d.ledges.Add(new Ledge { id = 7, frame = new Rect(700, 200, 740, 300) });
            Debug.Log("[shots] 窓へ " + m.VisitWindow(Actor.Seat.Edge));
            for (var i = 0; i < 900 && m.state != Actor.State.Jump; i++) yield return Run(Step);
            yield return Run(0.3f); yield return Shot("04_jump");
            yield return Run(1.5f); yield return Shot("05_sit_a");
            yield return Run(0.8f); yield return Shot("05_sit_b");
            d.ledges.Clear();
            yield return Run(3); yield return Shot("06_down");
            foreach (var s in m.Sits)
            {
                m.SitDown(s);
                yield return Run(0.3f); yield return Shot($"10_{s}_0");
                yield return Run(1.2f); yield return Shot($"10_{s}_1");
                yield return Run(2.2f); yield return Shot($"10_{s}_2");
                m.GetDown("次へ"); yield return Run(0.2f); yield return Shot($"10_{s}_3"); yield return Run(1);
            }
            // 窓の上で、床に座る形
            d.ledges.Add(new Ledge { id = 8, frame = new Rect(700, 200, 740, 300) });
            Debug.Log("[shots] 窓へ " + m.VisitWindow(Actor.Seat.Flat));
            for (var i = 0; i < 1500 && m.state != Actor.State.Sit; i++) yield return Run(Step);
            yield return Run(1.5f); yield return Shot("11_Flat");
            m.SitDown(Actor.Seat.Hug); yield return Run(2.5f); yield return Shot("11_Hug");
            m.SitDown(Actor.Seat.Back); yield return Run(2.5f); yield return Shot("11_Back");
            d.ledges.Clear();
            yield return Run(3); yield return Shot("11_down");
            // 上下のスライドで伸び縮みさせる
            Debug.Log($"[shots] 大きさ {m.settings.size:F0} 足元{m.feet}");
            d.scroll = 20; yield return Run(0.12f); d.scroll = 0; yield return Run(1); Debug.Log($"[shots] 上へ {m.settings.size:F0} 足元{m.feet}");
            yield return Shot("06_big");
            d.scroll = -20; yield return Run(0.12f); d.scroll = 0; yield return Run(1); Debug.Log($"[shots] 下へ {m.settings.size:F0} 足元{m.feet}");
            // つまんで、左右に振る
            d.cursor = m.feet + new Vector2(0, 250); d.left = true;
            yield return Run(0.05f);
            var o = d.cursor;
            for (var i = 0; i < 260; i++)
            {
                d.cursor = o + new Vector2(-300 * Mathf.Sin(Mathf.Min(i, 160) * 0.07f), Mathf.Min(i * 3, 200));
                yield return Run(Step);
                if (i % 26 == 20) yield return Shot("07_hang_" + (i / 26).ToString("00"));
            }
            d.left = false;
            yield return Run(0.42f); yield return Shot("08_land_a");
            yield return Run(0.12f); yield return Shot("08_land_b");
            yield return Run(1); yield return Shot("09_end");
            Application.Quit();
        }
    }
    public partial class Actor
    {
        /// 試すとき用。AIから返事が来たのと同じように話す
        internal void TrySpeech(string text, string mood) { WarmVoice(); askedAt = now; flow = new Flow(); Add(text, new List<string> { mood }, true); }
        internal void TryAct(Act a) => Play(a);
        internal bool InSpeech => Voicing;
        internal float OpenNow => VoiceMouth;
        internal string MouthNow() => $"{state} 話す{Speaking} 声{(playing == null ? "なし" : speaker.isPlaying ? "鳴る" : "止まる")} 口{VoiceMouth:0.00} しぐさ{Gesturing} {body.FaceNow()}";
    }
}
