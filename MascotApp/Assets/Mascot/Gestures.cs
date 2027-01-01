using System.Collections.Generic;
using System.Linq;
using UniVRM10;
using UnityEngine;
using B = UnityEngine.HumanBodyBones;
using static Mascot.Pose;
using Random = UnityEngine.Random;

namespace Mascot
{
    public enum Gesture { Yawn, Stretch, Wave, Kiss, Thumb, ThumbWink, FingerHeart, BothHeart, Banzai, Snack }

    /// しぐさの間の顔
    public struct Look { public ExpressionKey mood; public float weight, closed, wink, mouth, pout, glad; }      // glad は、にっこりした形で目を閉じる度合い

    /// しぐさ。立っている姿や座っている姿の上に、上半身の動きを重ねる
    public static class Gestures
    {
        static float Sin(float v) => Mathf.Sin(v);
        /// a から b へ、なめらかに 0→1
        static float Up(float t, float a, float b) => Ease((t - a) / (b - a));
        public static float Length(Gesture g) => g == Gesture.Snack ? Snack.Length : g == Gesture.Yawn ? 3.8f : g == Gesture.Stretch ? 4.6f : g == Gesture.Wave ? 3.2f : g == Gesture.Kiss ? 3.4f : g == Gesture.Banzai ? 2.9f : g == Gesture.BothHeart ? 3.4f : 3f;
        /// ハートが出る時刻。出ないものは負
        public static float HeartAt(Gesture g) => g == Gesture.Kiss ? 1.45f : g == Gesture.FingerHeart ? 0.75f : g == Gesture.BothHeart ? 0.85f : -1;

        static readonly Pose over = new Pose();
        /// 指を曲げる。thumb は手のひらから開く角度、あとは人差し指から小指までの曲げ具合(1で握る)
        public static void Hand(Pose p, bool left, float thumb, float bend, float index, float middle, float ring, float little, float tuck = 0)
        {
            var s = left ? 1f : -1f; var first = (int)(left ? B.LeftThumbProximal : B.RightThumbProximal);
            p.q[first] = X(tuck) * Y(s * thumb); p.q[first + 1] = Y(-s * bend); p.q[first + 2] = Y(-s * bend);
            var c = new[] { index, middle, ring, little };
            for (var f = 0; f < 4; f++) { p.q[first + 3 + f * 3] = Z(s * 78 * c[f]); p.q[first + 4 + f * 3] = Z(s * 92 * c[f]); p.q[first + 5 + f * 3] = Z(s * 55 * c[f]); }
        }

        /// 両手をにぎる。親指は、にぎった指の上へたたむ
        public static void Fist(Pose p)
        {
            p.Fingers(3.1f);
            for (var i = 0; i < 2; i++)
            {
                var k = i == 0 ? 1f : -1f; var thumb = (int)(i == 0 ? B.LeftThumbProximal : B.RightThumbProximal);
                p.q[thumb] = Z(38 * k) * Y(-38 * k); p.q[thumb + 1] = Y(-42 * k); p.q[thumb + 2] = Y(-38 * k);
            }
        }

