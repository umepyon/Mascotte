using System;
using System.Collections;
using System.Linq;
using UniVRM10;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Mascot
{
    /// 録画用、声で話しながら1人で全部を見せる分(環境変数 MASCOT_TOUR と MASCOT_TOUR_SOLO=1)。質問は MASCOT_TOUR_ASK
    public partial class Actor
    {
        /// 決まったせりふを声で言う。話し終わるのは待たない
        void Line1(string text, ExpressionKey? mood = null)
        {
            Hush(); sayLook = new Look { mood = mood ?? ExpressionKey.Happy, weight = mood == null ? 0.5f : 0.6f };
            Say(text, 3 + 0.12f * text.Length); mouthUntil = Voiced ? 0 : now + 0.11f * text.Length; lookUntil = now + 2; askedAt = now; Speak(text, null);
        }
        IEnumerator Quiet(float limit = 14) { yield return Hold(0.2f); for (var end = now + limit; Voicing && now < end;) { sayUntil = now + 0.6f; lookUntil = now + 0.7f; yield return Hold(0.02f); } }
        IEnumerator Wait(Func<bool> ok, float limit, string what) { for (var end = now + limit; !ok() && now < end;) yield return Hold(0.02f); if (!ok()) Cue("!" + what); }
        IEnumerator Show(Gesture g, string title, string line = null, ExpressionKey? mood = null)
        {
            Cue(title); if (line != null) Line1(line, mood); if (!Do(g)) Cue("!できない " + title);
            yield return Hold(Gestures.Length(g) + 0.3f); yield return Quiet();
        }
        IEnumerator TourSolo()
        {
            var a = Area(); var mid = a.center.x; var rest = new Vector2(a.xMin + a.width * 0.12f, a.yMin + 90); WarmVoice();
            yield return Hold(float.Parse(Environment.GetEnvironmentVariable("MASCOT_TOUR")));
            tour.Move(rest); feet.x = mid; Stand(); yield return Hold(0.5f);
            // 声の部品が起きるのを待ってから始める
            yield return Wait(() => !Voiced || Tts.Ready, 20, "声が起きない"); yield return Hold(1);

            yield return Show(Gesture.Wave, "アイリス", $"ふふっ、アイリスだよ。{settings.you}、会いに来たよ。");
            yield return Show(Gesture.BothHeart, "新しいドレス", "見て見て、新しいドレス。ぼうしと、おそろいなの。");

            Cue("マウスを目で追う");
            Vector2 Head() => feet + new Vector2(0, Height * 0.8f);
            yield return Glide(Head() + new Vector2(-Height * 0.7f, 0), 0.8f);
            for (var t0 = now; now < t0 + 4.5f;) { var u = Mathf.PI + (now - t0) / 4.5f * 4 * Mathf.PI; tour.Move(Head() + new Vector2(Mathf.Cos(u) * Height * 0.7f, Mathf.Sin(u) * Height * 0.35f)); yield return Hold(0.001f); }

            Cue("持ち上げると、しゃべる"); yield return Lift(1); yield return Quiet(); yield return Glide(rest, 0.6f);

            Cue("話しかけると、AIが返事"); OpenTalk(); yield return Hold(0.6f); talk.Debug("edit"); yield return Hold(0.3f);
            var ask = Environment.GetEnvironmentVariable("MASCOT_TOUR_ASK") ?? "アイリス、赤いジュースは好き？";
            foreach (var c in ask) { talk.Debug("put:" + c); yield return Hold(0.11f); }
            yield return Hold(0.5f); if (tour.Dry) talk.Type(ask); else talk.Debug("enter");
            yield return Wait(() => Thinking || Dry1, 3, "送れない"); yield return Wait(() => !Thinking, 25, "返事が来ない"); yield return Quiet(25); yield return Hold(0.8f); talk.Close(); yield return Hold(0.8f);
            doing = null; Say("", 0); yield return Upright();

            yield return Show(Gesture.Snack, "ジュースを飲む", "いただきまーす。"); Line1("ああ、おいしい。"); yield return Quiet();

            yield return Show(Gesture.Stretch, "伸び");
            yield return Show(Gesture.ThumbWink, "親指とウインク", "まかせて。");
            yield return Show(Gesture.FingerHeart, "指ハート", $"{settings.you}、だいすき。");
            yield return Show(Gesture.Banzai, "万歳ジャンプ", "やったー！");

            Cue("歩く"); yield return WalkX(mid + a.width * 0.2f);
            Cue("スキップする"); Line1("るんるん、おさんぽ、楽しいな。"); yield return TravelX(Act.Skip, mid - a.width * 0.3f); yield return TravelX(Act.Skip, mid + a.width * 0.05f); yield return Quiet();
            Cue("退屈そうに歩いて、石を蹴る"); Line1("ねえ、ひまだよう。かまって。", ExpressionKey.Sad); yield return TravelX(Act.Bored, mid - a.width * 0.2f); yield return Quiet();
            yield return WalkX(mid);

            Cue("ぺたんこ座り"); SitDown(Seat.Flat); yield return Hold(1.2f); Line1("ちょっと、ひと休み。"); yield return Hold(3.2f); yield return Quiet();
            Cue("ほおづえで、ごろごろ"); SitDown(Seat.TwoHands); yield return Hold(2); Line1("お仕事、がんばってるね。ここで見てるね。"); yield return Hold(4.5f); yield return Quiet();
            Cue("うつぶせで、ひと眠り"); SitDown(Seat.Arms); yield return Hold(1.6f); Line1("ちょっとだけ、おやすみなさい。", ExpressionKey.Relaxed); yield return Hold(4); yield return Quiet();
            Cue(""); GetUp("次へ"); yield return Hold(0.3f); yield return Upright(); yield return Hold(0.3f);

            Cue("窓に座る"); yield return OntoWindow(0.6f); yield return Hold(0.6f); Line1("ここ、とくとうせき。"); Do(Gesture.Wave); yield return Hold(4); yield return Quiet();
            Cue(""); GetUp("次へ"); yield return Hold(0.3f); yield return Upright();
            Cue("窓にぶら下がる"); if (!Play(Act.Dangle)) Cue("!できない ぶら下がる"); yield return Wait(() => state == State.Act, 15, "ぶら下がらない"); Line1("わわ、落ちちゃうよう。", ExpressionKey.Surprised);
            actUntil = Mathf.Min(actUntil, now + 6); yield return Upright(); yield return Quiet();

            Cue("いろんな所から、ひょっこり"); Random.InitState(7); if (!Play(Act.Peek)) Cue("!できない ひょっこり"); yield return Hold(0.3f);
            var seen = -1; var set = false; for (var end = now + 40; state != State.Stand && now < end;) { if (state == State.Act && act == Act.Peek && step > 0) { if (!set) { set = true; peeks = 4; } hideFor = Mathf.Min(hideFor, 0.5f); peekFor = Mathf.Min(peekFor, 2.3f); } if (state == State.Act && act == Act.Peek && step == 2 && seen != peeks && now - since > 0.9f) { seen = peeks; Line1(peeks % 2 == 0 ? "ばあ。" : "ここだよ。"); } yield return Hold(0.02f); }
            yield return Upright(); yield return Quiet();

            yield return WalkX(mid); yield return Show(Gesture.Wave, "またね！", "また遊ぼうね。待ってるからね。"); yield return Hold(0.8f);
            Cue("終わり"); yield return Hold(1); Application.Quit();
        }
        bool Dry1 => tour.Dry && saying != "";
    }
}
