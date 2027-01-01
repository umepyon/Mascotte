using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Mascot
{
    /// 録画用、2人の分(環境変数 MASCOT_TOUR と MASCOT_TOUR_WITH=相手)。2人が同じ場面に来るまで待ち合わせながら進む。
    /// MASCOT_TOUR_LEAD=1 の子がカーソルを動かし、字幕の時刻を記録に書く
    public partial class Actor
    {
        static string TourFile(string who) => duetFolder + "_tour_" + who;
        int scene;
        /// 相手が同じ場面に来るまで待つ
        IEnumerator Meet(string mate)
        {
            File.WriteAllText(TourFile(Crew.Me), (++scene).ToString());
            for (var end = now + 25; now < end;)
            {
                try { if (int.Parse(File.ReadAllText(TourFile(mate))) >= scene) yield break; } catch (Exception) { }
                yield return Hold(0.03f);
            }
            Cue("!相手が来ない " + scene);
        }
        IEnumerator WalkX(float x) { WalkTo(new Vector2(x, feet.y), Stand); yield return Hold(0.1f); yield return Upright(); }
        IEnumerator TravelX(Act a, float x) { start = feet; goal = new Vector2(x, feet.y); neighbors.goal = BodyAt(goal); BeginAct(a, 0.3f); yield return Hold(0.2f); yield return Upright(); }
        IEnumerator Duel()
        {
            for (var end = now + 6; duet == null && now < end;) yield return Hold(0.02f);
            if (duet == null) Cue("!遊びが始まらない");
            for (var end = now + 45; duet != null && now < end;) yield return Hold(0.02f);
            yield return Upright();
        }
        /// 決めた長さに収まる筋書きの種を選んでから、さそう
        void ProposeWithin(DuetScript.Play play, float lo, float hi)
        {
            for (var k = 1; k < 500; k++)
            {
                Random.InitState(k); var last = DuetScript.Make(play, Random.Range(0, 1 << 30)).Last();
                if (last.at + last.len < lo || last.at + last.len > hi) continue;
                Random.InitState(k); if (!Propose(play)) Cue("!さそえない"); return;
            }
        }
        IEnumerator Pick(string label)
        {
            var i = Array.FindIndex(items, s => s.Contains(label)); if (i < 0) { Cue("!メニューにない " + label); yield break; }
            var m = MenuRect(); yield return Glide(new Vector2(window.xMin + m.x + 60, window.yMax - m.y - 4 - ItemH * (i + 0.5f)), 0.6f);
            yield return Hold(0.35f); yield return Click(false); yield return Hold(0.5f);
        }
        IEnumerator Lift(float dir)
        {
            yield return Glide(feet + Nape, 0.6f);
            tour.left = true; yield return Hold(0.1f);
            var hold = tour.Cursor;
            yield return Glide(hold + new Vector2(dir * 30, 120), 0.5f);
            for (var t0 = now; now < t0 + 3.4f;) { var u = now - t0; tour.Move(hold + new Vector2(dir * (30 + 90 * Mathf.Sin(u * 3.2f)), 120 + 20 * Mathf.Sin(u * 5))); yield return Hold(0.001f); }
            yield return Glide(hold, 0.6f);
            tour.left = false; yield return Hold(0.2f); yield return Upright(); yield return Hold(0.3f);
        }
        IEnumerator OntoWindow(float at)
        {
            var l = desk.Windows().FirstOrDefault(w => w.finder && Fits(w.frame)); if (l.id == 0) { Cue("!窓がない"); yield break; }
            var x = l.frame.xMin + l.frame.width * at; yield return WalkX(x);
            sitting = Seat.Edge; Hop(l.id, x);
            for (var end = now + 6; state != State.Sit && now < end;) yield return Hold(0.02f);
            if (state != State.Sit) Cue("!窓に座れない");
        }
        IEnumerator TourPair(string mate, bool lead)
        {
            File.WriteAllText(TourFile(Crew.Me), "0");
            var a = Area(); var mid = a.center.x; var me = lead ? 1f : -1f; var H = 400f; var rest = new Vector2(mid, a.yMin + 700);
            void Title(string s) { if (lead) Cue(s); }
            settings.grabbed = settings.grabbed.Take(1).ToArray();
            yield return Hold(float.Parse(Environment.GetEnvironmentVariable("MASCOT_TOUR")));
            feet.x = mid + me * H * 0.95f; home = default; Stand();
            yield return Meet(mate);
            if (lead) tour.Move(rest);
            yield return Hold(1);
            Title("凛子とネロ"); yield return WalkX(mid + me * H * 0.42f); yield return Meet(mate);
            Do(Gesture.Wave); yield return Hold(Gestures.Length(Gesture.Wave) + 0.3f); yield return Meet(mate);

            Title("2人でマウスを目で追う");
            if (lead) for (var t0 = now; now < t0 + 5;) { var u = (now - t0) / 5 * 4 * Mathf.PI; tour.Move(new Vector2(mid + Mathf.Sin(u) * H * 1.1f, a.yMin + H * (1.15f - 0.25f * Mathf.Cos(u)))); yield return Hold(0.001f); }
            yield return Meet(mate);

            Title("持ち上げると、しゃべる");
            if (lead) yield return Lift(1);
            yield return Meet(mate);
            if (!lead) yield return Lift(-1);
            yield return Meet(mate);
            yield return WalkX(mid + me * H * 0.42f); yield return Meet(mate);

            Title("右クリックで「ネロと遊ぶ」");
            if (lead)
            {
                yield return Hold(0.6f); yield return Glide(feet + new Vector2(H * 0.06f, H * 0.7f), 0.6f); yield return Click(true); yield return Hold(0.6f);
                yield return Pick("と遊ぶ"); yield return Pick("じゃんけん");
                Cue("じゃんけん"); yield return Glide(rest, 0.6f);
            }
            yield return Duel(); yield return Meet(mate); yield return Hold(0.4f);
            Title("あっち向いてホイ"); if (lead) ProposeWithin(DuetScript.Play.Hoi, 13, 17); yield return Duel(); yield return Meet(mate); yield return Hold(0.4f);
            Title("けんか…"); if (lead) ProposeWithin(DuetScript.Play.Quarrel, 0, 99);
            for (var end = now + 6; duet == null && now < end;) yield return Hold(0.02f);
            if (lead && duet != null) { while (duet != null && Clock < duet.start + BeatAt(DuetScript.Move.Bow)) yield return Hold(0.02f); Cue("仲直り"); }
            for (var end = now + 45; duet != null && now < end;) yield return Hold(0.02f);
            yield return Upright(); yield return Meet(mate);

            foreach (var (g, name) in new[] { (Gesture.FingerHeart, "2人で指ハート"), (Gesture.Banzai, "2人で万歳ジャンプ") })
            { Title(name); if (!Do(g)) Cue("!できない"); yield return Hold(Gestures.Length(g) + 0.4f); yield return Meet(mate); }

            Title("いっしょにスキップ"); foreach (var d in new[] { -1f, 1f }) { yield return TravelX(Act.Skip, mid + me * H * 0.42f + d * H * 1.05f); yield return Meet(mate); }
            yield return WalkX(mid + me * H * 0.75f); yield return Meet(mate);
            Title("ぺたんこ座りと、猫ずわり"); SitDown(lead ? Seat.Flat : Seat.CatHands); yield return Hold(4); yield return Meet(mate);
            Title("ごろごろ"); SitDown(lead ? Seat.TwoHands : Seat.Curl); yield return Hold(6.5f); yield return Meet(mate);
            Title(""); GetUp("次へ"); yield return Hold(0.3f); yield return Upright(); yield return Meet(mate);

            Title("ならんで窓に座る"); yield return OntoWindow(lead ? 0.68f : 0.32f); yield return Meet(mate); yield return Hold(3);
            Do(Gesture.Wave); yield return Hold(3.4f); yield return Meet(mate);
            Title(""); GetUp("次へ"); yield return Hold(0.3f); yield return Upright(); yield return Meet(mate);
            Title("ぶら下がる凛子と、突き刺さるネロ"); if (!Play(lead ? Act.Dangle : Act.StuckTail)) Cue("!できない");
            for (var end = now + 12; state != State.Act && now < end;) yield return Hold(0.02f);
            actUntil = Mathf.Min(actUntil, now + 7); yield return Upright(); yield return Meet(mate);

            Title(""); yield return WalkX(mid + me * H * 0.42f); yield return Meet(mate);
            Title("またね！"); Do(Gesture.Wave); yield return Hold(3.6f);
            Title("終わり"); yield return Hold(1); Application.Quit();
        }
        /// いまの筋書きで、その動きが始まる秒数
        float BeatAt(DuetScript.Move m) { var b = DuetScript.Make((DuetScript.Play)duet.play, duet.seed).FirstOrDefault(v => v.a.move == m || v.b.move == m); return b?.at ?? 0; }
    }
}
