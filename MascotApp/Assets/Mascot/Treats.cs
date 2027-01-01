using System.Collections.Generic;
using System.Linq;
using UniVRM10;
using UnityEngine;
using B = UnityEngine.HumanBodyBones;
using static Mascot.Pose;

namespace Mascot
{
    /// 食べる動きの切り替えと、赤いジュース、煮干し。イカ焼きは Snack.cs
    public static partial class Snack
    {
        /// character.json の snack に書く名前と、メニューや会話の合図に出す名前
        public static readonly Dictionary<string, string> Signs = new Dictionary<string, string> { ["squid"] = "イカ焼きを食べる", ["juice"] = "ジュースを飲む", ["niboshi"] = "煮干しを食べる" };
        /// 今の子の食べもの(1人で1つのアプリなので、1つでよい)
        public static string Kind = "squid";
        public static float Length => Kind == "juice" ? DrinkAway + 1.45f : Kind == "niboshi" ? FishAway + 1.45f : SquidLength;
        public static Look Eat(Pose o, BodySize b, float t, bool leaning, System.Action<float, float> lean) => Kind == "juice" ? Drink(o, b, t, leaning, lean) : Kind == "niboshi" ? Fishes(o, b, t, leaning, lean) : EatSquid(o, b, t, leaning, lean);
        /// 出しているか。背中の方で大きくして、背中の方で消す
        public static float Show(float t) => Kind == "squid" ? At(t).show : Up(t, Grab - 0.14f, Grab + 0.1f) * (1 - Up(t, Length - 1.45f + 0.62f, Length - 1.45f + 0.82f));
        /// i 番目の物の、置く所と大きさと、残り
        public static (Vector3 at, Quaternion turn, float size, float cut) Place(Pose p, BodySize b, float t, int i)
        {
            if (Kind == "juice") { var (at, turn) = Stick(p, b, false, GlassIn); return (at, turn, 1, Level(t)); }
            if (Kind == "niboshi")
            {
                if (i == 0) { var (at, turn) = Stick(p, b, true, BagIn); return (at, turn, 1, 9); }
                return Fish(p, b, t);
            }
            var s = At(t); var (a, q) = Stick(p, b, i == 0); return (a, q, 1, i == 0 ? s.left : s.right);
        }
        public static GameObject[] Make()
        {
            var shapes = Kind == "juice" ? new[] { Glass() } : Kind == "niboshi" ? new[] { Bag(), Sardine() } : Enumerable.Repeat(Squid(), 2).ToArray();
            return shapes.Select(m => { var g = new GameObject("Snack"); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().material = new Material(Shader.Find(Kind == "squid" ? "Mascot/Snack" : "Mascot/Food")); return g; }).ToArray();
        }

        /// 腕を決めた形へ、k だけ近づける
        static void Arm(Pose o, bool left, float k, System.Action set)
        {
            var bones = Enumerable.Range((int)(left ? B.LeftThumbProximal : B.RightThumbProximal), 15).Concat(new[] { (int)(left ? B.LeftUpperArm : B.RightUpperArm), (int)(left ? B.LeftLowerArm : B.RightLowerArm), (int)(left ? B.LeftHand : B.RightHand) }).ToArray();
            var was = bones.Select(i => o.q[i]).ToArray(); set();
            for (var i = 0; i < bones.Length; i++) o.q[bones[i]] = Quaternion.Slerp(was[i], o.q[bones[i]], k);
        }
        /// 背中へ手を回した形に、back だけ近づけて持つ
        static void HoldFrom(Pose o, BodySize b, bool left, float back, Vector3 at, Vector3 elbow, Vector3 stick, Vector3 fingers, float thick)
        {
            var s = b.height / 1.6f; var x = left ? -1f : 1f; var (waist, hip) = o.Joint(b, B.Spine);
            at = Vector3.Lerp(at, waist + hip * new Vector3(x * 0.075f, 0.11f, -0.155f - thick + GripIn) * s, back) + Sin(Mathf.PI * back) * new Vector3(x * 0.15f, 0, 0) * s;
            stick = Vector3.Slerp(stick.normalized, hip * new Vector3(-x * 0.15f, 1, 0).normalized, back); fingers = Vector3.Slerp(fingers.normalized, hip * new Vector3(-x, 0, -0.25f).normalized, back);
            Hold(o, b, left, at, Vector3.Slerp(elbow.normalized, new Vector3(x, -0.35f, -0.7f).normalized, back), stick, fingers, thick);
        }

