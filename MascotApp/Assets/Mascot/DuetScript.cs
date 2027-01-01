using System.Collections.Generic;
using UniVRM10;
using UnityEngine;
using B = UnityEngine.HumanBodyBones;
using static Mascot.Pose;

namespace Mascot
{
    /// 2人遊びの筋書きと姿。同じ種から作るので、2人とも同じ筋書きになる
    public static class DuetScript
    {
        public enum Play { Janken, Hoi, Quarrel }
        public static readonly string[] Names = { "じゃんけん", "あっち向いてホイ", "けんか" };
        public enum Move { Face, Smile, Pump, Throw, Cheer, Slump, Point, Look, Scold, Listen, Glower, Turned, Glance, Bow }
        public class Part { public Move move; public int v; public string say; }
        public class Beat { public float at, len; public Part a, b; }
        static readonly string[] hands = { "グー！", "チョキ！", "パー！" };

        public static List<Beat> Make(Play play, int seed)
        {
            var r = new System.Random(seed); var list = new List<Beat>(); var at = 0f;
            Part P(Move m, string say = null, int v = 0) => new Part { move = m, say = say, v = v };
            void Add(float len, Part a, Part b) { list.Add(new Beat { at = at, len = len, a = a, b = b }); at += len; }
            void Pair(float len, bool first, Part x, Part y) { if (first) Add(len, x, y); else Add(len, y, x); }
            // じゃんけん。勝ったのが a なら true
            bool Janken()
            {
                for (var n = 0; ; n++)
                {
                    var call = n == 0 ? "じゃん、けん…" : "あいこで…";
                    Add(1.1f, P(Move.Pump, call), P(Move.Pump, call));
                    int x = r.Next(3), y = n < 2 && r.NextDouble() < 0.33 ? x : (x + 1 + r.Next(2)) % 3;
                    Add(1.4f, P(Move.Throw, hands[x], x), P(Move.Throw, hands[y], y));
                    if (x != y) return (x + 1) % 3 == y;      // グーはチョキに、チョキはパーに、パーはグーに勝つ
                }
            }
            Add(0.6f, P(Move.Face), P(Move.Face));
            if (play == Play.Janken) Pair(2.4f, Janken(), P(Move.Cheer, "勝った！"), P(Move.Slump, "負けた〜"));
            else if (play == Play.Hoi)
                for (var n = 0; ; n++)
                {
                    var a = Janken();
                    Pair(1.2f, a, P(Move.Point, "あっち向いて…", 4), P(Move.Face));
                    int x = r.Next(4), y = n >= 2 || r.NextDouble() < 0.4 ? x : (x + 1 + r.Next(3)) % 4;
                    Pair(1.5f, a, P(Move.Point, "ホイ！", x), P(Move.Look, null, y));
                    if (x == y) { Pair(2.4f, a, P(Move.Cheer, "やったー！"), P(Move.Slump, "あぁ〜っ")); break; }
                    Pair(1.1f, a, P(Move.Face, "むむ…"), P(Move.Smile, "セーフ！"));
                }
            else
            {
                Add(1.5f, P(Move.Scold, "@0"), P(Move.Listen)); Add(1.5f, P(Move.Listen), P(Move.Scold, "@0"));
                Add(1.4f, P(Move.Scold, "@1"), P(Move.Listen)); Add(1.4f, P(Move.Listen), P(Move.Scold, "@1"));
                Add(1.7f, P(Move.Glower, "むむむ…"), P(Move.Glower, "むむむ…"));
                Add(2.6f, P(Move.Turned, "@2"), P(Move.Turned, "@2"));
                var first = r.Next(2) == 0;
                Pair(1.6f, first, P(Move.Glance, "…"), P(Move.Turned));
                Pair(1.9f, first, P(Move.Bow, "@3"), P(Move.Glance));
                Pair(1.9f, first, P(Move.Smile), P(Move.Bow, "@3"));
                Add(2.2f, P(Move.Cheer, "なかよし！"), P(Move.Cheer, "なかよし！"));
            }
            return list;
        }

        static float Sin(float v) => Mathf.Sin(v);
        static float S(BodySize b) => b.height / 1.6f;
        static Vector3 Shoulder(Pose p, BodySize b, bool left) => p.Joint(b, left ? B.LeftUpperArm : B.RightUpperArm).at;

