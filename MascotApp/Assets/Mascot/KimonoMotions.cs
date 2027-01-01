using UnityEngine;
using B = UnityEngine.HumanBodyBones;
using static Mascot.Pose;

namespace Mascot
{
    /// 着物の動き。すそを割らないように、小股で歩き、跳ねず、床では正座する。character.json の wear が kimono の子だけ
    public static class KimonoMotions
    {
        static float Sin(float v) => Mathf.Sin(v);

        // ── 小股で歩く ──
        const float Cycle = 0.94f;              // 左右1歩ずつにかかる秒数
        const float Ground = 0.64f;             // 足が地面についている割合
        const float Push = 14;                  // 蹴るときに、かかとを上げる角度
        /// 「退屈そうに歩く」で、右足が前に出たところで立ち止まるまでの秒数
        public const float Strut = 1.88f * Cycle;
        /// 足の裏の長さ(メートル)。1歩の幅にする
        static float Sole(BodySize b) => 0.124f * b.height;
        static float Reach(BodySize b) => Ground * Sole(b);
        /// 1秒に進む距離(メートル)。地面についた足がすべらない速さ
        public static float WalkSpeed(BodySize b) => 2 * Sole(b) / Cycle * Sin(Motions.WalkYaw * Mathf.Deg2Rad);

        /// 足首の前後と高さ、つま先の下がる角度。つま先は低いまま、すり足ぎみに出す
        static Vector3 Step(BodySize b, float p)
        {
            p -= Mathf.Floor(p);
            var reach = Reach(b);
            Vector2 Tip(float deg)
            {
                float c = Mathf.Cos(deg * Mathf.Deg2Rad), n = Sin(deg * Mathf.Deg2Rad);
                return new Vector2(b.toe.x * (1 - c) + b.toe.y * n, b.toe.x * n - b.toe.y * (1 - c));
            }
            if (p < Ground)
            {
                float k = p / Ground, up = Push * Mathf.Pow(Mathf.Max(0, (k - 0.6f) / 0.4f), 1.6f);
                var a = Tip(up);
                return new Vector3(reach * (1 - 2 * k) + a.x, a.y, up);
            }
            float j = (p - Ground) / (1 - Ground), e = Ease(j);
            var w = Tip(Push);
            return new Vector3((-reach + w.x) * (1 - e) + reach * e, w.y * (1 - Ease(j / 0.7f)) + 0.026f * b.Leg * Sin(Mathf.PI * j), Push * (1 - Ease(j / 0.6f)));
        }

        /// 腰から下と背すじ。腕は、呼んだ側で決める
        static void Glide(Pose p, BodySize b, float t, bool right)
        {
            var phase = t / Cycle; var w = 2 * Mathf.PI * phase;
            float twist = 2.5f * Mathf.Cos(w), sway = Sin(w - 0.2f), scale = b.height / 1.6f;
            p.yaw = right ? -Motions.WalkYaw : Motions.WalkYaw;
            p.hips = new Vector3(-0.007f * sway, -0.015f - 0.003f * Mathf.Cos(2 * w - 0.75f), 0) * scale;
            p[B.Hips] = X(2) * Y(twist) * Z(1.1f * sway);
            p[B.Spine] = X(1) * Y(-twist * 0.6f) * Z(-0.7f * sway);
            p[B.Chest] = X(-2) * Y(-twist * 0.6f) * Z(-0.4f * sway);
            p[B.Neck] = X(1.5f) * Y(twist * 0.2f);
            p[B.Head] = X(0.5f) * Z(0.8f * Sin(w - 0.6f));
            for (var i = 0; i < 2; i++)
            {
                var s = i == 0 ? -1f : 1f;
                var f = Step(b, phase + i * 0.5f);
                // 両足は、1本の線の近くへ。ひざは、わずかに内へ向ける
                B up = i == 0 ? B.LeftUpperLeg : B.RightUpperLeg; var rest = b.rest[(int)up].Value;
                // 腰をひねっても足が動かないように、床の上の位置から決める
                Vector3 goal = new Vector3(rest.x - s * 0.036f * scale, b.ankleY + f.y, rest.z + f.x - 0.012f * scale), aim = goal;
                // 骨のわずかな傾きで足首がずれる分を、2回直して打ち消す
                for (var n = 0; n < 3; n++) { p.Leg(b, i == 0, aim - p.Joint(b, up).at, f.z, -2); aim += goal - p.Joint(b, i == 0 ? B.LeftFoot : B.RightFoot).at; }
            }
        }