        /// ひざを立てて座っているときは、持っている物をひざの上まで上げる。up は、ひざの骨からどれだけ上に置くか
        static Vector3 AboveKnees(Pose o, BodySize b, Vector3 at, float up)
        {
            var knee = Mathf.Max(o.Joint(b, B.LeftLowerLeg).at.y, o.Joint(b, B.RightLowerLeg).at.y); at.y = Mathf.Max(at.y, knee + up * b.height / 1.6f); return at;
        }

        // ── 赤いジュース ── 両手でコップを持って、ストローで3回飲む
        const int Sips = 3;
        const float FirstSip = 2.8f, EverySip = 2.0f, LastSip = FirstSip + EverySip * (Sips - 1), DrinkAway = LastSip + 3.0f, GlassIn = 0.050f;
        static readonly Vector3 Tip = new Vector3(0, 0.118f, -0.046f);      // ストローの先
        static float Level(float t) { var v = 0f; for (var k = 0; k < Sips; k++) v += Up(t, FirstSip + EverySip * k, FirstSip + EverySip * k + 0.85f); return 1 - 0.97f * v / Sips; }
        static Look Drink(Pose o, BodySize b, float t, bool leaning, System.Action<float, float> lean)
        {
            float s = b.height / 1.6f, near = 0, suck = 0;
            for (var k = 0; k < Sips; k++)
            {
                var c = FirstSip + EverySip * k; near = Mathf.Max(near, Up(t, c - 0.6f, c - 0.08f) * (1 - Up(t, c + 0.95f, c + 1.35f)));
                suck = Mathf.Max(suck, Up(t, c - 0.12f, c + 0.02f) * (1 - Up(t, c + 0.85f, c + 0.97f)));
            }
            // 飲み終わって「ぷはー」、それからにっこり
            var sigh = Up(t, LastSip + 1.0f, LastSip + 1.15f) * (1 - Up(t, LastSip + 1.55f, LastSip + 1.8f)); var joy = Up(t, LastSip + 1.5f, LastSip + 1.8f) * (1 - Up(t, DrinkAway - 0.1f, DrinkAway + 0.3f)); var ta = Up(t, Out - 0.2f, Out + 0.1f) * (1 - Up(t, FirstSip - 0.7f, FirstSip - 0.4f));
            var back = 1 - Up(t, Grab + 0.12f, Out) + Up(t, DrinkAway, DrinkAway + 0.62f); var bob = Sin(t * 4.2f) * (joy + 0.7f * ta);
            lean((leaning ? 34 : 0) + 3 * near - 5 * sigh - 2 * joy, 3 * bob);
            o[B.Neck] = X(3 * near - 3 * sigh); o[B.Head] = X(6 * near - 7 * sigh - 2 * joy) * Z(5 * bob);
            var (head, face) = o.Joint(b, B.Head); var lips = head + face * Mouth * s; var chest = o.Joint(b, B.UpperChest).turn;
            var up = Vector3.Slerp(chest * Vector3.up, Vector3.up, near).normalized; var show = (o.Joint(b, B.LeftUpperArm).at + o.Joint(b, B.RightUpperArm).at) / 2 + chest * new Vector3(0, -0.150f + 0.010f * bob, 0.235f) * s; show = AboveKnees(o, b, show, 0.115f); show.y = Mathf.Min(show.y, lips.y - 0.130f * s);     // 顔はかくさない
            Vector3 Way(float x) => Vector3.ProjectOnPlane(chest * new Vector3(-x * 0.42f, 0, 1), up).normalized;
            var at = Vector3.Lerp(show, lips + face * new Vector3(0, 0, 0.010f) * s - Quaternion.LookRotation(Way(1), up) * Tip * s, near);
            Arm(o, false, 1, () => { HoldFrom(o, b, false, back, at, new Vector3(0.75f, -1, -0.1f), up, Way(1), GlassIn); Gestures.Hand(o, false, 30, 0.15f, 0.30f, 0.32f, 0.34f, 0.36f, 25); });
            Arm(o, true, Up(t, Out - 0.35f, Out + 0.1f) * (1 - Up(t, DrinkAway - 0.35f, DrinkAway)), () => { Hold(o, b, true, at, new Vector3(-0.75f, -1, -0.1f), up, Way(-1), GlassIn); Gestures.Hand(o, true, 30, 0.15f, 0.30f, 0.32f, 0.34f, 0.36f, 25); });
            var glad = Mathf.Max(joy, ta);
            return new Look { mood = glad > 0.01f ? ExpressionKey.Happy : ExpressionKey.Relaxed, weight = glad > 0.01f ? 0.8f * glad : 0.5f, glad = Mathf.Max(0.55f * suck, sigh), mouth = 0.45f * sigh, pout = 0.8f * suck };
        }

