using UnityEngine;
using B = UnityEngine.HumanBodyBones;

namespace Mascot
{
    /// 体の寸法(メートル)。モデルごとに違うので、読み込んだときに測る
    public class BodySize
    {
        public float height;            // 頭のてっぺんまで
        public float hipY;              // 股関節の高さ
        public float thigh, shin;
        public float ankleY;            // 足首の高さ
        public Vector2 toe;             // 足首から見た、つま先の付け根(前、下)
        public float neckY;
        public bool kimono;             // 着物を着ているか。小股で歩き、跳ねない
        public float armsOut;           // 下ろした腕を、体からさらに離す角度。長い袖が体に入らないようにする。着物の子だけ
        public float Leg => thigh + shin;
        /// 頭が大きくて、真上に伸ばした腕が頭に入る度合い(0〜1)。1なら、腕を外へ開いて頭をよける
        public float BigHead
        {
            get
            {
                Vector3 up = rest[(int)B.LeftUpperArm].Value, low = rest[(int)B.LeftLowerArm].Value, hand = rest[(int)B.LeftHand].Value;
                // 真上に伸ばした手首が、頭のてっぺんからどれだけ下になるか(身長との比)。0.018 までは、髪飾りやまとめ髪の分
                var under = (height - up.y - Vector3.Distance(up, low) - Vector3.Distance(low, hand)) / height;
                return Mathf.Clamp01((under - 0.018f) / 0.008f);
            }
        }
        public readonly Vector3?[] rest = new Vector3?[(int)B.LastBone];     // T字の姿での関節の位置。ない骨は null
    }

    /// 全身の姿。どの骨も、T字の姿からの回転で表す。
    /// 向きは、体の右が +X、上が +Y、前が +Z
    public class Pose
    {
        public readonly Quaternion[] q = new Quaternion[(int)B.LastBone];
        public Vector3 hips;            // 腰の移動
        public float yaw;               // 体の向き。0で正面、負で画面の右
        public float view;              // カメラが見下ろす角度。0で真横
        public void Clear() { for (var i = 0; i < q.Length; i++) q[i] = Quaternion.identity; hips = Vector3.zero; yaw = view = 0; }
        public Pose() { for (var i = 0; i < q.Length; i++) q[i] = Quaternion.identity; }

        public Quaternion this[B b] { get => q[(int)b]; set => q[(int)b] = value; }

        public void Blend(Pose from, Pose to, float k)
        {
            for (var i = 0; i < q.Length; i++) q[i] = Quaternion.Slerp(from.q[i], to.q[i], k);
            hips = Vector3.Lerp(from.hips, to.hips, k);
            yaw = Mathf.Lerp(from.yaw, to.yaw, k);
            view = Mathf.Lerp(from.view, to.view, k);
        }

        public static Quaternion X(float d) => Quaternion.AngleAxis(d, Vector3.right);
        public static Quaternion Y(float d) => Quaternion.AngleAxis(d, Vector3.up);
        public static Quaternion Z(float d) => Quaternion.AngleAxis(d, Vector3.forward);
        public static float Ease(float v) { v = Mathf.Clamp01(v); return v * v * (3 - 2 * v); }

        /// 腕を下ろした姿。open は体から離す角度、swing は前へ振る角度、elbow はひじの曲げ
        public void Arm(bool left, float open, float swing, float elbow, float twist = 0)
        {
            var s = left ? 1f : -1f;
            this[left ? B.LeftShoulder : B.RightShoulder] = Z(s * 4);
            this[left ? B.LeftUpperArm : B.RightUpperArm] = X(-swing) * Z(s * (86 - open)) * X(twist);
            this[left ? B.LeftLowerArm : B.RightLowerArm] = Y(s * elbow);
        }

        /// 力を抜いて軽く曲げた指。curl は曲げ具合
        public void Fingers(float curl = 1)
        {
            for (var side = 0; side < 2; side++)
            {
                var s = side == 0 ? 1f : -1f;
                var first = (int)(side == 0 ? B.LeftThumbProximal : B.RightThumbProximal);
                q[first] = Y(s * 12) * Z(s * 8);
                q[first + 1] = Y(s * 10); q[first + 2] = Y(s * 12);
                for (var f = 1; f < 5; f++)
                {
                    q[first + f * 3] = Z(s * (12 + 3 * f) * curl);
                    q[first + f * 3 + 1] = Z(s * (22 + 2 * f) * curl);
                    q[first + f * 3 + 2] = Z(s * 14 * curl);
                }
            }
        }

        static readonly System.Collections.Generic.Dictionary<B, B> above = new System.Collections.Generic.Dictionary<B, B>
        {
            { B.Spine, B.Hips }, { B.Chest, B.Spine }, { B.UpperChest, B.Chest }, { B.Neck, B.UpperChest }, { B.Head, B.Neck },
            { B.LeftShoulder, B.UpperChest }, { B.LeftUpperArm, B.LeftShoulder }, { B.LeftLowerArm, B.LeftUpperArm }, { B.LeftHand, B.LeftLowerArm },
            { B.RightShoulder, B.UpperChest }, { B.RightUpperArm, B.RightShoulder }, { B.RightLowerArm, B.RightUpperArm }, { B.RightHand, B.RightLowerArm },
            { B.LeftUpperLeg, B.Hips }, { B.LeftLowerLeg, B.LeftUpperLeg }, { B.LeftFoot, B.LeftLowerLeg },
            { B.RightUpperLeg, B.Hips }, { B.RightLowerLeg, B.RightUpperLeg }, { B.RightFoot, B.RightLowerLeg },
        };
        /// 今の姿での、関節の位置と向き(体の向き)
        public (Vector3 at, Quaternion turn) Joint(BodySize b, B bone)
        {
            if (bone == B.Hips) return (b.rest[0].Value + hips, this[B.Hips]);
            var p = above[bone];
            while (b.rest[(int)p] == null) p = above[p];
            var (at, turn) = Joint(b, p);
            return b.rest[(int)bone] == null ? (at, turn) : (at + turn * (b.rest[(int)bone].Value - b.rest[(int)p].Value), turn * this[bone]);
        }