        public static Look Apply(Pose p, BodySize b, Gesture g, float t, bool seated, bool leaning = false)
        {
            var s = b.height / 1.6f; var end = Length(g);
            var w = Up(t, 0, 0.45f) * (1 - Up(t, end - 0.55f, end));
            var look = new Look { mood = ExpressionKey.Relaxed, weight = 0.6f * w };
            var o = over;
            System.Array.Copy(p.q, o.q, p.q.Length); o.hips = p.hips; o.view = p.view;
            // 見る人の方へ、体を少し向ける
            o.yaw = p.yaw * 0.35f;
            Vector3 Shoulder(bool left) => o.Joint(b, left ? B.LeftUpperArm : B.RightUpperArm).at;
            var arm = Vector3.Distance(b.rest[(int)B.LeftUpperArm].Value, b.rest[(int)B.LeftLowerArm].Value) + Vector3.Distance(b.rest[(int)B.LeftLowerArm].Value, b.rest[(int)B.LeftHand].Value);
            // 座っているときに反りすぎると、髪が顔にかぶる
            var bow = leaning ? -0.8f : seated ? 0.3f : 1;
            void Lean(float x, float z) { o[B.Spine] = p[B.Spine] * X(x * 0.4f) * Z(z * 0.4f); o[B.Chest] = p[B.Chest] * X(x * 0.35f) * Z(z * 0.35f); o[B.UpperChest] = p[B.UpperChest] * X(x * 0.25f) * Z(z * 0.25f); }

            switch (g)
            {
                case Gesture.Yawn:
                {
                    // 大きく吸って、口をおおう
                    var open = Up(t, 0.45f, 1.3f) * (1 - Up(t, 2.3f, 2.9f));
                    Lean(-9 * bow * open + 5 * Up(t, 2.5f, 3.1f), 0);
                    o[B.Neck] = X(-4 * bow * open); o[B.Head] = X(-11 * bow * open + 5 * Up(t, 2.5f, 3)) * Z(5 * open);
                    var (at, turn) = o.Joint(b, B.Head);
                    o.ReachArm(b, false, at + turn * new Vector3(0.085f, -0.085f, 0.135f) * s, new Vector3(0.8f, -1, 0.1f), turn * new Vector3(-1, 0.45f, 0.05f), turn * new Vector3(-0.1f, 0.1f, -1));
                    Hand(o, false, 5, 5, 0.12f, 0.12f, 0.14f, 0.16f);
                    look.weight = 0; look.closed = Mathf.Max(open, 0.45f * w); look.mouth = open;
                    break;
                }
                case Gesture.Stretch:
                {
                    var pull = Up(t, 0.5f, 1.5f) * (1 - Up(t, 3.2f, 3.8f));
                    Lean(-11 * bow * pull, 9 * Sin((t - 1.4f) * 2.6f) * pull);
                    o[B.LeftShoulder] = Z(-14 * pull); o[B.RightShoulder] = Z(14 * pull);
                    o[B.Neck] = X(-3 * bow * pull); o[B.Head] = X(-9 * bow * pull);
                    var mid = (Shoulder(true) + Shoulder(false)) / 2; var up = o.Joint(b, B.UpperChest).turn;
                    for (var i = 0; i < 2; i++)
                    {
                        var left = i == 0; var x = left ? -1f : 1f;
                        // 頭の大きい子は、手を組まずに、頭の外を通して斜め上へ伸ばす。着物の子も、袖で顔が隠れないように同じにする
                        var wide = b.kimono ? 1 : b.BigHead;
                        var wrist = Vector3.Lerp(mid + up * new Vector3(x * 0.055f * s, arm * Mathf.Lerp(0.80f, 0.94f, pull), 0.02f * s), Shoulder(left) + up * new Vector3(x * arm * Mathf.Lerp(0.74f, 0.62f, pull), arm * Mathf.Lerp(0.42f, 0.76f, pull), 0.02f * s), wide);
                        o.ReachArm(b, left, wrist, new Vector3(x, 0, -0.1f), up * Vector3.Lerp(new Vector3(-x, 0.25f, 0), new Vector3(x * 0.35f, 1, 0), wide), up * Vector3.Lerp(Vector3.up, new Vector3(-x * 0.3f, 0, 1), wide));
                        Hand(o, left, 10, 5, 0.3f, 0.3f, 0.3f, 0.3f);
                    }
                    if (!seated) Tiptoe(o, b, 0.035f * pull * s, pull);
                    look.weight = 0.4f * w; look.closed = pull; look.mouth = 0.25f * pull;
                    break;
                }
                case Gesture.Wave:
                {
                    var swing = Sin((t - 0.35f) * 11);
                    Lean(0, 3);
                    o[B.Head] = Z(-6) * X(-2);
                    o.ReachArm(b, false, Shoulder(false) + new Vector3(0.20f + 0.035f * swing, 0.17f, 0.13f) * s, new Vector3(0.9f, -1, 0), new Vector3(0.42f * swing, 1, 0.05f), Vector3.forward);
                    Hand(o, false, 12, 0, 0.03f, 0.02f, 0.03f, 0.06f);
                    break;
                }
                case Gesture.Kiss:
                {
                    var fling = Up(t, 1.2f, 1.6f);
                    Lean(4 * (1 - fling) - 2 * fling, 0);
                    o[B.Head] = X(3 * (1 - fling) - 4 * fling) * Z(-7 * fling);
                    var (at, turn) = o.Joint(b, B.Head);
                    var lips = at + turn * new Vector3(0.035f, -0.125f, 0.135f) * s; var away = Shoulder(false) + new Vector3(0.06f, 0.0f, 0.38f) * s;
                    o.ReachArm(b, false, Vector3.Lerp(lips, away, fling), new Vector3(0.7f, -1, 0.1f), Vector3.Slerp(turn * new Vector3(-0.25f, 1, -0.05f), new Vector3(0.25f, 0.45f, 1), fling), Vector3.Slerp(turn * Vector3.back, new Vector3(-0.1f, 1, -0.4f), fling));
                    Hand(o, false, 8, 4, 0.08f, 0.08f, 0.12f, 0.16f);
                    var kiss = Up(t, 0.4f, 0.7f) * (1 - Up(t, 1.35f, 1.6f));
                    look.closed = kiss; look.pout = 0.8f * kiss; look.weight = 0.7f * w * (1 - kiss); look.wink = Up(t, 1.55f, 1.7f) * (1 - Up(t, 2.5f, 2.7f));
                    break;
                }
                case Gesture.Thumb:
                case Gesture.ThumbWink:
                {
                    var punch = Up(t, 0.15f, 0.5f) + 0.12f * Sin(Mathf.PI * Mathf.Clamp01((t - 0.4f) / 0.3f));
                    Lean(2, 3);
                    o[B.Head] = Z(-7) * X(1);
                    o.ReachArm(b, false, Shoulder(false) + new Vector3(0.19f, 0.0f, 0.16f + 0.10f * punch) * s, new Vector3(0.8f, -1, -0.2f), new Vector3(-0.62f, 0.02f, 0.78f), new Vector3(-0.78f, 0, -0.62f));
                    Hand(o, false, 42, -4, 1, 1, 1, 1);
                    look.weight = 0.75f * w; if (g == Gesture.ThumbWink) look.wink = Up(t, 0.6f, 0.75f) * (1 - Up(t, 2.1f, 2.3f));
                    break;
                }
                case Gesture.FingerHeart:
                {
                    Lean(1, 5);
                    o[B.Head] = Z(-10) * X(1);
                    o.ReachArm(b, false, Shoulder(false) + new Vector3(0.09f, 0.03f + 0.008f * Sin(t * 6), 0.20f) * s, new Vector3(0.7f, -1, 0), new Vector3(-0.25f, 1, 0.12f), new Vector3(0.1f, -0.1f, 1));
                    Hand(o, false, 0, 18, 0.42f, 0.95f, 1, 1, 30);
                    look.weight = 0.7f * w; look.wink = Up(t, 0.65f, 0.8f) * (1 - Up(t, 2.1f, 2.3f));
                    break;
                }
                case Gesture.BothHeart:
                {
                    var push = 0.02f * Sin(t * 5);
                    Lean(2, 3 * Sin(t * 2.5f));
                    o[B.Head] = Z(6 * Sin(t * 2.5f));
                    var mid = (Shoulder(true) + Shoulder(false)) / 2;
                    for (var i = 0; i < 2; i++)
                    {
                        var left = i == 0; var x = left ? -1f : 1f;
                        o.ReachArm(b, left, mid + new Vector3(x * 0.098f, -0.105f, 0.29f + push) * s, new Vector3(x, -0.7f, -0.1f), new Vector3(-x * 0.10f, 1, 0.05f), new Vector3(-x, -0.10f, 0.25f));
                        Hand(o, left, 5, 0, 0.36f, 0.36f, 0.38f, 0.40f, 40);
                    }
                    look.weight = 0.75f * w;
                    break;
                }
                case Gesture.Snack:
                    // スカートの子が、ひざを立てたまま正面を向かないように、後ろに手をつく座り方では向きを変えない
                    if (leaning && Snack.Kind == "juice") o.yaw = p.yaw;
                    look = Snack.Eat(o, b, t, leaning, Lean); look.weight *= w;
                    break;
                case Gesture.Banzai:
                {
                    // 2回とぶ
                    var k = Mathf.Clamp(t - 0.35f, 0, 1.9f) / 0.95f; var n = k < 2 ? Mathf.Repeat(k, 1) : 0;
                    var dip = Sin(Mathf.PI * Mathf.Clamp01(n / 0.3f)) + 0.5f * Sin(Mathf.PI * Mathf.Clamp01((n - 0.86f) / 0.14f));
                    var a = Mathf.Clamp01((n - 0.26f) / 0.62f); var air = 4 * a * (1 - a);
                    o.hips = p.hips + new Vector3(0, -0.085f * dip + 0.24f * air, 0) * s;
                    Lean(7 * dip - 6 * air, 0);
                    o[B.Head] = X(-7 * air + 3 * dip);
                    for (var i = 0; i < 2; i++)
                    {
                        var left = i == 0; var x = left ? -1f : 1f;
                        var raise = 1 - 0.35f * dip;
                        o.ReachArm(b, left, Shoulder(left) + new Vector3(x * 0.15f * s, arm * 0.90f * raise, 0.03f * s), new Vector3(x, 0, 0.1f), new Vector3(x * 0.25f, 1, 0), Vector3.forward);
                        Hand(o, left, 15, 0, 0.03f, 0.03f, 0.03f, 0.05f);
                        var floor = -(b.hipY - b.ankleY) - o.hips.y;
                        o.Leg(b, left, new Vector3(-x * 0.01f * s, Mathf.Max(floor, -(b.hipY - b.ankleY) * (1 - (left ? 0.10f : 0.20f) * air)), -0.10f * air * s), 38 * air, 3);
                    }
                    look.weight = 1.0f * w;
                    break;
                }
            }
            for (var i = 0; i < p.q.Length; i++) p.q[i] = Quaternion.Slerp(p.q[i], o.q[i], w);
            p.hips = Vector3.Lerp(p.hips, o.hips, w); p.yaw = Mathf.Lerp(p.yaw, o.yaw, w);
            return look;
        }
        /// かかとを上げる
        static void Tiptoe(Pose o, BodySize b, float up, float k)
        {
            var hips = o.hips; o.hips = hips + new Vector3(0, up, 0);
            for (var i = 0; i < 2; i++)
            {
                var x = i == 0 ? -1f : 1f;
                o.Leg(b, i == 0, new Vector3(-o.hips.x - x * 0.018f, -(b.hipY - b.ankleY) - o.hips.y + up, 0), 24 * k, 5);
            }
        }
    }

