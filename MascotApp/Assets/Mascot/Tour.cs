using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Mascot
{
    /// 録画用。本物の画面のまま、カーソルとボタンだけを筋書きどおりに動かす
    public class TourDesktop : IDesktop
    {
        readonly IDesktop real;
        public bool left, right; public float scroll;
        public TourDesktop(IDesktop d) { real = d; }
        public List<Rect> Areas() => real.Areas();
        public List<Rect> Screens() => real.Screens();
        public List<Ledge> Windows() => real.Windows();
        public bool Find(uint id, out Rect frame) => real.Find(id, out frame);
        public Vector2 Cursor => real.Cursor;
        public bool LeftButton => left;
        public bool RightButton => right;
        public float Scroll => scroll;
        public bool OverBody => true;
        public bool Dry => real is FakeDesktop;
        public void Place(Rect w) => real.Place(w);
#if UNITY_STANDALONE_OSX
        [StructLayout(LayoutKind.Sequential)] struct Point { public double x, y; }
        [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")] static extern int CGWarpMouseCursorPosition(Point p);
        public void Move(Vector2 p)
        {
            if (real is FakeDesktop f) { f.cursor = p; return; }
            CGWarpMouseCursorPosition(new Point { x = p.x, y = Top - p.y });
        }
        /// 主画面の高さ(ポイント)
        public float Top;
#else
        public float Top;
        public void Move(Vector2 p) { }
#endif
    }

    /// 全部の動きを順番に見せる(環境変数 MASCOT_TOUR=1)。字幕を合わせるために、始めた時刻を記録に書く
    public partial class Actor
    {
        TourDesktop tour;
        public void BeginTour(TourDesktop d)
        {
            tour = d;
            d.Top = float.TryParse(Environment.GetEnvironmentVariable("MASCOT_TOP"), out var top) ? top : 956;
            if (d.Dry) Time.captureDeltaTime = 1f / 30;
            var mate = Environment.GetEnvironmentVariable("MASCOT_TOUR_WITH");
            if (int.TryParse(Environment.GetEnvironmentVariable("MASCOT_TOUR_DESK"), out var role)) { StartCoroutine(TourDesk(role)); return; }
            StartCoroutine(Environment.GetEnvironmentVariable("MASCOT_TOUR_SOLO") == "1" ? TourSolo() : string.IsNullOrEmpty(mate) ? Tour() : TourPair(mate, Environment.GetEnvironmentVariable("MASCOT_TOUR_LEAD") == "1"));
        }
        void Cue(string name) => Debug.Log($"[tour] {now:F1} {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} {name}");
        IEnumerator Hold(float seconds)
        {
            for (var end = now + seconds; now < end;) { nextStroll = nextFidget = sitUntil = now + 99; yield return null; }
        }
        IEnumerator Upright(float limit = 30)
        {
            for (var end = now + limit; state != State.Stand && now < end;) { nextStroll = nextFidget = sitUntil = now + 99; yield return null; }
            if (state != State.Stand) Cue("!立たない " + state);
        }
        IEnumerator Glide(Vector2 to, float seconds)
        {
            var a = tour.Cursor;
            for (var t0 = now; now < t0 + seconds;) { tour.Move(Vector2.Lerp(a, to, Pose.Ease((now - t0) / seconds))); yield return Hold(0.001f); }
            tour.Move(to); yield return Hold(0.05f);
        }
        IEnumerator Click(bool rightButton)
        {
            if (rightButton) tour.right = true; else tour.left = true;
            yield return Hold(0.12f); tour.left = tour.right = false; yield return Hold(0.12f);
        }
        IEnumerator Tour()
        {
            yield return Hold(float.TryParse(Environment.GetEnvironmentVariable("MASCOT_TOUR"), out var wait) ? wait : 6);
            var home = feet; var rest = tour.Cursor;
            Vector2 Head() => feet + new Vector2(0, Height * 0.9f);

            Cue("マウスを目で追う");
            yield return Glide(Head() + new Vector2(-Height * 0.6f, 0), 0.8f);
            for (var t0 = now; now < t0 + 4.5f;) { var a = Mathf.PI + (now - t0) / 4.5f * 4 * Mathf.PI; tour.Move(Head() + new Vector2(Mathf.Cos(a) * Height * 0.6f, Mathf.Sin(a) * Height * 0.35f)); yield return Hold(0.001f); }

            Cue("つまんで持ち上げる");
            yield return Glide(feet + Nape, 0.7f);
            tour.left = true; yield return Hold(0.1f);
            var hold = tour.Cursor;
            yield return Glide(hold + new Vector2(-30, 110), 0.6f);
            for (var t0 = now; now < t0 + 4.2f;) { var u = now - t0; tour.Move(hold + new Vector2(-30 - 170 * Mathf.Sin(u * 3.2f), 110 + 20 * Mathf.Sin(u * 5))); yield return Hold(0.001f); }
            yield return Glide(hold, 0.6f);
            tour.left = false; yield return Hold(0.2f); yield return Upright(); yield return Hold(0.8f);

            Cue("上下にスライドして伸び縮み");
            for (var i = 0; i < 3; i++)
            {
                for (var t0 = now; now < t0 + (i == 1 ? 1.4f : 0.7f);) { tour.scroll = i == 1 ? -9 : 9; yield return Hold(0.001f); }
                tour.scroll = 0; yield return Hold(0.6f);
            }
            wanted = settings.size = Mathf.Clamp(wanted, 360, 400);

            Cue("右クリックのメニュー");
            yield return Glide(feet + new Vector2(-Height * 0.05f, Height * 0.75f), 0.5f);
            yield return Click(true); var at = tour.Cursor;
            Vector2 Item(int i) { var m = MenuRect(); return new Vector2(window.xMin + m.x + 60, window.yMax - m.y - 4 - ItemH * (i + 0.5f)); }
            for (var i = 0; i < 5; i++) yield return Glide(Item(i), 0.28f);
            yield return Hold(0.4f); yield return Click(false); yield return Hold(0.4f);
            for (var i = 1; i < 3; i++) yield return Glide(Item(i), 0.3f);
            yield return Hold(0.3f); yield return Click(false);
            Cue("手を振る");
            yield return Glide(rest, 0.6f); yield return Hold(2.8f);

            foreach (var g in new[] { Gesture.Yawn, Gesture.Stretch, Gesture.Kiss, Gesture.Thumb, Gesture.ThumbWink, Gesture.FingerHeart, Gesture.BothHeart, Gesture.Banzai })
            {
                Cue(signs[(int)g]); if (!Do(g)) Cue("!できない"); yield return Hold(Gestures.Length(g) + 0.35f);
            }

            Cue("歩く"); foreach (var d in new[] { -1f, 1f }) { WalkTo(feet + new Vector2((feet.x > Area().center.x ? 1 : -1) * d * Height * 1.4f, 0), Stand); yield return Hold(0.3f); yield return Upright(); }
            Cue("スキップする"); for (var i = 0; i < 2; i++) { if (!Play(Act.Skip)) Cue("!できない"); yield return Upright(); }
            Cue("退屈そうに歩いて、石を蹴る"); if (!Play(Act.Bored)) Cue("!できない"); yield return Upright();

            Cue("ぺたんこ座り"); SitDown(Seat.Flat); yield return Hold(3);
            Cue("座ってあくび"); Do(Gesture.Yawn); yield return Hold(4);
            Cue("体育座り"); SitDown(Seat.Hug); yield return Hold(3);
            Cue("座って伸び"); Do(Gesture.Stretch); yield return Hold(4.8f);
            Cue("足を投げ出す"); SitDown(Seat.Back); yield return Hold(3.5f);
            foreach (var s in LieWays) { Cue(lies[s - Seat.OneHand]); SitDown(s); yield return Hold(5.2f); }
            Cue(""); GetUp("次へ"); yield return Hold(0.3f); yield return Upright(); yield return Hold(0.4f);

            Cue("窓に座る"); if (!VisitWindow(Seat.Edge)) Cue("!できない"); yield return Hold(0.3f);
            for (var end = now + 15; state != State.Sit && now < end;) yield return Hold(0.02f);
            yield return Hold(4);
            Cue("窓の上で昼寝"); SitDown(Seat.Curl); yield return Hold(6);
            Cue(""); GetUp("次へ"); yield return Hold(0.3f); yield return Upright(); yield return Hold(0.3f);

            foreach (var (a, name) in new[] { (Act.Dangle, "ファインダーにぶら下がる"), (Act.StuckFace, "ファインダーに突き刺さる（顔）"), (Act.StuckTail, "ファインダーに突き刺さる（お尻）") })
            {
                Cue(name); if (!Play(a)) Cue("!できない");
                for (var end = now + 20; state != State.Act && now < end;) yield return Hold(0.02f);
                actUntil = Mathf.Min(actUntil, now + 8); yield return Upright(); yield return Hold(0.3f);
            }
            Cue("画面の端からのぞいて、入ってくる"); if (!Play(Act.PeekSide)) Cue("!できない"); yield return Hold(0.3f); yield return Upright();
            Cue("下からひょっこり、よじ登る"); if (!Play(Act.PeekBelow)) Cue("!できない"); yield return Hold(0.3f); yield return Upright();
            Cue("またね"); Do(Gesture.Wave); yield return Hold(3.6f);
            Cue("終わり"); yield return Hold(1); Application.Quit();
        }
    }
}