        /// 腕や脚を、先端が決まった所に届くように曲げる。goal は手首か足首の位置、knee はひじやひざを向ける方向
        void Reach(BodySize b, B up, B low, B end, Vector3 goal, Vector3 knee, Vector3 straight, Vector3 hinge)
        {
            var from = Joint(b, up).at;
            float l1 = Vector3.Distance(b.rest[(int)up].Value, b.rest[(int)low].Value), l2 = Vector3.Distance(b.rest[(int)low].Value, b.rest[(int)end].Value);
            var line = goal - from;
            var d = Mathf.Clamp(line.magnitude, Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.9995f);
            line = line.normalized;
            var along = (l1 * l1 - l2 * l2 + d * d) / (2 * d);
            var side = Vector3.ProjectOnPlane(knee, line).normalized;
            var mid = line * along + side * Mathf.Sqrt(Mathf.Max(0, l1 * l1 - along * along));
            var axis = Vector3.Cross(mid, line * d - mid).normalized;
            var zero = Quaternion.Inverse(Quaternion.LookRotation(straight, hinge));
            var u = Quaternion.LookRotation(mid, axis) * zero;
            var v = Quaternion.LookRotation(line * d - mid, axis) * zero;
            var p = above[up];
            while (b.rest[(int)p] == null) p = above[p];
            this[up] = (Quaternion.Inverse(Joint(b, p).turn) * u).normalized;
            this[low] = (Quaternion.Inverse(u) * v).normalized;
        }
        public void ReachLeg(BodySize b, bool left, Vector3 ankle, Vector3 knee, Quaternion foot)
        {
            B low = left ? B.LeftLowerLeg : B.RightLowerLeg, end = left ? B.LeftFoot : B.RightFoot;
            Reach(b, left ? B.LeftUpperLeg : B.RightUpperLeg, low, end, ankle, knee, Vector3.down, Vector3.right);
            this[end] = Quaternion.Inverse(Joint(b, low).turn) * foot;
        }
        /// fingers は指の向き、palm は手のひらの向き
        public void ReachArm(BodySize b, bool left, Vector3 wrist, Vector3 elbow, Vector3 fingers, Vector3 palm)
        {
            B low = left ? B.LeftLowerArm : B.RightLowerArm, end = left ? B.LeftHand : B.RightHand;
            var straight = left ? Vector3.left : Vector3.right;
            Reach(b, left ? B.LeftUpperArm : B.RightUpperArm, low, end, wrist, elbow, straight, left ? Vector3.up : Vector3.down);
            var hand = Quaternion.LookRotation(fingers, -palm) * Quaternion.Inverse(Quaternion.LookRotation(straight, Vector3.up));
            this[end] = Quaternion.Inverse(Joint(b, low).turn) * hand;
        }

        /// 足首を決まった所に置く。ankle は股関節から見た位置(体の向き)、toe はつま先の下がる角度
        public void Leg(BodySize b, bool left, Vector3 ankle, float toe, float kneeOut = 0)
        {
            var d = Mathf.Clamp(ankle.magnitude, 0.2f * b.Leg, b.Leg * 0.9995f);
            var a = Mathf.Acos(Mathf.Clamp((b.thigh * b.thigh + d * d - b.shin * b.shin) / (2 * b.thigh * d), -1, 1)) * Mathf.Rad2Deg;
            var k = 180 - Mathf.Acos(Mathf.Clamp((b.thigh * b.thigh + b.shin * b.shin - d * d) / (2 * b.thigh * b.shin), -1, 1)) * Mathf.Rad2Deg;
            // 先に前後、次に左右へ傾ける。ひざは kneeOut だけ外へ向ける
            var side = Mathf.Atan2(ankle.x, -ankle.y) * Mathf.Rad2Deg;
            var front = -Mathf.Atan2(ankle.z, new Vector2(ankle.x, ankle.y).magnitude) * Mathf.Rad2Deg;
            var aim = Z(side) * X(front) * Y((left ? -1 : 1) * kneeOut);
            var up = aim * X(-a); var low = aim * X(-a + k);
            var hip = this[B.Hips];
            this[left ? B.LeftUpperLeg : B.RightUpperLeg] = Quaternion.Inverse(hip) * up;
            this[left ? B.LeftLowerLeg : B.RightLowerLeg] = Quaternion.Inverse(up) * low;
            this[left ? B.LeftFoot : B.RightFoot] = Quaternion.Inverse(low) * (Y((left ? -1 : 1) * kneeOut) * X(toe));
        }
    }
}
