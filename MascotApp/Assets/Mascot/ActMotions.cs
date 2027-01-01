using UnityEngine;
using B = UnityEngine.HumanBodyBones;
using static Mascot.Pose;

namespace Mascot
{
    /// 遊びの動き。スキップ、石けり、のぞく、よじ登る、ぶら下がる、突き刺さる
    public static class ActMotions
    {
        static float Sin(float v) => Mathf.Sin(v);

        // ── スキップ ──
        const float SkipCycle = 0.86f, SkipYaw = 60;
        static float Stride(BodySize b) => 0.62f * b.Leg;
        public static float SkipSpeed(BodySize b) => b.kimono ? KimonoMotions.WalkSpeed(b) : 2 * Stride(b) / SkipCycle * Sin(SkipYaw * Mathf.Deg2Rad);
        /// armsUp なら、腕を振らずに、ひじを曲げてこぶしを横に上げる。carry なら、両手に串を持つ
        public static void Skip(Pose p, BodySize b, float t, bool right, bool armsUp = false, bool carry = false)
        {
            if (b.kimono) { KimonoMotions.Skip(p, b, t, right, armsUp, carry); return; }
            float phase = t / SkipCycle, s = b.height / 1.6f, half = Mathf.Repeat(phase * 2, 1), w = 2 * Mathf.PI * phase;
            var air = Mathf.Max(0, Sin(Mathf.PI * (half - 0.35f) / 0.65f));
            p.yaw = right ? -SkipYaw : SkipYaw;
            p.hips = new Vector3(0, -0.035f + 0.125f * air, 0) * s;
            var twist = 9 * Sin(w);
            p[B.Hips] = X(3) * Y(twist);
            p[B.Spine] = X(1) * Y(-twist * 0.7f);
            p[B.Chest] = X(-4) * Y(-twist * 0.7f);
            p[B.Head] = X(-5 - 3 * air) * Y(twist * 0.4f) * Z(5 * Sin(w));
            var arm = 48 * Sin(w);
            if (armsUp || carry)
            {
                HoldUp(p, b, w, air, right, carry);
            }
            else
            {
                p.Arm(true, 20 + 8 * air, arm + 6, 34); p.Arm(false, 20 + 8 * air, -arm + 6, 34);
                p.Fingers(0.7f);
            }
            for (var i = 0; i < 2; i++)
            {
                var u = Mathf.Repeat(phase + i * 0.5f, 1); var h = Mathf.Repeat(u * 2, 1);
                float z, y, toe;
                if (u < 0.5f)
                {
                    // 地面をけって、そのまま一回はねる
                    z = 0.5f - h; y = h < 0.5f ? 0 : 0.10f * Ease((h - 0.5f) * 2); toe = 42 * Ease((h - 0.3f) / 0.3f);
                }
                else
                {
                    // 反対の足は、ひざを高く上げる
                    var up = Mathf.Pow(Sin(Mathf.PI * Mathf.Pow(h, 0.85f)), 1.1f);
                    z = Mathf.Lerp(-0.5f, 0.5f, Ease(h * 1.15f)) + 0.12f * up; y = 0.10f * (1 - h) + 0.36f * up; toe = Mathf.Lerp(42, 0, h) + 12 * up;
                }
                var x = i == 0 ? 1f : -1f;
                p.Leg(b, i == 0, new Vector3(-p.hips.x + x * 0.03f * s, -(b.hipY - b.ankleY) - p.hips.y + y * s, z * Stride(b)), toe, 2);
            }
        }
        /// スキップのときの、ひじを曲げてこぶしを上げた腕。w は歩みの角度、air ははね具合。carry なら、両手に串を持つ
        public static void HoldUp(Pose p, BodySize b, float w, float air, bool right, bool carry)
        {
            var s = b.height / 1.6f;
            p[B.LeftShoulder] = p[B.RightShoulder] = Quaternion.identity;
            // 両方の手が見えるように、上半身だけ少しこちらへ向ける
            var face = right ? 1f : -1f;
            p[B.Spine] *= Y(11 * face); p[B.Chest] *= Y(13 * face); p[B.Head] = Y(-10 * face) * p[B.Head];
            var body = p.Joint(b, B.UpperChest).turn;
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                B up = left ? B.LeftUpperArm : B.RightUpperArm, low = left ? B.LeftLowerArm : B.RightLowerArm, end = left ? B.LeftHand : B.RightHand;
                float l1 = Vector3.Distance(b.rest[(int)up].Value, b.rest[(int)low].Value), l2 = Vector3.Distance(b.rest[(int)low].Value, b.rest[(int)end].Value);
                // 脇は締めておく。足と逆に、少しだけ前後へ
                var elbow = p.Joint(b, up).at + body * new Vector3(x * (0.16f + 0.018f * b.armsOut), -1, -0.12f - x * 0.16f * Sin(w)).normalized * l1;
                if (carry)
                {
                    // 串を立てて持つ。はねるたびに、串の先が少し揺れる
                    var hold = body * new Vector3(x * 0.72f, 0.60f + 0.10f * air, 0.55f).normalized;
                    Snack.Hold(p, b, left, elbow + hold * (l2 + 0.06f * s), elbow - p.Joint(b, up).at, body * new Vector3(x * (0.52f - 0.12f * air), 1, 0.12f + 0.10f * Sin(w)), body * new Vector3(-x * 0.1f, 0.3f, 1));
                    continue;
                }
                // ひじから先は、真横へ45度上げる。はねるたびに、ふわっと上がる
                var rise = (39 + 8 * air) * Mathf.Deg2Rad;
                var fore = body * new Vector3(x * Mathf.Cos(rise), Mathf.Sin(rise), 0.08f).normalized;
                p.ReachArm(b, left, elbow + fore * l2, elbow - p.Joint(b, up).at, fore, body * new Vector3(-x * 0.2f, 0.2f, 1));
            }
            Gestures.Fist(p);
        }

