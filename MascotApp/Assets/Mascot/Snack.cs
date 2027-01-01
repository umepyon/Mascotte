using System.Collections.Generic;
using System.Linq;
using UniVRM10;
using UnityEngine;
using B = UnityEngine.HumanBodyBones;
using static Mascot.Pose;

namespace Mascot
{
    /// 好物を食べる動き。character.json の snack に書いてある子だけがする。今あるのは squid(イカ焼き)、juice(赤いジュース)、niboshi(煮干し)。
    /// イカ焼きは、背中の方から両手に1本ずつ出して、かわりばんこにかじり、串だけになったら背中へしまう
    public static partial class Snack
    {
        static float Sin(float v) => Mathf.Sin(v);
        static float Up(float t, float a, float b) => Ease((t - a) / (b - a));

        const int Bites = 6;                                        // 左右で3口ずつ
        const float Grab = 0.72f, Out = 1.6f, First = 2.75f, Every = 1.3f, Last = First + Every * (Bites - 1), Away = Last + 2.3f;
        const float SquidLength = Away + 1.45f;
        /// 両手に持ち終わった時刻。スキップは、ここまで動いてから始め、着いたらここから続ける
        public const float Held = 1.75f;

        /// かじったあとに残る高さ(握った所から、メートル)と、口に当てる高さ
        static readonly float[] cuts = { 9, 0.243f, 0.180f, 0 }, bitesAt = { 0.272f, 0.208f, 0.140f };
        /// その時刻の、見せる大きさと、左右それぞれの残り
        static (float show, float left, float right) At(float t)
        {
            var n = Mathf.Clamp(Mathf.FloorToInt((t - First - 0.03f) / Every) + 1, 0, Bites);
            return (Up(t, Grab - 0.14f, Grab + 0.1f) * (1 - Up(t, Away + 0.62f, Away + 0.82f)), cuts[n / 2], cuts[(n + 1) / 2]);
        }

        /// 串をにぎった手。fist はにぎった所、stick は串の先の向き、fingers は手の甲の先の向き
        public static void Hold(Pose p, BodySize b, bool left, Vector3 fist, Vector3 elbow, Vector3 stick, Vector3 fingers, float thick = GripIn)
        {
            stick = stick.normalized; fingers = Vector3.ProjectOnPlane(fingers, stick).normalized;
            var palm = left ? Vector3.Cross(stick, fingers) : Vector3.Cross(fingers, stick);
            p.ReachArm(b, left, fist - (fingers * GripOut + palm * thick) * (b.height / 1.6f), elbow, fingers, palm);
        }
        const float GripOut = 0.074f, GripIn = 0.026f;
        /// 手首の位置と向きから、串の位置と向きを出す。串は手の親指の側へ伸びる
        public static (Vector3 at, Quaternion turn) Stick(Pose p, BodySize b, bool left, float thick = GripIn)
        {
            var (at, turn) = p.Joint(b, left ? B.LeftHand : B.RightHand); var f = left ? Vector3.left : Vector3.right;
            return (at + turn * (f * GripOut + Vector3.down * thick) * (b.height / 1.6f), turn * Quaternion.LookRotation(f, Vector3.forward));
        }