    public partial class Actor
    {
        Gesture? gesture; float gestureAt, nextFidget = 40; bool heartDone; Look face;
        bool Gesturing => gesture.HasValue && (state == State.Stand || state == State.Sit);

        /// 今の姿勢のまま、しぐさをする。寝転がっているときは起き上がってから
        public bool Do(Gesture g)
        {
            if (state != State.Stand && state != State.Sit || g == Gesture.Snack && !HasSnack) return false;
            if (Lying || lieNext.HasValue || g == Gesture.Banzai && state == State.Sit) { wish = () => Do(g); GetUp("しぐさ"); return true; }
            // 同じしぐさを、その子だけの動きで持っていれば、そちらを使う
            if (state == State.Stand && DoOwn(Talk.Gestures.First(k => k.Value == g).Key)) return true;
            if (playingClip != null) { sign = null; Change(null); }
            gesture = g; gestureAt = now; heartDone = false;
            return true;
        }
        void Gesturize()
        {
            if (settings.calm && now > nextFidget)
            {
                nextFidget = now + Random.Range(60f, 130f);
                if (state == State.Stand && !menu && !Talking && gesture == null && sign == null && own.idle.Length > 0) DoOwn(own.idle[Random.Range(0, own.idle.Length)]);
            }
            else if (gesture == null && now > nextFidget && !menu && (state == State.Stand || state == State.Sit && !Lying && !lieNext.HasValue && rise == null))
            {
                nextFidget = now + Random.Range(45f, 130f);
                var r = Random.value;
                if (HasSnack && Random.value < 0.35f) { Do(Gesture.Snack); return; }
                // ふだんは、あくびや伸びを多めに
                Do(r < 0.3f ? Gesture.Yawn : r < 0.55f ? Gesture.Stretch : (Gesture)Random.Range(2, state == State.Stand ? 9 : 8));
            }
            if (!Gesturing) { gesture = null; return; }
            var t = now - gestureAt; var g = gesture.Value;
            if (t > Gestures.Length(g)) { gesture = null; nextFidget = Mathf.Max(nextFidget, now + 30); return; }
            nextStroll = Mathf.Max(nextStroll, now + 1); sitUntil = Mathf.Max(sitUntil, now + 1);
            face = Gestures.Apply(target, Size, g, t, state == State.Sit, state == State.Sit && sitting == Seat.Back);
            if (g == Gesture.Snack) Carry(t);
            if (!heartDone && Gestures.HeartAt(g) > 0 && t > Gestures.HeartAt(g)) { heartDone = true; AddHeart(g); }
        }