        // ── 退屈そうに歩く ──
        const float Slow = 0.68f, KickFor = 1.25f;      // 歩く秒数と、石をける秒数
        static float StrutOf(BodySize b) => b.kimono ? KimonoMotions.Strut / Slow : 1.38f * 1.08f / Slow;
        /// 進んだ距離(メートル)
        public static float BoredWay(BodySize b, float t) => Motions.WalkSpeed(b) * Slow * WalkClock(t, StrutOf(b));
        static float WalkClock(float t, float Strut) { var n = Mathf.Floor(t / (Strut + KickFor)); return n * Strut + Mathf.Min(Strut, t - n * (Strut + KickFor)); }
        static readonly Pose kick = new Pose();
        public static void Bored(Pose p, BodySize b, float t, bool right)
        {
            var s = b.height / 1.6f;
            float Strut = StrutOf(b), small = b.kimono ? 0.35f : 1;     // 着物では、すそが割れないように小さくける
            var into = Mathf.Repeat(t, Strut + KickFor) - Strut;
            var round = Mathf.Floor(t / (Strut + KickFor));
            // 歩みを止める所が、いつも右足を前へ出すところになるようにする
            Motions.Walk(p, b, WalkClock(t, Strut) * Slow - 0.01f * round, right);
            Slouch(p, b, t);
            if (into <= 0) return;
            var k = into / KickFor;
            kick.Clear();
            kick.yaw = p.yaw;
            kick.hips = new Vector3(0.015f, -0.022f, -0.01f) * s;
            // 後ろへ引いてから、前へぽんとける
            var back = Ease(k / 0.34f) - Ease((k - 0.34f) / 0.14f); var fore = Ease((k - 0.36f) / 0.16f) - Ease((k - 0.66f) / 0.34f);
            kick[B.Hips] = X(-3 * fore + 3 * back);
            var free = round % 2 == 0;           // ける足は、代わりばんこ
            kick.Leg(b, !free, new Vector3(-kick.hips.x, -(b.hipY - b.ankleY) - kick.hips.y, 0), 0, 3);
            kick.Leg(b, free, new Vector3(-kick.hips.x, -(b.hipY - b.ankleY) - kick.hips.y + (0.03f + (0.09f * back + 0.13f * fore) * small) * s, (-0.26f * back + 0.42f * fore) * small * s), (34 * back - 8 * fore) * small, 2);
            Slouch(kick, b, t);
            var w = Ease(k / 0.16f) * (1 - Ease((k - 0.84f) / 0.16f));
            for (var i = 0; i < p.q.Length; i++) p.q[i] = Quaternion.Slerp(p.q[i], kick.q[i], w);
            p.hips = Vector3.Lerp(p.hips, kick.hips, w);
        }
        /// 後ろに手を組んで、うつむく
        static void Slouch(Pose p, BodySize b, float t)
        {
            var s = b.height / 1.6f;
            p[B.Spine] = X(5) * p[B.Spine]; p[B.Chest] = X(3) * p[B.Chest];
            p[B.Neck] = X(11); p[B.Head] = X(12) * Z(5 * Sin(t * 0.8f));
            var (at, turn) = p.Joint(b, B.Spine);
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                p.ReachArm(b, left, at + turn * new Vector3(x * 0.035f, left ? -0.01f : 0.02f, -0.15f) * s, new Vector3(x, 0, -0.7f), new Vector3(-x * 0.8f, -0.5f, 0), new Vector3(0, 0, -1));
            }
            p.Fingers(0.9f);
        }

        // ── のぞく ──
        /// 画面の端から顔を出す。side は端が画面の右なら1、左なら-1。edge は体から見た端の位置、k は乗り出す度合い
        public static void PeekSide(Pose p, BodySize b, float t, float side, float edge, float k)
        {
            var s = b.height / 1.6f;
            Motions.Stand(p, b, t);
            var lean = 34 * k + 1.5f * Sin(t * 1.6f);
            p.yaw = side * 10 * k;
            p[B.Hips] = Z(-side * lean * 0.35f);
            p[B.Spine] = Z(-side * lean * 0.35f); p[B.Chest] = Z(-side * lean * 0.3f);
            p[B.Neck] = Z(side * lean * 0.15f); p[B.Head] = Z(side * lean * 0.22f) * X(2);
            var left = side < 0;        // 端をつかむのは、画面の内側の手
            p.ReachArm(b, left, new Vector3(edge + side * 0.01f * s, 0.98f * s, 0.10f * s), new Vector3(-side, -1, 0.2f), new Vector3(side, 0.35f, 0.1f), Vector3.back);
            p.Fingers(0.9f);
        }

        /// 端からのぞいたとき、足元から顔のまん中(両目の間)までの、画面の内側への長さ。ここを端に合わせると、顔が半分だけ出る
        public static float FaceReach(BodySize b, float side)
        {
            var p = new Pose(); PeekSide(p, b, 0, side, 0, 1);
            var (at, turn) = p.Joint(b, B.Head); Vector3 head = b.rest[(int)B.Head].Value, l = b.rest[(int)B.LeftEye] ?? head, r = b.rest[(int)B.RightEye] ?? head;
            // 目の骨がないモデルでは、頭の付け根から少し上を顔のまん中にする
            var face = b.rest[(int)B.LeftEye] == null || b.rest[(int)B.RightEye] == null ? new Vector3(0, 0.05f * b.height, 0.02f * b.height) : (l + r) / 2 - head;
            return side * (Y(p.yaw) * (at + turn * face)).x;
        }

        /// 下からのぞいて、よじ登る。line は体から見たふちの高さ、climb は登る度合い(0でのぞくだけ、1でふちの上にしゃがむ)
        public static void PeekBelow(Pose p, BodySize b, float t, float line, float climb)
        {
            var s = b.height / 1.6f; var heave = Sin(Mathf.PI * Mathf.Clamp01(climb * 1.4f));
            Motions.Stand(p, b, t);
            p.yaw = -34 * Ease((climb - 0.3f) / 0.6f);
            var crouch = Ease((climb - 0.45f) / 0.55f);
            p.hips = new Vector3(0, -0.46f * crouch, -0.05f * crouch) * s;
            p[B.Hips] = X(28 * crouch) * Z(5 * heave);
            p[B.Spine] = X(10 * heave + 10 * crouch); p[B.Chest] = X(6 * heave + 6 * crouch);
            p[B.Neck] = X(-4 * heave - 8 * crouch); p[B.Head] = X(-6 * heave - 16 * crouch) * Z((1 - climb) * 7 * Sin(t * 1.4f));
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                p.Leg(b, left, new Vector3((x * 0.04f - x * 0.05f * crouch) * s, -(b.hipY - b.ankleY) - p.hips.y, (0.05f + (left ? 0.10f : -0.04f) * crouch) * s), left ? 0 : 20 * crouch, 1);
                p.ReachArm(b, left, new Vector3(x * 0.19f * s, line + 0.045f * s, 0.20f * s), new Vector3(x, -0.3f + 0.6f * heave, -0.5f), new Vector3(-x * 0.1f, -0.1f, 1), Vector3.down);
            }
            p.Fingers(0.45f);
        }

        // ── ぶら下がる ──
        /// 両手でつかんだときの、足元から手までの高さ
        public static float Grip(BodySize b)
        {
            Vector3 u = b.rest[(int)B.LeftUpperArm].Value, l = b.rest[(int)B.LeftLowerArm].Value, h = b.rest[(int)B.LeftHand].Value;
            return u.y + (Vector3.Distance(u, l) + Vector3.Distance(l, h)) * 0.95f;
        }
        /// grab は、体から見た両手の真ん中の位置。lag は足の遅れ(度)
        public static void Dangle(Pose p, BodySize b, float t, Vector3 grab, Quaternion lean, float lag)
        {
            var s = b.height / 1.6f;
            // ときどき、足をばたつかせる
            var busy = Mathf.Max(0, Sin(t * 0.7f - 0.6f)); busy *= busy;
            Motions.Hang(p, t, 1 - busy, busy * 0.55f, 0, lag, 0, 0);
            p[B.Head] = X(-2 - 6 * busy) * Z(6 * Sin(t * 0.9f));
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                p.ReachArm(b, left, grab + lean * new Vector3(x * 0.17f * s, 0, 0.03f * s), new Vector3(x, 0, 0.25f), new Vector3(0, 1, -0.25f), new Vector3(0, -0.2f, -1));
            }
            p.Fingers(1.3f);
        }

        // ── 突き刺さる ──
        /// 腰のくびれを、窓の面(z=0)の決まった所へ置く。depth は面から手前へ出ている長さ
        static void Pin(Pose p, BodySize b, float height, float depth, float shake)
        {
            var want = Quaternion.Inverse(Y(p.yaw)) * new Vector3(shake, height, depth);
            p.hips = Vector3.zero;
            p.hips = want - p.Joint(b, B.Spine).at;
        }
        /// 上半身が窓からこちらへ突き出ている。effort は抜け出そうとする力み
        public static void StuckFace(Pose p, BodySize b, float t, float depth, float effort)
        {
            var s = b.height / 1.6f; float quick = Sin(t * 13), slow = Sin(t * 1.9f);
            p.yaw = 38 + 5 * slow;
            p[B.Hips] = X(74);
            p[B.Spine] = X(-10 + 3 * quick * effort) * Y(5 * slow); p[B.Chest] = X(-12) * Y(6 * slow); p[B.UpperChest] = X(-8);
            p[B.Neck] = X(-16); p[B.Head] = X(-18 - 6 * effort) * Y(-8) * Z(8 * slow + 5 * quick * effort);
            Pin(p, b, b.hipY, depth, 0.012f * quick * effort * s);
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                p[left ? B.LeftUpperLeg : B.RightUpperLeg] = X(10); p[left ? B.LeftLowerLeg : B.RightLowerLeg] = X(20);
                // 力むときは窓に手をつき、休むときはだらんとする
                var sh = p.Joint(b, left ? B.LeftUpperArm : B.RightUpperArm).at;
                var push = Quaternion.Inverse(Y(p.yaw)) * new Vector3(x * 0.36f * s, b.hipY + 0.02f * s, 0.07f * s + Mathf.Max(0, depth));
                var limp = sh + new Vector3(x * 0.05f, -0.45f + 0.03f * Sin(t * 1.9f + i), 0.08f) * s;
                p.ReachArm(b, left, Vector3.Lerp(limp, push, effort), new Vector3(x, 0.2f, 0.2f), Vector3.Lerp(Vector3.down, Quaternion.Inverse(Y(p.yaw)) * new Vector3(x * 0.3f, 1, 0), effort), Quaternion.Inverse(Y(p.yaw)) * Vector3.back);
            }
            p.Fingers(0.5f);
        }
        /// 頭から突き刺さって、腰から下がこちらに残っている。足をばたつかせる
        public static void StuckTail(Pose p, BodySize b, float t, float depth, float effort)
        {
            var s = b.height / 1.6f; float quick = Sin(t * 13), slow = Sin(t * 1.7f);
            p.yaw = 180 - 50 + 4 * slow;
            p[B.Hips] = X(72 + 3 * quick * effort) * Z(4 * slow);
            p[B.Spine] = X(8); p.Arm(true, 150, 0, 5); p.Arm(false, 150, 0, 5);
            Pin(p, b, b.hipY, depth, 0.012f * quick * effort * s);
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var m = left ? 1f : -1f;
                p[left ? B.LeftUpperLeg : B.RightUpperLeg] = X(Mathf.Lerp(-58 + 5 * m * slow, -34 + m * 24 * Sin(t * 11), effort)) * Z(m * 3);
                p[left ? B.LeftLowerLeg : B.RightLowerLeg] = X(Mathf.Lerp(16 + 6 * m * slow, 42 + m * 26 * Mathf.Cos(t * 11), effort));
                p[left ? B.LeftFoot : B.RightFoot] = X(26);
            }
            p.Fingers(0.4f);
        }
    }
}
