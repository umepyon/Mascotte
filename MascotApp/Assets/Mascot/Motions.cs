using UnityEngine;
using B = UnityEngine.HumanBodyBones;
using static Mascot.Pose;

namespace Mascot
{
    /// 自作の標準の動き。t は始まってからの秒数
    public static class Motions
    {
        static float Sin(float v) => Mathf.Sin(v);

        /// 立つ。息をしながら、ゆっくり左右に重心を移す
        public static void Stand(Pose p, BodySize b, float t)
        {
            var breath = Sin(t * 1.7f);
            var shift = Mathf.Clamp(Sin(t * 0.31f) * 1.5f, -1, 1);
            p.yaw = 3 * Sin(t * 0.23f);
            p.hips = new Vector3(0.018f * shift, -0.006f - 0.002f * breath, 0) * b.height / 1.6f;
            p[B.Hips] = Y(2 * shift) * Z(-1.6f * shift);
            p[B.Spine] = X(1) * Z(1.4f * shift);
            p[B.Chest] = X(-1.5f - 0.7f * breath) * Z(0.8f * shift);
            p[B.UpperChest] = X(-0.8f * breath);
            p[B.Neck] = X(2) * Z(-0.8f * shift);
            p[B.Head] = X(1 + 0.5f * breath) * Z(1.8f * Sin(t * 0.37f + 1));
            p.Arm(true, 13 + b.armsOut + 0.8f * breath, 2 + 1.5f * Sin(t * 0.6f), 14);
            p.Arm(false, 13 + b.armsOut + 0.8f * breath, 2 + 1.5f * Sin(t * 0.53f + 2), 14);
            p.Fingers();
            for (var i = 0; i < 2; i++)
            {
                var s = i == 0 ? -1f : 1f;
                // 足は床に置いたまま。少し内側へ寄せて立つ
                var ankle = new Vector3(-p.hips.x - s * 0.018f, -(b.hipY - b.ankleY) - p.hips.y, i == 0 ? 0.012f : -0.012f);
                p.Leg(b, i == 0, ankle, 0, 5);
            }
        }

        // ── 歩く ──
        const float Cycle = 1.08f;              // 左右1歩ずつにかかる秒数
        const float Ground = 0.60f;             // 足が地面についている割合
        const float Push = 42;                  // 蹴るときのつま先立ちの角度
        public const float WalkYaw = 68;
        static float Reach(BodySize b) => 0.31f * b.Leg;
        /// 1秒に進む距離(メートル)。地面についた足がすべらない速さ
        public static float WalkSpeed(BodySize b) => b.kimono ? KimonoMotions.WalkSpeed(b) : 2 * Reach(b) / (Ground * Cycle) * Sin(WalkYaw * Mathf.Deg2Rad);

        static Vector2 Tiptoe(BodySize b, float deg)
        {
            float c = Mathf.Cos(deg * Mathf.Deg2Rad), s = Sin(deg * Mathf.Deg2Rad);
            return new Vector2(b.toe.x * (1 - c) + b.toe.y * s, b.toe.x * s - b.toe.y * (1 - c));
        }
        /// 足首の前後と高さ、つま先の下がる角度
        static Vector3 Step(BodySize b, float p)
        {
            p -= Mathf.Floor(p);
            var reach = Reach(b);
            if (p < Ground)
            {
                // かかとから着いて、体を前へ運び、最後につま先で地面を蹴る
                float k = p / Ground, up = Push * Mathf.Pow(Mathf.Max(0, (k - 0.5f) / 0.5f), 1.7f), heel = 1 - Ease(k / 0.16f);
                var a = Tiptoe(b, up);
                return new Vector3(reach * (1 - 2 * k) + a.x, a.y + 0.008f * heel, up - 13 * heel);
            }
            // 蹴った勢いでかかとがはね上がり、ひざから前へ出る
            float j = (p - Ground) / (1 - Ground), e = Ease(j), hop = 0.19f * b.Leg * Mathf.Pow(Sin(Mathf.PI * Mathf.Pow(j, 0.72f)), 1.3f);
            var w = Tiptoe(b, Push);
            var toe = j < 0.22f ? Push + 14 * Ease(j / 0.22f) : Push + 14 - (Push + 27) * Ease((j - 0.22f) / 0.68f);
            return new Vector3((-reach + w.x) * (1 - e) + reach * e, w.y * (1 - Ease(j / 0.8f)) + 0.008f * Ease((j - 0.8f) / 0.2f) + hop, toe);
        }