        /// o に、食べる姿を重ねる。lean は上体を足す角度
        static Look EatSquid(Pose o, BodySize b, float t, bool leaning, System.Action<float, float> lean)
        {
            float s = b.height / 1.6f, near = 0, side = 0, open = 0, chew = 0; var to = new float[2];
            for (var k = 0; k < Bites; k++)
            {
                var c = First + Every * k; var hand = k % 2 == 0 ? 1 : 0; var x = hand == 0 ? -1f : 1f;
                var m = Up(t, c - 0.5f, c - 0.04f) * (1 - Up(t, c + 0.14f, c + 0.55f));
                to[hand] = Mathf.Max(to[hand], m); near = Mathf.Max(near, m); side += x * m;
                open = Mathf.Max(open, Up(t, c - 0.34f, c - 0.1f) * (1 - Up(t, c, c + 0.09f)));
                chew = Mathf.Max(chew, Up(t, c + 0.12f, c + 0.24f) * (1 - Up(t, c + (k == Bites - 1 ? 1.15f : 0.78f), c + (k == Bites - 1 ? 1.35f : 0.92f))));
            }
            var joy = Up(t, Last + 0.8f, Last + 1.2f) * (1 - Up(t, Away - 0.1f, Away + 0.3f)); var ta = Up(t, Out - 0.2f, Out + 0.1f) * (1 - Up(t, First - 0.6f, First - 0.3f));
            // 背中にあるときは1
            var back = 1 - Up(t, Grab + 0.12f, Out) + Up(t, Away, Away + 0.62f); var bob = Sin(t * 5.2f) * (chew * 0.5f + joy + ta * 0.6f);
            lean((leaning ? 34 : 0) + 4 * near - 3 * joy, 2.5f * bob);
            o[B.Neck] = X(3 * near); o[B.Head] = X(5 * near - 4 * joy + 2.2f * chew * Sin(t * 15)) * Y(10 * side) * Z(-5 * side + 4 * bob);
            var (head, face) = o.Joint(b, B.Head); var lips = head + face * Mouth * s; var chest = o.Joint(b, B.UpperChest).turn; var (waist, hip) = o.Joint(b, B.Spine);
            var state = At(t);
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f; var m = to[i]; var n = Mathf.Clamp(System.Array.IndexOf(cuts, left ? state.left : state.right), 0, 2);
                // 手を戻す間は、かじる前の高さのままにして、手がとばないようにする
                if (n > 0 && Mathf.Repeat(t - First + Every * (left ? 1 : 0), Every * 2) < 0.6f && t > First) n--; else if (t > Last + 0.03f - (left ? 0 : Every)) n = 2;
                var bite = new Vector3(-x * 0.66f, 0.56f, -0.50f).normalized;
                var show = o.Joint(b, left ? B.LeftUpperArm : B.RightUpperArm).at + chest * new Vector3(x * 0.085f, -0.105f + 0.012f * bob * x, 0.235f) * s;
                var fist = Vector3.Lerp(show, lips - bite * bitesAt[n] * s, m); var stick = Vector3.Slerp(chest * new Vector3(x * 0.30f, 1, 0.10f).normalized, bite, m);
                var fingers = Vector3.Slerp(chest * new Vector3(-x * 0.25f, 0.2f, 1).normalized, new Vector3(-x * 0.55f, 0.3f, 0.8f).normalized, m); var elbow = new Vector3(x * Mathf.Lerp(0.7f, 1, m), -1, -0.15f);
                // 背中へは、体の横を回っていく
                var round = Sin(Mathf.PI * back) * new Vector3(x * 0.13f, 0, 0) * s;
                fist = Vector3.Lerp(fist, waist + hip * new Vector3(x * 0.075f, 0.11f, -0.155f) * s, back) + round;
                stick = Vector3.Slerp(stick, hip * new Vector3(-x * 0.15f, 1, 0), back); fingers = Vector3.Slerp(fingers, hip * new Vector3(-x, 0, -0.25f).normalized, back);
                Hold(o, b, left, fist, Vector3.Slerp(elbow.normalized, new Vector3(x, -0.35f, -0.7f).normalized, back), stick, fingers);
            }
            Gestures.Fist(o);
            return new Look
            {
                mood = joy + ta > 0.01f ? ExpressionKey.Happy : ExpressionKey.Relaxed, weight = joy + ta > 0.01f ? 0.75f * Mathf.Max(joy, ta) : 0.6f,
                glad = 0.95f * chew * Up(t, Last, Last + 0.3f), mouth = Mathf.Max(0.95f * open, chew * (0.10f + 0.10f * Sin(t * 15))), pout = 0.25f * chew,
            };
        }
        static readonly Vector3 Mouth = new Vector3(0, 0.004f, 0.108f);         // 頭の骨から見た口