        // ── 煮干し ── 左手に袋。右手で1匹ずつ出して、2匹は2口で食べ、3匹めは投げて口で受ける
        const float FirstFish = 2.0f, EveryFish = 3.5f, Toss = FirstFish + EveryFish * 2, Free = Toss + 1.55f, Catch = Free + 0.8f, FishAway = Catch + 2.6f, BagIn = 0.056f;
        /// 今の1匹の、始まりからの時刻
        static (int n, float at) Turn(float t) { var n = Mathf.Clamp(Mathf.FloorToInt((t - FirstFish) / EveryFish), 0, 2); return (n, t - FirstFish - EveryFish * n); }
        const float Bite1 = 1.75f, Bite2 = 2.4f;
        static (Vector3 at, Quaternion turn, float size, float cut) Fish(Pose p, BodySize b, float t)
        {
            var s = b.height / 1.6f; var (n, u) = Turn(t); var (at, turn) = Stick(p, b, false); var size = Up(u, 0.62f, 0.80f);
            if (n < 2) return (at, turn, u > Bite2 + 0.03f ? 0 : size, u > Bite1 + 0.03f ? 0.052f : 9);
            if (t > Catch) return (at, turn, 0, 9);
            if (t < Free) return (at, turn, size, 9);
            // 空中。くるくる回って、頭から口へ
            var k = (t - Free) / (Catch - Free); var (head, face) = p.Joint(b, B.Head); var lips = head + face * Mouth * s;
            return (Vector3.Lerp(at, lips, k) + new Vector3(0, 4 * 0.26f * k * (1 - k), 0.10f * Sin(Mathf.PI * k)) * s, Quaternion.Slerp(turn, Quaternion.Euler(180, 0, 0), k) * Quaternion.Euler(0, 0, 360 * (1 - k)), 1, 9);
        }
        static Look Fishes(Pose o, BodySize b, float t, bool leaning, System.Action<float, float> lean)
        {
            var s = b.height / 1.6f; var (n, u) = Turn(t); if (t < FirstFish) u = -1;
            // 袋に手を入れる、出して見せる、口へ
            float dip = Up(u, 0, 0.45f) * (1 - Up(u, 0.62f, 1.0f)), near = 0, open = 0, chew = 0, watch = 0, flick = 0, reach;
            if (n < 2)
            {
                near = Up(u, Bite1 - 0.5f, Bite1 - 0.04f) * (1 - Up(u, Bite2 + 0.12f, Bite2 + 0.5f));
                foreach (var c in new[] { Bite1, Bite2 }) open = Mathf.Max(open, Up(u, c - 0.3f, c - 0.1f) * (1 - Up(u, c, c + 0.09f)));
                chew = Mathf.Max(Up(u, Bite1 + 0.10f, Bite1 + 0.2f) * (1 - Up(u, Bite2 - 0.32f, Bite2 - 0.22f)), Up(u, Bite2 + 0.12f, Bite2 + 0.24f) * (1 - Up(u, Bite2 + 0.9f, Bite2 + 1.05f)));
                reach = Up(u, -0.1f, 0.4f) + (n > 0 ? 1 : 0);
            }
            else
            {
                watch = Up(t, Free - 0.25f, Free + 0.15f) * (1 - Up(t, Catch + 0.05f, Catch + 0.45f)); open = Up(t, Free + 0.1f, Free + 0.4f) * (1 - Up(t, Catch, Catch + 0.09f));
                chew = Up(t, Catch + 0.12f, Catch + 0.25f) * (1 - Up(t, Catch + 1.3f, Catch + 1.5f)); flick = Up(t, Free - 0.12f, Free + 0.06f) - 1.6f * Up(t, Free - 0.5f, Free - 0.2f) * (1 - Up(t, Free - 0.14f, Free));
                reach = 1 - Up(t, Catch + 0.1f, Catch + 0.6f);
            }
            var joy = Up(t, Catch + 1.3f, Catch + 1.6f) * (1 - Up(t, FishAway - 0.1f, FishAway + 0.3f)); var back = 1 - Up(t, Grab + 0.12f, Out) + Up(t, FishAway, FishAway + 0.62f); var bob = Sin(t * 5.2f) * (0.5f * chew + joy);
            var look = Mathf.Max(dip, 0.5f * Up(u, 0.8f, 1.0f) * (1 - near) * (n < 2 ? 1 - Up(u, Bite2, Bite2 + 0.3f) : 1 - Up(t, Free - 0.3f, Free)));
            lean((leaning ? 34 : 0) + 3 * near + 3 * dip - 6 * watch, 2 * bob);
            o[B.Neck] = X(3 * near + 5 * look - 6 * watch); o[B.Head] = X(5 * near + 9 * look - 15 * watch - 3 * joy + 2.2f * chew * Sin(t * 15)) * Y(8 * near - 10 * dip) * Z(-4 * near + 4 * bob);
            var (head, face) = o.Joint(b, B.Head); var lips = head + face * Mouth * s; var chest = o.Joint(b, B.UpperChest).turn; Vector3 L = o.Joint(b, B.LeftUpperArm).at, R = o.Joint(b, B.RightUpperArm).at;
            var bagUp = (chest * new Vector3(0.10f, 1, 0.10f)).normalized; var bag = L + chest * new Vector3(0.045f, -0.200f + 0.008f * bob, 0.235f) * s; var low = bag.y; bag = AboveKnees(o, b, bag, 0.130f); bag.x -= 0.38f * (bag.y - low);     // 高く上げるほど外へよけて、顔をかくさない
            HoldFrom(o, b, true, back, bag, new Vector3(-0.7f, -1, -0.1f), bagUp, chest * new Vector3(0.40f, 0, 1), BagIn); Gestures.Hand(o, true, 30, 0.1f, 0.28f, 0.30f, 0.32f, 0.34f, 25);
            Arm(o, false, reach > 1 ? 1 : reach, () =>
            {
                var bite = new Vector3(-0.66f, 0.56f, -0.50f).normalized; var far = u > Bite1 + 0.35f ? 0.040f : Mathf.Lerp(0.078f, 0.040f, Up(u, Bite1 + 0.1f, Bite1 + 0.35f));
                var show = R + chest * new Vector3(0.02f, -0.090f + 0.10f * flick, 0.255f) * s; var at = Vector3.Lerp(show, lips - bite * far * s, near); at = Vector3.Lerp(at, bag + bagUp * 0.118f * s, dip);
                var stick = Vector3.Slerp(chest * new Vector3(-0.15f, 1, 0.10f).normalized, bite, near); stick = Vector3.Slerp(stick, chest * new Vector3(-0.25f, 0.25f, -1).normalized, dip);
                var fingers = Vector3.Slerp(chest * new Vector3(-0.35f, 0.2f, 1).normalized, new Vector3(-0.55f, 0.3f, 0.8f).normalized, near); fingers = Vector3.Slerp(fingers, chest * new Vector3(-0.6f, -1, 0.1f).normalized, dip);
                Hold(o, b, false, at, new Vector3(Mathf.Lerp(0.7f, 1, Mathf.Max(near, dip)), -1 + 0.6f * dip, -0.15f), stick, fingers);
                p2(o, n == 2 ? Up(t, Free - 0.04f, Free + 0.06f) : 0);
            });
            return new Look
            {
                mood = joy > 0.01f ? ExpressionKey.Happy : ExpressionKey.Relaxed, weight = joy > 0.01f ? 0.75f * joy : 0.55f, glad = 0.95f * chew * (n == 2 ? 1 : 0),
                mouth = Mathf.Max(0.95f * open, chew * (0.10f + 0.10f * Sin(t * 15))), pout = 0.25f * chew,
            };
            // にぎる。投げたあとは、ひらく
            static void p2(Pose o, float loose) { var c = Mathf.Lerp(0.95f, 0.15f, loose); Gestures.Hand(o, false, Mathf.Lerp(-10, 25, loose), Mathf.Lerp(40, 5, loose), c, c, c, c, Mathf.Lerp(38, 5, loose)); }
        }