        public static void Walk(Pose p, BodySize b, float t, bool right)
        {
            if (b.kimono) { KimonoMotions.Walk(p, b, t, right); return; }
            var phase = t / Cycle; var w = 2 * Mathf.PI * phase;
            float twist = 6 * Mathf.Cos(w), sway = Sin(w - 0.2f), scale = b.height / 1.6f;
            p.yaw = right ? -WalkYaw : WalkYaw;
            p.hips = new Vector3(-0.011f * sway, -0.014f - 0.010f * Mathf.Cos(2 * w - 0.75f), 0) * scale;
            p[B.Hips] = X(2) * Y(twist) * Z(2.4f * sway);
            // 上半身は、腰と逆へひねる
            p[B.Spine] = X(0.5f) * Y(-twist * 0.6f) * Z(-1.6f * sway);
            p[B.Chest] = X(-2) * Y(-twist * 0.6f) * Z(-0.8f * sway);
            p[B.UpperChest] = Y(-twist * 0.3f);
            p[B.Neck] = X(1.5f) * Y(twist * 0.3f);
            p[B.Head] = X(-1) * Y(twist * 0.2f) * Z(1 * Sin(w - 0.6f));
            var arm = 24 * Mathf.Cos(w);
            p.Arm(true, 11, -arm - 1, 14 + Mathf.Max(0, -arm) * 0.5f);
            p.Arm(false, 11, arm - 1, 14 + Mathf.Max(0, arm) * 0.5f);
            p.Fingers();
            for (var i = 0; i < 2; i++)
            {
                var s = i == 0 ? -1f : 1f;
                var f = Step(b, phase + i * 0.5f);
                var ankle = new Vector3(-p.hips.x - s * 0.045f * scale, -(b.hipY - b.ankleY) - p.hips.y + f.y, f.x - 0.055f * b.Leg);
                p.Leg(b, i == 0, ankle, f.z, 1);
            }
        }

        /// 腰かける。腰の高さは立っているときのままで、足は下へたらしてぶらぶらさせる
        public static void Sit(Pose p, BodySize b, float t)
        {
            var breath = Sin(t * 1.7f);
            var look = Sin(t * 0.29f);
            p.yaw = 8 * Sin(t * 0.17f);
            p[B.Hips] = X(-4);
            p[B.Spine] = X(5) * Z(1.5f * look);
            p[B.Chest] = X(1 - 0.7f * breath);
            p[B.UpperChest] = X(-0.8f * breath);
            p[B.Neck] = X(1);
            p[B.Head] = X(-1) * Z(3 * look);
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var s = left ? 1f : -1f;
                var kick = Sin(t * 2.1f + i * Mathf.PI) * (0.6f + 0.4f * Sin(t * 0.4f));
                p[left ? B.LeftUpperLeg : B.RightUpperLeg] = X(-76) * Y(-s * 1.5f);
                p[left ? B.LeftLowerLeg : B.RightLowerLeg] = X(76 - 13 * kick);
                p[left ? B.LeftFoot : B.RightFoot] = X(16 + 5 * kick);
                // 手は体の横で、座面につく
                p.Arm(left, 15 + b.armsOut, -8, 10);
                p[left ? B.LeftHand : B.RightHand] = Z(-s * (48 - b.armsOut));
            }
            p.Fingers(0.5f);
        }

        /// 床に腰をおろしたときの、腰の位置と上半身。lean は前へ傾ける角度
        static float Down(Pose p, BodySize b, float t, float lean)
        {
            var s = b.height / 1.6f; var breath = Sin(t * 1.7f);
            p.hips = new Vector3(0, -(b.hipY - 0.085f * s), 0);
            p[B.Hips] = X(lean * 0.45f);
            p[B.Spine] = X(lean * 0.35f);
            p[B.Chest] = X(lean * 0.2f - 0.7f * breath);
            p[B.UpperChest] = X(-0.8f * breath);
            p[B.LeftShoulder] = p[B.RightShoulder] = Quaternion.identity;
            return s;
        }

