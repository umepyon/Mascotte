using System;
using System.Collections;
using UnityEngine;

namespace Mascot
{
    /// 録画用、3人が画面全体の中にいる所を短く見せる分(環境変数 MASCOT_TOUR と MASCOT_TOUR_DESK=役(0〜2)、MASCOT_TOUR_AT=始める時刻(ミリ秒))。
    /// 0=歩いて入ってくる子(カーソルも動かす)、1=スキップで入ってくる子、2=はじめから窓に座っている子
    public partial class Actor
    {
        IEnumerator TourDesk(int role)
        {
            var zero = long.Parse(Environment.GetEnvironmentVariable("MASCOT_TOUR_AT")); var a = Area();
            var z = now; float T() => tour.Dry ? now - z - 15 : (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - zero) / 1000f;
            IEnumerator Till(float t) { while (T() < t) yield return Hold(0.02f); }
            void Bubble(string s) { Say(s, 3.2f); lookUntil = now + 2; }
            float X(float u) => a.xMin + a.width * u;
            home = default;
            // 出番まで、画面の外で待つ
            if (role < 2) { feet.x = role == 0 ? a.xMin - Height : a.xMax + Height; Stand(); }
            else { feet.x = X(0.78f); Stand(); yield return Hold(0.5f); yield return OntoWindow(0.5f); }
            if (role == 0)
            {
                tour.Move(new Vector2(X(0.62f), a.yMin + a.height * 0.75f));
                yield return Till(1); Cue("アイリスが歩いてくる"); yield return WalkX(X(0.24f));
                Cue("手を振る"); Do(Gesture.Wave); Bubble($"{settings.you}、会いに来たよ。");
                yield return Hold(Gestures.Length(Gesture.Wave) + 0.2f);
                Cue("マウスを目で追う"); var head = feet + new Vector2(0, Height * 0.8f);
                yield return Glide(head + new Vector2(Height * 0.5f, 0), 1.2f);
                for (var t0 = now; now < t0 + 3;) { var u = (now - t0) / 3 * 2 * Mathf.PI; tour.Move(head + new Vector2(Mathf.Cos(u) * Height * 0.5f, Mathf.Sin(u) * Height * 0.3f)); yield return Hold(0.001f); }
                yield return Glide(new Vector2(X(0.62f), a.yMin + a.height * 0.75f), 1.2f);
            }
            else if (role == 1)
            {
                yield return Till(4); Cue("凛子がスキップしてくる"); yield return TravelX(Act.Skip, X(0.49f));
                Do(Gesture.Banzai); Bubble("うちもいるよ！"); yield return Hold(Gestures.Length(Gesture.Banzai) + 0.2f);
            }
            else { yield return Till(13); Cue("ネロがあくび"); Do(Gesture.Yawn); Bubble("ここ、昼寝にちょうどいいな。"); }
            yield return Till(20 + role * 0.25f); Cue("みんなで手を振る"); if (!Do(Gesture.Wave)) Cue("!できない"); if (role == 0) Bubble("よろしくね。");
            yield return Till(26); Cue("終わり"); yield return Hold(1); Application.Quit();
        }
    }
}