        /// onLeft は画面の左に立っている子。t は今の場面が始まってからの秒数
        public static Look Apply(Pose p, BodySize b, Part part, bool onLeft, float now, float t)
        {
            var s = S(b); var look = new Look { mood = ExpressionKey.Relaxed, weight = 0.4f };
            Motions.Stand(p, b, now);
            var yaw = onLeft ? -50f : 50f; p.yaw = yaw;
            // 見る人に近い方の手を使う
            var near = !onLeft; var x = near ? -1f : 1f;
            void Bend(float d) { p[B.Spine] = X(d * 0.45f); p[B.Chest] = X(d * 0.35f); p[B.UpperChest] = X(d * 0.2f); }
            void Reach(float side, float up, float front, Vector3 fingers, Vector3 palm) =>
                p.ReachArm(b, near, Shoulder(p, b, near) + new Vector3(x * side, up, front) * s, new Vector3(x * 0.4f, -1, -0.3f), fingers, palm);
            void OnHip(bool left)
            {
                var k = left ? -1f : 1f; var hip = p.Joint(b, B.Hips).at;
                p.ReachArm(b, left, hip + new Vector3(k * 0.165f, 0.09f, 0.03f) * s, new Vector3(k, 0.1f, -0.7f), new Vector3(-k * 0.55f, -0.35f, 0.75f), new Vector3(-k, -0.3f, -0.4f));
            }
            void Cross()
            {
                var mid = (Shoulder(p, b, true) + Shoulder(p, b, false)) / 2;
                for (var i = 0; i < 2; i++)
                {
                    var left = i == 0; var k = left ? -1f : 1f;
                    p.ReachArm(b, left, mid + new Vector3(-k * 0.05f, left ? -0.17f : -0.205f, left ? 0.20f : 0.175f) * s, new Vector3(k, -0.9f, 0), new Vector3(-k, 0.12f, -0.05f), new Vector3(0, -0.1f, -1));
                }
                p.Fingers(0.5f);
            }
            var viewer = Quaternion.Inverse(Y(p.yaw)) * Vector3.forward;      // 見る人のいる向き
            switch (part.move)
            {
                case Move.Smile:
                    p[B.Head] = X(5 * Sin(t * 7) * Mathf.Exp(-t * 1.5f)) * Z(x * 6);
                    look.weight = 0.9f;
                    break;
                case Move.Pump:
                    // 2回ふって、次の場面で出す
                    Bend(4);
                    Reach(0, -0.20f + 0.15f * Mathf.Abs(Sin(Mathf.PI * t / 0.55f)), 0.25f, new Vector3(0, 0.25f, 1), new Vector3(-x, 0, 0));
                    Gestures.Hand(p, near, -20, 30, 1, 1, 1, 1, 30);
                    look.weight = 0.6f;
                    break;
                case Move.Throw:
                    Bend(8);
                    Reach(0.02f, -0.07f, 0.37f, new Vector3(0, 0.12f, 1), new Vector3(-x, 0, 0));
                    if (part.v == 0) Gestures.Hand(p, near, -20, 30, 1, 1, 1, 1, 30);
                    else if (part.v == 1) { Gestures.Hand(p, near, -20, 30, 0, 0, 1, 1, 30); Spread(p, near, 17, -13, 0, 0); }
                    else { Gestures.Hand(p, near, 20, 0, 0, 0, 0, 0); Spread(p, near, 15, 4, -7, -18); }
                    look.weight = 0.6f; look.mouth = 0.5f * Mathf.Exp(-t * 3);
                    break;
                case Move.Cheer:
                {
                    var hop = Mathf.Abs(Sin(Mathf.PI * t / 0.42f)) * Mathf.Clamp01((2.1f - t) * 2);
                    p.yaw = yaw * 0.35f; Bend(-5); p[B.Head] = X(-7);
                    for (var i = 0; i < 2; i++)
                    {
                        var left = i == 0; var k = left ? -1f : 1f;
                        p.ReachArm(b, left, Shoulder(p, b, left) + new Vector3(k * 0.13f, 0.27f + 0.05f * hop, 0.06f) * s, new Vector3(k, -0.3f, 0.1f), new Vector3(k * 0.1f, 1, 0), Vector3.forward);
                        Gestures.Hand(p, left, -20, 30, 1, 1, 1, 1, 30);
                    }
                    p.hips += new Vector3(0, 0.055f * hop, 0) * s;
                    look.weight = 1; look.mouth = 0.35f;
                    break;
                }
                case Move.Slump:
                    p.yaw = yaw * 0.7f; Bend(24 * Ease(t / 0.5f)); p[B.Neck] = X(8); p[B.Head] = X(12) * Z(4 * Sin(t * 5) * Mathf.Exp(-t));
                    p.Arm(true, 9, 20, 8); p.Arm(false, 9, 20, 8); p.Fingers(0.6f);
                    look.mood = ExpressionKey.Sad; look.weight = 0.8f;
                    break;
                case Move.Point:
                {
                    Bend(6);
                    var way = part.v == 0 ? new Vector3(0, 1, 0.15f) : part.v == 1 ? new Vector3(0, -1, 0.35f) : part.v == 2 ? viewer : part.v == 3 ? new Vector3(-viewer.x, 0, -viewer.z) : Vector3.forward;
                    var spot = part.v == 0 ? new Vector3(0.02f, 0.12f, 0.27f) : part.v == 1 ? new Vector3(0.02f, -0.18f, 0.32f) : new Vector3(0.02f, 0.0f, 0.31f);
                    if (part.v == 4) spot += new Vector3(0, 0.025f * Sin(t * 9), 0.02f * Sin(t * 4.5f));
                    else if (part.v >= 2) spot += new Vector3(x * way.x, 0, way.z) * 0.07f;
                    Reach(spot.x, spot.y, spot.z, way, part.v < 2 ? new Vector3(-x, 0, 0) : Vector3.down);
                    Gestures.Hand(p, near, -20, 30, 0, 1, 1, 1, 30);
                    look.weight = 0.6f; look.mouth = part.v == 4 ? 0 : 0.5f * Mathf.Exp(-t * 3);
                    break;
                }
                case Move.Look:
                {
                    var snap = Ease(t / 0.12f); float turn = part.v == 2 ? -yaw * 1.05f : part.v == 3 ? yaw * 1.05f : 0, nod = part.v == 0 ? -34 : part.v == 1 ? 34 : 0;
                    p[B.UpperChest] = Y(turn * 0.12f * snap); p[B.Neck] = Y(turn * 0.33f * snap) * X(nod * 0.35f * snap); p[B.Head] = Y(turn * 0.55f * snap) * X(nod * 0.65f * snap);
                    look.mood = ExpressionKey.Surprised; look.weight = 0.35f;
                    break;
                }
                case Move.Scold:
                    Bend(13 + 2 * Sin(t * 9)); p[B.Head] = X(-7 + 3 * Sin(t * 9));
                    OnHip(!near);
                    Reach(0.02f, -0.04f + 0.03f * Sin(t * 11), 0.33f, new Vector3(0, 0.1f, 1), new Vector3(-x * 0.4f, -1, 0));
                    p.Fingers(0.6f); Gestures.Hand(p, near, -20, 30, 0, 1, 1, 1, 30);
                    look.mood = ExpressionKey.Angry; look.weight = 0.8f; look.mouth = Mathf.Max(0, 0.45f * Sin(t * 13)) * Mathf.Clamp01((1.1f - t) * 4);
                    break;
                case Move.Listen:
                    Bend(-5); p[B.Head] = X(6) * Z(x * 5);
                    OnHip(true); OnHip(false); p.Fingers(0.6f);
                    look.mood = ExpressionKey.Angry; look.weight = 0.55f;
                    break;
                case Move.Glower:
                    Bend(22 * Ease(t / 0.4f)); p[B.Neck] = X(-6); p[B.Head] = X(-12) * Z(1.2f * Sin(t * 31));
                    p.Arm(true, 17, -10, 24); p.Arm(false, 17, -10, 24);
                    Gestures.Hand(p, true, -20, 30, 1, 1, 1, 1, 30); Gestures.Hand(p, false, -20, 30, 1, 1, 1, 1, 30);
                    look.mood = ExpressionKey.Angry; look.weight = 0.9f;
                    break;
                case Move.Turned:
                    p.yaw = -yaw * 0.8f; Bend(-5); p[B.Head] = X(-11); Cross();
                    look.mood = ExpressionKey.Angry; look.weight = 0.5f; look.closed = 1;
                    break;
                case Move.Glance:
                {
                    // そっぽを向いたまま、横目で相手をうかがう
                    p.yaw = -yaw * 0.6f; var peek = Ease((t - 0.35f) / 0.4f); var turn = yaw * 1.25f * peek;
                    Cross(); p[B.Neck] = Y(turn * 0.4f); p[B.Head] = Y(turn * 0.6f) * X(6);
                    look.mood = ExpressionKey.Sad; look.weight = 0.5f;
                    break;
                }
                case Move.Bow:
                {
                    var down = Ease(t / 0.5f) * (1 - Ease((t - 1.2f) / 0.6f));
                    p.yaw = yaw * 0.9f; Bend(5 + 17 * down); p[B.Neck] = X(5 * down); p[B.Head] = X(9 * down);
                    p.Arm(true, 4, 26, 26); p.Arm(false, 4, 26, 26); p.Fingers(0.4f);
                    look.mood = ExpressionKey.Sad; look.weight = 0.6f;
                    break;
                }
            }
            return look;
        }
        /// 指を開く角度。人差し指から小指まで
        static void Spread(Pose p, bool left, float i, float m, float r, float l)
        {
            var k = left ? 1f : -1f; var first = (int)(left ? B.LeftIndexProximal : B.RightIndexProximal); var a = new[] { i, m, r, l };
            for (var f = 0; f < 4; f++) p.q[first + f * 3] = Y(k * a[f]) * p.q[first + f * 3];
        }
    }
}