        /// ぺたんこ座り。ひざを前にそろえ、すねを体の外へ流して、手をひざの間につく
        public static void SitFlat(Pose p, BodySize b, float t)
        {
            var sway = Sin(t * 0.8f);
            var s = Down(p, b, t, 7);
            p.yaw = 6 * Sin(t * 0.19f);
            p[B.Spine] *= Z(1.8f * sway);
            p[B.Neck] = X(-1); p[B.Head] = X(-3) * Z(4 * Sin(t * 0.4f));
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                p.ReachLeg(b, left, new Vector3(x * 0.27f, 0.075f, -0.07f) * s, new Vector3(x * 0.25f, -0.15f, 1), Y(x * 160) * X(62));
                p.ReachArm(b, left, new Vector3(x * 0.055f, 0.10f, 0.25f) * s, new Vector3(x, 0.1f, -0.5f), new Vector3(-x * 0.15f, -0.45f, 1), new Vector3(0, -1, -0.45f));
            }
            p.Fingers(0.35f);
        }

        /// 体育座り。ひざを立てて、すねの前で手を組む
        public static void SitHug(Pose p, BodySize b, float t)
        {
            var rock = Sin(t * 0.9f);
            var s = Down(p, b, t, 15 + 1.5f * rock);
            p.yaw = -32 + 4 * Sin(t * 0.21f);
            p[B.Neck] = X(4); p[B.Head] = X(-6) * Z(5 * Sin(t * 0.33f));
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                p.ReachLeg(b, left, new Vector3(x * 0.055f * s, b.ankleY, 0.40f * s), new Vector3(x * 0.04f, 1, 0.1f), Y(x * 4));
                p.ReachArm(b, left, new Vector3(x * 0.075f, left ? 0.20f : 0.235f, 0.40f) * s, new Vector3(x, -0.35f, -0.1f), new Vector3(-x, -0.25f, 0.05f), new Vector3(0, 0, -1));
            }
            p.Fingers(1.1f);
        }

        /// 足を前へ投げ出し、後ろに手をついて支える。つま先を時々ゆらす
        public static void SitBack(Pose p, BodySize b, float t)
        {
            var s = Down(p, b, t, -27);
            p.yaw = -42 + 4 * Sin(t * 0.17f);
            p[B.Neck] = X(10); p[B.Head] = X(12) * Z(4 * Sin(t * 0.36f));
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                var tap = Sin(t * 2.4f + i * 1.3f) * Mathf.Max(0, Sin(t * 0.5f));
                var bend = left ? 0.66f : 0.73f;            // 片方のひざを少しだけ立てる
                p.ReachLeg(b, left, new Vector3(x * 0.075f, 0.062f, bend) * s, new Vector3(x * 0.15f, 1, 0), Y(x * (9 + 7 * tap)) * X(-68 + 5 * tap));
                p.ReachArm(b, left, new Vector3(x * 0.20f, 0.035f, -0.27f) * s, new Vector3(x * 0.6f, 0, -1), new Vector3(x * 0.55f, -0.05f, -1), Vector3.down);
            }
            p.Fingers(0.15f);
        }

        /// しゃがんだときの、股関節の位置と上半身。lean は前へ傾ける角度
        static void Crouch(Pose p, BodySize b, float t, float y, float z, float lean)
        {
            var breath = Sin(t * 1.7f);
            p[B.Hips] = X(lean * 0.45f); p[B.Spine] = X(lean * 0.25f); p[B.Chest] = X(lean * 0.2f - 0.7f * breath); p[B.UpperChest] = X(lean * 0.1f - 0.8f * breath);
            p[B.LeftShoulder] = p[B.RightShoulder] = Quaternion.identity;
            var leg = b.rest[(int)B.LeftUpperLeg].Value - b.rest[(int)B.Hips].Value; leg.x = 0;
            p.hips = new Vector3(0, y, z) - p[B.Hips] * leg - b.rest[(int)B.Hips].Value;
        }

        /// 親指を、ほかの指にそわせる
        public static void TuckThumbs(Pose p) { p[B.LeftThumbProximal] = Y(-26) * Z(8); p[B.RightThumbProximal] = Y(26) * Z(-8); }

        /// 猫ずわり(手をつく)。足を開いてしゃがみ、足の間の床に両手をつく
        public static void SitCatHands(Pose p, BodySize b, float t)
        {
            var s = b.height / 1.6f; var sway = Sin(t * 0.8f);
            Vector3 ua = b.rest[(int)B.LeftUpperArm].Value, la = b.rest[(int)B.LeftLowerArm].Value, ha = b.rest[(int)B.LeftHand].Value;
            var arm = Vector3.Distance(ua, la) + Vector3.Distance(la, ha);
            // 手が床に届くまで、上半身を前へ傾ける
            Vector3 Wrist(float x) => new Vector3(x * 0.082f * s, 0.04f * s, 0.24f * s);
            var lean = 24f;
            for (; lean < 85; lean += 1) { Crouch(p, b, 0, 0.75f * b.thigh, -0.12f * s, lean); if (Vector3.Distance(p.Joint(b, B.LeftUpperArm).at, Wrist(-1)) < arm * 0.97f) break; }
            Crouch(p, b, t, 0.75f * b.thigh, -0.12f * s, lean + 0.6f * sway);
            p.yaw = -16 + 5 * Sin(t * 0.19f);
            p[B.Neck] = X(-lean * 0.40f); p[B.Head] = X(-lean * 0.45f) * Z(5 * Sin(t * 0.37f));
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                p.ReachLeg(b, left, new Vector3(x * 0.165f * s, b.ankleY, 0.0f), new Vector3(x, 0.75f, 0.75f), Y(x * 32));
                p.ReachArm(b, left, Wrist(x), new Vector3(x, 0, -0.4f), new Vector3(x * 0.22f, -0.12f, 1), Vector3.down);
            }
            p.Fingers(0.45f); TuckThumbs(p);
        }

        static readonly Pose upright = new Pose();
        /// 猫ずわりのまま、しぐさのために上体を起こす。k は起こす度合い
        public static void CatPerk(Pose p, BodySize b, float t, float k)
        {
            if (k <= 0) return;
            SitCatKnees(upright, b, t, 12);
            p.Blend(p, upright, Pose.Ease(k));
        }

        /// 猫ずわり(ひざに手)。ひざをそろえてしゃがみ、丸めた手をひざの上にちょこんと置く
        public static void SitCatKnees(Pose p, BodySize b, float t, float lean = 40)
        {
            var s = b.height / 1.6f;
            Crouch(p, b, t, 0.80f * b.thigh, -0.13f * s, lean + 0.8f * Sin(t * 0.8f));
            p.yaw = -30 + 4 * Sin(t * 0.21f);
            p[B.Neck] = X(-lean * 0.35f); p[B.Head] = X(-lean * 0.40f) * Z(6 * Sin(t * 0.35f));
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                p.ReachLeg(b, left, new Vector3(x * 0.075f * s, b.ankleY, 0.02f * s), new Vector3(x * 0.12f, 1, 1), Y(x * 8));
                var knee = p.Joint(b, left ? B.LeftLowerLeg : B.RightLowerLeg).at;
                p.ReachArm(b, left, knee + new Vector3(x * 0.004f, 0.085f, -0.045f) * s, new Vector3(x, -0.5f, -0.4f), new Vector3(-x * 0.25f, -0.25f, 1), new Vector3(0, -1, -0.25f));
            }
            p.Fingers(1.25f); TuckThumbs(p);
        }

        // ── 寝転がる ──
        /// 腰の関節を決まった所に置く
        static void HipsAt(Pose p, BodySize b, Vector3 at) => p.hips = at - b.rest[(int)B.Hips].Value;
        /// うつ伏せの胴体。raise は胸を起こす角度
        static void Prone(Pose p, BodySize b, float t, float raise, float z)
        {
            var s = b.height / 1.6f; var breath = Sin(t * 1.5f);
            HipsAt(p, b, new Vector3(0, 0.105f, z) * s);
            p[B.Hips] = X(89 - raise * 0.1f);
            p[B.Spine] = X(-raise * 0.38f);
            p[B.Chest] = X(-raise * 0.32f - 0.5f * breath);
            p[B.UpperChest] = X(-raise * 0.2f - 0.5f * breath);
        }
        /// うつ伏せの脚。up はすねを起こす角度(0で伸ばす)
        static void ProneLeg(Pose p, BodySize b, bool left, float up, float open)
        {
            var s = b.height / 1.6f; var x = left ? -1f : 1f;
            var hip = p.Joint(b, left ? B.LeftUpperLeg : B.RightUpperLeg).at;
            var drop = Mathf.Asin(Mathf.Clamp((hip.y - 0.06f * s) / b.thigh, -1, 1));
            var thigh = Y(-x * open) * new Vector3(0, -Mathf.Sin(drop), -Mathf.Cos(drop));
            var knee = hip + thigh * b.thigh;
            var a = Mathf.Max(up, 3) * Mathf.Deg2Rad;
            p.ReachLeg(b, left, knee + Y(-x * open) * new Vector3(0, Mathf.Sin(a), -Mathf.Cos(a)) * b.shin, thigh + Vector3.down * 0.2f, Quaternion.identity);
            p[left ? B.LeftFoot : B.RightFoot] = X(up > 20 ? 38 : 62);
        }
        /// すねを立てて、代わりばんこにゆらす
        static void Kick(Pose p, BodySize b, float t)
        {
            var lively = 0.45f + 0.55f * Mathf.Max(0, Sin(t * 0.45f));
            for (var i = 0; i < 2; i++) ProneLeg(p, b, i == 0, 88 + (i == 0 ? 1 : -1) * (8 + 20 * lively * Sin(t * 2.1f)), 3);
        }
        /// 手のひらであごを支える
        static void ChinHand(Pose p, BodySize b, bool left)
        {
            var s = b.height / 1.6f; var x = left ? -1f : 1f;
            var (at, turn) = p.Joint(b, B.Head);
            p.ReachArm(b, left, at + turn * new Vector3(x * 0.062f, -0.092f, 0.058f) * s, new Vector3(x * 0.35f, -1, 0.25f),
                turn * new Vector3(x * 0.25f, 1, -0.15f), turn * new Vector3(-x, 0.25f, -0.55f));
        }

        /// うつ伏せでほおづえ。both なら両手、そうでなければ左手だけで、右腕は床に置く
        public static void LieChin(Pose p, BodySize b, float t, bool both)
        {
            var s = b.height / 1.6f;
            // ひじがちょうど床につくまで、胸を起こす
            float lo = 5, hi = 75;
            for (var i = 0; i < 9; i++)
            {
                var raise = (lo + hi) / 2;
                Prone(p, b, t, raise, -0.18f);
                p[B.Neck] = X(-(88 - raise) * 0.42f) * Y(both ? 6 : 9);
                p[B.Head] = X(-(88 - raise) * 0.5f + 1.5f * Sin(t * 0.7f)) * Y(both ? 8 : 12) * Z(both ? 3 * Sin(t * 0.5f) : 9 + 2 * Sin(t * 0.5f));
                ChinHand(p, b, true);
                if (both) ChinHand(p, b, false);
                if (p.Joint(b, B.LeftLowerArm).at.y < 0.045f * s) lo = raise; else hi = raise;
            }
            p.Fingers(0.8f);
            if (!both)
            {
                var sh = p.Joint(b, B.RightUpperArm).at;
                p.ReachArm(b, false, new Vector3(0.03f * s, 0.04f * s, sh.z + 0.20f * s), new Vector3(1, -0.7f, 0.1f), new Vector3(-1, -0.05f, 0.25f), Vector3.down);
            }
            Kick(p, b, t);
            p.yaw = both ? -36 : -44; p.view = 14;
        }

        /// 腕を前へ投げ出し、顔を横に向けて突っ伏して眠る
        public static void LieFlop(Pose p, BodySize b, float t)
        {
            var s = b.height / 1.6f;
            Prone(p, b, t, 9, -0.12f);
            p[B.Neck] = X(-8) * Y(38);
            p[B.Head] = X(-4 + 0.8f * Sin(t * 1.5f)) * Y(52);
            var head = p.Joint(b, B.Head).at;
            p.ReachArm(b, true, new Vector3(0.02f * s, 0.05f * s, head.z + 0.30f * s), new Vector3(-1, -0.2f, 0.3f), new Vector3(0.25f, -0.05f, 1), Vector3.down);
            p.ReachArm(b, false, new Vector3(0.10f * s, 0.04f * s, head.z + 0.27f * s), new Vector3(1, -0.2f, 0.3f), new Vector3(-0.3f, -0.05f, 1), Vector3.down);
            p.Fingers(0.5f);
            ProneLeg(p, b, true, 0, 5); ProneLeg(p, b, false, 0, 9);
            p.yaw = -72; p.view = 24;
        }

        /// 組んだ腕にあごを乗せる
        public static void LieArms(Pose p, BodySize b, float t)
        {
            var s = b.height / 1.6f;
            float lo = 0, hi = 60;
            for (var i = 0; i < 9; i++)
            {
                var raise = (lo + hi) / 2;
                Prone(p, b, t, raise, -0.18f);
                if (p.Joint(b, B.Neck).at.y < 0.125f * s) lo = raise; else hi = raise;
            }
            p[B.Neck] = X(-30) * Y(5);
            p[B.Head] = X(-34 + 1.2f * Sin(t * 1.5f)) * Y(8) * Z(5);
            var head = p.Joint(b, B.Head).at;
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                p.ReachArm(b, left, new Vector3(-x * 0.055f * s, (left ? 0.085f : 0.04f) * s, head.z + (left ? 0.075f : 0.10f) * s), new Vector3(x, -0.5f, 0.15f), new Vector3(-x, -0.12f, 0.1f), Vector3.down);
            }
            p.Fingers(0.4f);
            Kick(p, b, t * 0.6f);
            p.yaw = -34; p.view = 14;
        }

        /// 仰向けで、両手を上げてぐっすり眠る。見下ろす角度で見せる
        public static void LieSprawl(Pose p, BodySize b, float t)
        {
            var s = b.height / 1.6f; var breath = Sin(t * 1.3f); const float ox = -0.27f;     // 手前の腕が切れないように、少し奥へ
            HipsAt(p, b, new Vector3(ox, 0.10f, 0.02f) * s);
            p[B.Hips] = X(-90);
            p[B.Spine] = X(-2 - 1.2f * breath); p[B.Chest] = X(2 - 1.2f * breath); p[B.UpperChest] = X(2 + 1.2f * breath);
            p[B.Neck] = X(4) * Y(10); p[B.Head] = X(2 + breath) * Y(20) * Z(-6);
            var head = p.Joint(b, B.Head).at;
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var x = left ? -1f : 1f;
                p.ReachArm(b, left, new Vector3((ox + x * (left ? 0.25f : 0.29f)) * s, 0.05f * s, head.z - (left ? 0.10f : 0.05f) * s), new Vector3(x, -0.25f, 0.5f), new Vector3(-x * 0.25f, 0.1f, -1), Vector3.up);
                // 右脚は伸ばし、左脚はひざを少し外へ
                var hip = p.Joint(b, left ? B.LeftUpperLeg : B.RightUpperLeg).at;
                p.ReachLeg(b, left, new Vector3(hip.x + x * (left ? 0.04f : 0.03f) * s, 0.06f * s, hip.z + b.Leg * (left ? 0.86f : 0.99f)), left ? new Vector3(-0.35f, 1, 0) : new Vector3(0.1f, 1, 0), Y(x * 16) * X(-52));
            }
            p.Fingers(0.9f);
            p.yaw = -101; p.view = 40;
        }

        /// 横向きで、ひざを抱えるように丸くなって眠る。右を下に、顔はこちらへ
        public static void LieCurl(Pose p, BodySize b, float t)
        {
            var s = b.height / 1.6f; var breath = Sin(t * 1.3f);
            HipsAt(p, b, new Vector3(-0.22f, 0.115f, -0.16f) * s);
            p[B.Hips] = Z(-90) * X(-8);
            p[B.Spine] = X(20) * Z(3); p[B.Chest] = X(16 - 1.4f * breath); p[B.UpperChest] = X(10 - 1.2f * breath);
            p[B.Neck] = X(4) * Z(-6) * Y(-6); p[B.Head] = X(2 + 1.2f * breath) * Z(-9) * Y(-14);
            var (head, turn) = p.Joint(b, B.Head);
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0;
                var hip = p.Joint(b, left ? B.LeftUpperLeg : B.RightUpperLeg).at;
                // 上の脚は少しずらして重ねる
                p.ReachLeg(b, left, new Vector3(hip.x - (left ? 0.10f : 0.15f) * s, (left ? 0.13f : 0.055f) * s, hip.z + (left ? 0.19f : 0.13f) * s), new Vector3(0.8f, left ? 0.05f : -0.05f, 1), Quaternion.identity);
                p[left ? B.LeftFoot : B.RightFoot] = X(38 + (left ? 3 * Mathf.Max(0, Sin(t * 0.7f)) : 0));
            }
            // 両手をほおの下へ重ねる
            p.ReachArm(b, false, new Vector3(head.x - 0.07f * s, 0.035f * s, head.z + 0.13f * s), new Vector3(-1, -0.2f, 0.6f), new Vector3(1, 0, -0.35f), Vector3.up);
            p.ReachArm(b, true, new Vector3(head.x - 0.09f * s, 0.075f * s, head.z + 0.15f * s), new Vector3(-1, 0.1f, 0.6f), new Vector3(1, -0.1f, -0.15f), Vector3.down);
            p.Fingers(0.5f);
            p.yaw = 34; p.view = 28;
        }

        /// とび移る。k は 0 から 1
        public static void Jump(Pose p, BodySize b, float k)
        {
            var air = Sin(Mathf.PI * Mathf.Clamp01(k));
            Stand(p, b, 0);
            p[B.Spine] = X(6 * air);
            p.Arm(true, 13 + 38 * air, 10 * air, 20);
            p.Arm(false, 13 + 38 * air, 10 * air, 20);
            for (var i = 0; i < 2; i++)
                p.Leg(b, i == 0, new Vector3(i == 0 ? 0.015f : -0.015f, -(b.hipY - b.ankleY) * (1 - (i == 0 ? 0.22f : 0.12f) * air), -0.05f * air), 34 * air, 3);
        }

        /// つままれて吊るされた姿。limp ぶらん、flail バタバタ、curl ちぢこまる。lag は足の遅れ(度)
        public static void Hang(Pose p, float t, float limp, float flail, float curl, float lag, float crouch, float yaw)
        {
            float s = Sin(t * 15), c = Mathf.Cos(t * 15), slow = Sin(t * 2), slow2 = Sin(t * 1.6f + 1);
            p.yaw = yaw;
            p[B.Hips] = Quaternion.identity;
            p[B.Spine] = X(curl * 8 + 4 * crouch) * Z(lag * 0.15f);
            p[B.Neck] = X(limp * 8 + curl * 6) * Z(flail * 4 * c);
            p[B.Head] = X(limp * 8 - flail * 4 + curl * 6) * Z(flail * 5 * c - lag * 0.3f);
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0; var m = left ? 1f : -1f;
                p[left ? B.LeftUpperLeg : B.RightUpperLeg] = X(limp * (-8 + m * 5 * slow) + flail * (-5 + m * 20 * s) - curl * 62 - 26 * crouch) * Z(lag);
                p[left ? B.LeftLowerLeg : B.RightLowerLeg] = X(limp * (17 + m * 6 * slow2) + flail * (36 + m * 28 * c) + curl * 94 + 46 * crouch);
                p[left ? B.LeftFoot : B.RightFoot] = X(limp * 25 + flail * 15 + curl * 10 - 20 * crouch);
                p.Arm(left, 8 + limp * 14 + flail * (46 + m * 24 * s) + curl * 6, limp * 6 + flail * m * 20 * c + curl * 38, 10 + limp * 6 + flail * 20 + curl * 70);
            }
            p.Fingers(0.8f + 0.6f * curl);
        }
    }
}