        // ── ハート ──
        class Mark { public GameObject go; public float born, size; public Vector3 at, way; }
        readonly List<Mark> marks = new List<Mark>();
        Mesh heart;
        void AddHeart(Gesture g)
        {
            var s = Size.height / 1.6f; var (l, _) = target.Joint(Size, HumanBodyBones.LeftHand); var (r, turn) = target.Joint(Size, HumanBodyBones.RightHand);
            var at = g == Gesture.BothHeart ? (l + r) / 2 + new Vector3(0, 0.072f, -0.05f) * s : g == Gesture.FingerHeart ? r + new Vector3(-0.045f, 0.155f, 0.05f) * s : r + new Vector3(-0.03f, 0.06f, 0.12f) * s;
            var go = new GameObject("Heart"); heart ??= HeartMesh();
            go.AddComponent<MeshFilter>().mesh = heart;
            go.AddComponent<MeshRenderer>().material = new Material(Shader.Find("Mascot/Hole")) { color = new Color(1, 0.16f, 0.30f, 1) };
            marks.Add(new Mark { go = go, born = now, at = Pose.Y(target.yaw) * at, size = (g == Gesture.BothHeart ? 0.068f : 0.042f) * s, way = g == Gesture.Kiss ? new Vector3(0.10f, 0.34f, 0.25f) * s : new Vector3(0, g == Gesture.BothHeart ? 0 : 0.06f, 0) * s });
        }
        void Hearts(Vector3 root)
        {
            for (var i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i]; var t = now - m.born;
                if (t > 1.7f || state != State.Stand && state != State.Sit) { Destroy(m.go); marks.RemoveAt(i); continue; }
                var pop = Pose.Ease(t / 0.18f) * (1 + 0.35f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.32f)) + 0.08f * Mathf.Sin(t * 9)) * (1 - Pose.Ease((t - 1.35f) / 0.35f));
                m.go.transform.position = root + m.at + m.way * Pose.Ease(t / 1.6f) + new Vector3(0.012f * Mathf.Sin(t * 6), 0, 0);
                m.go.transform.localScale = Vector3.one * (m.size * Mathf.Max(0.001f, pop));
            }
        }
        static Mesh HeartMesh()
        {
            const int n = 40; var v = new Vector3[n + 1]; var tri = new int[n * 3];
            for (var i = 0; i < n; i++)
            {
                var a = 2 * Mathf.PI * i / n; var x = 16 * Mathf.Pow(Mathf.Sin(a), 3); var y = 13 * Mathf.Cos(a) - 5 * Mathf.Cos(2 * a) - 2 * Mathf.Cos(3 * a) - Mathf.Cos(4 * a);
                v[i + 1] = new Vector3(x / 16, y / 16, 0);
                tri[i * 3] = 0; tri[i * 3 + 1] = i + 1; tri[i * 3 + 2] = (i + 1) % n + 1;
            }
            return new Mesh { vertices = v, triangles = tri };
        }
    }
}