        // ── 形 ──
        /// 串つきのイカ焼き。にぎる所が原点で、+Y が先、+Z が平たい面の向き
        static Mesh Squid()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var tri = new List<int>();
            Color body = new Color(0.86f, 0.47f, 0.20f), tip = new Color(0.74f, 0.32f, 0.14f), leg = new Color(0.70f, 0.27f, 0.13f), wood = new Color(0.87f, 0.72f, 0.48f, 0);
            void Tube(int sides, Color from, Color to, params (Vector3 at, float wide, float thick, Quaternion turn)[] rings) => Tubes(v, c, tri, sides, from, to, rings);
            (Vector3, float, float, Quaternion) Ring(float y, float wide, float thick) => (new Vector3(0, y, 0), wide, thick, Quaternion.identity);
            Tube(8, wood, wood, Ring(-0.075f, 0.0002f, 0.0002f), Ring(-0.0745f, 0.0036f, 0.0036f), Ring(0.262f, 0.0034f, 0.0034f), Ring(0.274f, 0.0002f, 0.0002f));
            // 胴。下が口で、先がとがる
            var shape = new[] { (0f, 0.010f), (0.01f, 0.0265f), (0.12f, 0.0305f), (0.35f, 0.0325f), (0.55f, 0.0300f), (0.72f, 0.0235f), (0.85f, 0.0155f), (0.94f, 0.0080f), (1f, 0.0005f) };
            Tube(20, body, tip, shape.Select(k => Ring(0.118f + 0.187f * k.Item1, k.Item2, k.Item2 * 0.62f)).ToArray());
            // えんぺら(三角のひれ)
            var fin = new[] { (0f, 0.022f), (0.10f, 0.036f), (0.32f, 0.059f), (0.42f, 0.063f), (0.52f, 0.059f), (0.75f, 0.035f), (0.93f, 0.012f), (1f, 0.0005f) };
            Tube(20, body, tip, fin.Select(k => Ring(0.212f + 0.098f * k.Item1, k.Item2, 0.0052f * (1 - 0.5f * k.Item1))).ToArray());
            // 頭と足。足は外へ広がって、先がくるんと上を向く
            Tube(14, leg, leg, Ring(0.080f, 0.0005f, 0.0005f), Ring(0.084f, 0.013f, 0.010f), Ring(0.098f, 0.0195f, 0.014f), Ring(0.112f, 0.018f, 0.013f), Ring(0.124f, 0.012f, 0.009f));
            for (var i = 0; i < 8; i++)
            {
                var a = 2 * Mathf.PI * (i + 0.5f) / 8; var away = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a) * 0.62f); var rings = new List<(Vector3, float, float, Quaternion)>(); var at = new Vector3(0, 0.092f, 0) + away * 0.011f;
                for (var r = 0; r <= 8; r++)
                {
                    var k = r / 8f; var bend = Mathf.Lerp(-62, 58 + 14 * Mathf.Sin(i * 2.4f), k * k) * Mathf.Deg2Rad; var way = away.normalized * Mathf.Cos(bend) + Vector3.up * Mathf.Sin(bend);
                    rings.Add((at, Mathf.Lerp(0.0062f, 0.0024f, k) * (r == 8 ? 0.1f : 1), Mathf.Lerp(0.0062f, 0.0024f, k) * (r == 8 ? 0.1f : 1), Quaternion.FromToRotation(Vector3.up, way))); at += way * 0.0068f;
                }
                Tube(7, leg, tip, rings.ToArray());
            }
            var m = new Mesh { name = "Squid" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }

    public partial class Actor
    {
        /// 食べる動きのある子だけ、メニューと会話の合図に足す
        string SnackSign => Snack.Signs.TryGetValue(settings.snack ?? "", out var n) ? n : "";
        public const string SnackAsk = "イカ焼きを持ってスキップ";
        bool HasSnack => SnackSign != "";
        /// 持ってスキップするのは、イカ焼きだけ
        bool SnackSkips => settings.snack == "squid";
        void LoadSnack()
        {
            foreach (var n in Snack.Signs.Values) Talk.Gestures.Remove(n);
            if (HasSnack) { Snack.Kind = settings.snack; Talk.Gestures[SnackSign] = Gesture.Snack; }
            foreach (var g in props) if (g != null) Destroy(g); props = new GameObject[0]; snackShow = snackSize = 0;
            if (gesture == Gesture.Snack) gesture = null;
            Talk.Asks = Talk.Asks.Where(a => a != SnackAsk).Concat(SnackSkips ? new[] { SnackAsk } : new string[0]).ToArray();
            signs = commonSigns.Concat(HasSnack ? new[] { SnackSign } : new string[0]).Append("‹  もどる").ToArray(); mySigns = null;
            walks = commonWalks.Concat(SnackSkips ? new[] { SnackAsk } : new string[0]).Append("‹  もどる").ToArray();
        }

        // ── 手に持つ ──
        GameObject[] props = { }; float snackShow, snackSize, snackAt;
        void Carry(float t) { snackShow = Snack.Show(t); snackAt = t; }
        void PlaceSnack(float dt)
        {
            // 途中でつままれたときなどは、すっと小さくして消す
            snackSize = snackShow > 0 ? snackShow : Mathf.MoveTowards(snackSize, 0, dt / 0.15f); snackShow = 0;
            if (snackSize <= 0 && props.Length == 0) return;
            if (props.Length == 0) props = Snack.Make();
            for (var i = 0; i < props.Length; i++)
            {
                var (at, turn, size, cut) = Snack.Place(shown, Size, snackAt, i); size *= snackSize; var r = body.root;
                props[i].SetActive(size > 0.01f); if (size <= 0.01f) continue;
                props[i].transform.SetPositionAndRotation(r.position + r.rotation * at, r.rotation * turn); props[i].transform.localScale = Vector3.one * (size * Size.height / 1.6f);
                props[i].GetComponent<MeshRenderer>().material.SetFloat("_Cut", cut);
            }
        }
    }
}