        public static void Walk(Pose p, BodySize b, float t, bool right)
        {
            Glide(p, b, t, right);
            var arm = 7 * Mathf.Cos(2 * Mathf.PI * t / Cycle);
            p.Arm(true, 12 + b.armsOut, 3 - arm, 24); p.Arm(false, 12 + b.armsOut, 3 + arm, 24);
            p.Fingers();
        }

        /// 着物のスキップ。足は小股のまま、腕だけスキップの形にする。すそが乱れるので跳ねない
        public static void Skip(Pose p, BodySize b, float t, bool right, bool armsUp, bool carry)
        {
            Glide(p, b, t, right);
            float w = 2 * Mathf.PI * t / Cycle, lift = 0.5f + 0.5f * Mathf.Cos(2 * w - 0.75f);
            p[B.Head] = X(-4 - 2 * lift) * Z(5 * Sin(w));
            if (armsUp || carry) { ActMotions.HoldUp(p, b, w, lift, right, carry); return; }
            var arm = 26 * Mathf.Cos(w);
            p.Arm(true, 18 + b.armsOut + 4 * lift, 6 - arm, 34); p.Arm(false, 18 + b.armsOut + 4 * lift, 6 + arm, 34);
            p.Fingers(0.7f);
        }

        // ── 正座 ──
        /// ひざをそろえてすねを床につけ、かかとの上に腰をおろす。手はももの上に重ねる
        /// sit は、ひざ立ち(0)から腰をおろしきる(1)まで。bow は、座ったままのおじぎの深さ(0〜1)。手をひざの前の床につく
        public static void Seiza(Pose p, BodySize b, float t, float sit = 1, float bow = 0)
        {
            var s = b.height / 1.6f; var breath = Sin(t * 1.7f);
            p.yaw = -24 + 3 * Sin(t * 0.19f);
            float low = 0.065f * s, hip = Mathf.Lerp(low + 0.985f * b.thigh, 0.165f * s, sit), ahead = Mathf.Sqrt(b.thigh * b.thigh - (0.165f * s - low) * (0.165f * s - low)) - Mathf.Sqrt(b.thigh * b.thigh - (hip - low) * (hip - low));
            p[B.Hips] = X(2 + 5 * bow); p[B.Spine] = X(1.5f + 26 * bow) * Z(0.7f * Sin(t * 0.5f)); p[B.Chest] = X(-1.5f - 0.7f * breath + 18 * bow); p[B.UpperChest] = X(-0.8f * breath);
            p[B.Neck] = X(2 + 4 * bow); p[B.Head] = X(1 + 0.4f * breath) * Z(3 * Sin(t * 0.36f));
            p[B.LeftShoulder] = p[B.RightShoulder] = Quaternion.identity;
            p.hips = new Vector3(0, hip - b.hipY, -0.10f * s + ahead);     // ひざの場所は変えない
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                var top = p.Joint(b, left ? B.LeftUpperLeg : B.RightUpperLeg).at;
                // ももは前へ、すねは床にそって後ろへ。足は内へ重ねて、草履が後ろへ突き出ないようにする
                float knee = low, ankle = Mathf.Lerp(0.055f, 0.030f, sit) * s;
                var kz = top.z + Mathf.Sqrt(Mathf.Max(0, b.thigh * b.thigh - (top.y - knee) * (top.y - knee))); var az = kz - Mathf.Sqrt(b.shin * b.shin - (knee - ankle) * (knee - ankle)) * 0.995f;
                p.ReachLeg(b, left, new Vector3(x * 0.055f * s, ankle + (left ? 0.012f : 0) * s, az), new Vector3(-x * 0.02f, 0, 1), Y(x * 75 * sit) * X(Mathf.Lerp(150, 175, sit)));
                p.ReachArm(b, left, Vector3.Lerp(new Vector3(x * 0.062f, hip / s + Mathf.Lerp(-0.02f, 0.095f, sit) + (left ? 0.012f : 0), (p.hips.z / s) + Mathf.Lerp(0.15f, 0.185f, sit)) * s, new Vector3(x * 0.075f * s, 0.05f * s, kz + 0.05f * s), bow), new Vector3(x, -0.3f, -0.6f), new Vector3(-x * 0.75f, -0.18f, 0.75f), new Vector3(0, -1, -0.2f));
            }
            p.Fingers(0.35f); Motions.TuckThumbs(p);
        }
    }
}