        // ── 形 ── 頂点の色の a は、1 かじれる物、0 そのままの物、0.75 コップ、0.5 ジュースの面
        /// 輪を順につないで、管にする
        static void Tubes(List<Vector3> v, List<Color> c, List<int> tri, int sides, Color from, Color to, (Vector3 at, float wide, float thick, Quaternion turn)[] rings)
        {
            var first = v.Count;
            for (var r = 0; r < rings.Length; r++)
                for (var i = 0; i < sides; i++)
                {
                    var a = 2 * Mathf.PI * i / sides; var g = rings[r]; var k = Color.Lerp(from, to, r / (rings.Length - 1f)).linear; k.a = from.a;
                    v.Add(g.at + g.turn * new Vector3(Mathf.Cos(a) * g.wide, 0, Mathf.Sin(a) * g.thick)); c.Add(k);
                    if (r == 0) continue;
                    int p = first + (r - 1) * sides + i, q = first + (r - 1) * sides + (i + 1) % sides;
                    tri.AddRange(new[] { p, p + sides, q, q, p + sides, q + sides });
                }
        }
        sealed class Shape
        {
            readonly List<Vector3> v = new List<Vector3>(); readonly List<Color> c = new List<Color>(); readonly List<int> tri = new List<int>();
            public void Tube(int sides, Color from, Color to, params (Vector3, float, float, Quaternion)[] rings) => Tubes(v, c, tri, sides, from, to, rings);
            public Mesh Done(string name) { var m = new Mesh { name = name }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); m.bounds = new Bounds(Vector3.zero, Vector3.one); return m; }
        }
        static (Vector3, float, float, Quaternion) Loop(float y, float wide, float thick, float z = 0) => (new Vector3(0, y, z), wide, thick, Quaternion.identity);
        /// コップの高さ 0.12、口の半径 0.036、底の半径 0.029。シェーダーの数字と合わせる
        static Mesh Glass()
        {
            var g = new Shape(); var wall = new Color(0.80f, 0.90f, 0.95f, 0.75f); var straw = new Color(0.97f, 0.96f, 0.93f, 0);
            g.Tube(28, wall, wall, Loop(-0.060f, 0.0002f, 0.0002f), Loop(-0.060f, 0.0280f, 0.0280f), Loop(-0.057f, 0.0291f, 0.0291f), Loop(0.060f, 0.0360f, 0.0360f));
            g.Tube(28, new Color(0.80f, 0.07f, 0.13f, 0.5f), new Color(0.90f, 0.16f, 0.20f, 0.5f), Loop(0, 1, 1), Loop(0, 0.0002f, 0.0002f));
            // 曲がるストロー。先が口の方(-Z)を向く
            var way = Quaternion.LookRotation(Vector3.forward, new Vector3(0, 0.72f, -0.69f)); var half = Quaternion.Slerp(Quaternion.identity, way, 0.5f);
            g.Tube(10, straw, straw, (new Vector3(0, -0.05f, 0.012f), 0.0042f, 0.0042f, Quaternion.identity), (new Vector3(0, 0.080f, -0.008f), 0.0042f, 0.0042f, Quaternion.identity), (new Vector3(0, 0.086f, -0.012f), 0.0042f, 0.0042f, half), (Tip, 0.0042f, 0.0042f, way), (Tip, 0.0002f, 0.0002f, way));
            return g.Done("Juice");
        }
        /// 煮干し。頭が +Y、しっぽの近くを握る
        static Mesh Sardine() { var g = new Shape(); Sardine(g, Vector3.zero, Quaternion.identity, 1, 1); return g.Done("Niboshi"); }
        static void Sardine(Shape g, Vector3 at, Quaternion turn, float size, float a)
        {
            Color skin = new Color(0.60f, 0.66f, 0.72f, a), dark = new Color(0.40f, 0.46f, 0.54f, a), eye = new Color(0.08f, 0.08f, 0.10f, a), white = new Color(0.95f, 0.93f, 0.85f, a);
            (Vector3, float, float, Quaternion) R(float y, float wide, float thick, float bend = 0) => (at + turn * new Vector3(bend, y, 0) * size, wide * size, thick * size, turn);
            // 干からびて、少し曲がっている
            g.Tube(14, dark, skin, new[] { (-0.022f, 0.0050f), (0f, 0.0085f), (0.025f, 0.0135f), (0.050f, 0.0160f), (0.072f, 0.0155f), (0.088f, 0.0120f), (0.099f, 0.0065f), (0.104f, 0.0004f) }.Select(k => R(k.Item1, k.Item2, k.Item2 * 0.55f, 0.006f * Mathf.Sin(k.Item1 * 30))).ToArray());
            g.Tube(10, dark, dark, R(-0.050f, 0.0165f, 0.0015f), R(-0.044f, 0.0120f, 0.0022f), R(-0.034f, 0.0055f, 0.0032f), R(-0.018f, 0.0050f, 0.0035f));
            for (var i = -1; i <= 1; i += 2) foreach (var (r, d, k) in new[] { (0.0050f, 0.0064f, white), (0.0030f, 0.0074f, eye) })
            {
                var q = turn * Quaternion.Euler(90 * i, 0, 0); var o = at + turn * new Vector3(0.0045f, 0.086f, 0) * size;
                g.Tube(10, k, k, (o, r * size, r * size, q), (o + q * Vector3.up * d * size, r * size, r * size, q), (o + q * Vector3.up * (d + 0.0004f) * size, 0.0001f, 0.0001f, q));
            }
        }
        /// 煮干しの袋。口から頭が3つ出ている。前(+Z)に魚の絵
        static Mesh Bag()
        {
            var g = new Shape(); Color paper = new Color(0.86f, 0.70f, 0.47f, 0), rim = new Color(0.93f, 0.80f, 0.58f, 0), blue = new Color(0.16f, 0.33f, 0.60f, 0), cream = new Color(0.98f, 0.95f, 0.86f, 0), dark = new Color(0.40f, 0.28f, 0.16f, 0);
            g.Tube(20, paper, rim, Loop(-0.068f, 0.0002f, 0.0002f), Loop(-0.068f, 0.040f, 0.026f), Loop(-0.050f, 0.043f, 0.029f), Loop(0.020f, 0.043f, 0.029f), Loop(0.060f, 0.046f, 0.031f), Loop(0.060f, 0.043f, 0.028f), Loop(0.052f, 0.042f, 0.027f));
            g.Tube(20, dark, dark, Loop(0.050f, 0.042f, 0.027f), Loop(0.050f, 0.0002f, 0.0002f));
            g.Tube(20, blue, blue, Loop(0.026f, 0.0442f, 0.0302f), Loop(0.036f, 0.0450f, 0.0308f));
            foreach (var (x, z, lean) in new[] { (-0.020f, 0.004f, 14f), (0.004f, -0.006f, -4f), (0.024f, 0.006f, -18f) }) Sardine(g, new Vector3(x, 0.010f, z), Quaternion.Euler(0, 0, lean), 0.72f, 0);
            // 丸い札と魚の絵
            var flat = Quaternion.Euler(90, 0, 0); (Vector3, float, float, Quaternion) D(float x, float y, float z, float w, float h) => (new Vector3(x, y, z), w, h, flat);
            g.Tube(24, cream, cream, D(0, -0.018f, 0.0230f, 0.0270f, 0.0270f), D(0, -0.018f, 0.0315f, 0.0270f, 0.0270f), D(0, -0.018f, 0.0318f, 0.0002f, 0.0002f));
            g.Tube(18, blue, blue, D(0.004f, -0.018f, 0.0315f, 0.0145f, 0.0070f), D(0.004f, -0.018f, 0.0328f, 0.0145f, 0.0070f), D(0.004f, -0.018f, 0.0330f, 0.0002f, 0.0002f));
            g.Tube(3, blue, blue, D(-0.0135f, -0.018f, 0.0315f, 0.0095f, 0.0095f), D(-0.0135f, -0.018f, 0.0328f, 0.0095f, 0.0095f), D(-0.0135f, -0.018f, 0.0330f, 0.0002f, 0.0002f));
            return g.Done("Bag");
        }
    }
}
