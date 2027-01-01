using System.Linq;
using System.Threading.Tasks;
using UniGLTF;
using UniVRM10;
using UnityEngine;
using B = UnityEngine.HumanBodyBones;

namespace Mascot
{
    /// VRMの体。姿と表情を受け取って、モデルに伝える
    public class Body
    {
        public BodySize size = new BodySize();
        public Transform root;
        Vrm10Instance vrm;
        readonly Transform[] bones = new Transform[(int)B.LastBone];
        Vector3 hipsRest;
        float blinkAt = 2;
        Vector2 look;
        bool smiles;                            // にっこりした目の形を作れたか

        public async Task Load(string path)
        {
            vrm = await Vrm10.LoadPathAsync(path, awaitCaller: new ImmediateCaller());
            root = vrm.transform;
            foreach (var kv in vrm.Runtime.ControlRig.Bones) bones[(int)kv.Key] = kv.Value.ControlBone;
            hipsRest = bones[(int)B.Hips].localPosition;
            smiles = SmileEyes.Add(root);
            Vector3 P(B b) => vrm.Runtime.ControlRig.Bones.TryGetValue(b, out var c) ? c.InitialTargetGlobalPosition : Vector3.zero;
            foreach (var kv in vrm.Runtime.ControlRig.Bones) size.rest[(int)kv.Key] = kv.Value.InitialTargetGlobalPosition;
            float top = P(B.Head).y;
            foreach (var r in root.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            size.height = top;
            // どんな姿でも描き落とされないように、描く範囲を広げる。身長を測ったあとに行う
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>()) r.localBounds = new Bounds(r.localBounds.center, Vector3.one * 6);
            size.hipY = P(B.LeftUpperLeg).y;
            size.ankleY = P(B.LeftFoot).y;
            size.thigh = Vector3.Distance(P(B.LeftUpperLeg), P(B.LeftLowerLeg));
            size.shin = Vector3.Distance(P(B.LeftLowerLeg), P(B.LeftFoot));
            size.neckY = P(B.Neck).y;
            var toe = P(B.LeftToes);
            size.toe = toe == Vector3.zero ? new Vector2(0.07f * top, size.ankleY) : new Vector2(toe.z - P(B.LeftFoot).z, size.ankleY - toe.y);
            Debug.Log($"[mascot] 体 身長{size.height:F2} 股関節{size.hipY:F2} 足首{size.ankleY:F2} もも{size.thigh:F2} すね{size.shin:F2} 揺れる所{vrm.SpringBone.Springs.Count} 表情{string.Join(",", vrm.Runtime.Expression.ExpressionKeys.Select(k => k.Name))}");
        }

        public void Apply(Pose p)
        {
            for (var i = 0; i < bones.Length; i++) if (bones[i] != null && i != (int)B.LeftEye && i != (int)B.RightEye) bones[i].localRotation = p.q[i];
            bones[(int)B.Hips].localPosition = hipsRest + p.hips;
        }

        /// 頭が窓の中にあって見えない間、髪がはみ出さないように小さくしておく
        public void HideHead(bool hide)
        {
            var h = vrm.Runtime.ControlRig.Bones[B.Head].ControlTarget; var s = hide ? 0.02f : 1;
            if (h.localScale.x != s) h.localScale = Vector3.one * s;
        }

        /// 顔と目を向ける。head は顔も動かす割合(0なら目だけ)。yaw は画面の右が正、pitch は上が正(度)
        public void LookAt(Pose p, float yaw, float pitch, float dt, float head = 1)
        {
            look = Vector2.Lerp(look, new Vector2(yaw, pitch), 1 - Mathf.Exp(-dt / 0.25f));
            // 画面の右は、体から見て左
            var turn = Quaternion.Euler(-look.y * 0.35f * head, -look.x * 0.45f * head, 0);
            bones[(int)B.Head].localRotation = turn * p[B.Head];
            vrm.Runtime.LookAt.LookAtInput = new LookAtInput { YawPitch = new LookAtEyeDirection(-look.x * 0.45f, look.y * 0.4f) };
        }

        /// 表情に入っていない顔の形を、名前でじかに動かす(0〜1)。無いモデルでは何もしない
        public void Morph(string name, float weight)
        {
            if (!morphs.TryGetValue(name, out var m))
                morphs[name] = m = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => (r, i: r.sharedMesh == null ? -1 : r.sharedMesh.GetBlendShapeIndex(name))).FirstOrDefault(x => x.i >= 0);
            if (m.r != null) m.r.SetBlendShapeWeight(m.i, weight * 100);
        }
        readonly System.Collections.Generic.Dictionary<string, (SkinnedMeshRenderer r, int i)> morphs = new System.Collections.Generic.Dictionary<string, (SkinnedMeshRenderer, int)>();

        /// 試すとき用。今の口と表情の重みと、顔の形の実際の値
        internal string FaceNow()
        {
            var e = vrm.Runtime.Expression; var r = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(x => x.sharedMesh != null && x.sharedMesh.GetBlendShapeIndex("EA_aa") >= 0);
            return $"aa{e.GetWeight(ExpressionKey.Aa):0.00} 笑{e.GetWeight(ExpressionKey.Happy):0.00} 緩{e.GetWeight(ExpressionKey.Relaxed):0.00} 形{(r == null ? -1 : r.GetBlendShapeWeight(r.sharedMesh.GetBlendShapeIndex("EA_aa"))):0}";
        }

        /// smile は、笑顔のときに目をどれだけ閉じるか。glad は、笑顔でなくても、にっこりした形で目を閉じる度合い
        /// 笑顔で話すときに、口を何倍開けるか。笑顔の形が口を閉じる子だけ、character.json の smileMouth で大きくする
        public float smileMouth = 1;
        public void Face(float t, ExpressionKey? mood, float weight, float closed = 0, float mouth = 0, float wink = 0, float pout = 0, float smile = 1, float glad = 0)
        {
            if (mood.HasValue && mood.Value.Equals(ExpressionKey.Happy)) mouth = Mathf.Min(1, mouth * smileMouth);
            var e = vrm.Runtime.Expression;
            e.SetWeight(ExpressionKey.Relaxed, 0); e.SetWeight(ExpressionKey.Surprised, 0); e.SetWeight(ExpressionKey.Happy, 0); e.SetWeight(ExpressionKey.Sad, 0); e.SetWeight(ExpressionKey.Angry, 0);
            if (mood.HasValue) e.SetWeight(mood.Value, weight);
            // 笑った目。途中で止まると半目のつり目に見えるので、笑顔が半分をこえたら閉じきる
            var joy = mood.HasValue && mood.Value.Equals(ExpressionKey.Happy) ? weight : 0; var shut = joy;
            if (smiles)
            {
                shut = Pose.Ease((joy - 0.1f) / 0.4f) * smile * (1 - wink); shut = Mathf.Max(shut, glad);
                Morph(SmileEyes.Joy, -joy); Morph(SmileEyes.Name, shut);
            }
            else closed = Mathf.Max(closed, glad);
            // まばたき。笑った目に重ねると、まぶたが行きすぎて、まつげが顔にうまる
            var k = (t - blinkAt) / 0.16f;
            if (k >= 1) { blinkAt = t + Random.Range(1.8f, 5.5f); k = 0; }
            e.SetWeight(ExpressionKey.Blink, Mathf.Max(closed, k > 0 && wink <= 0 ? Mathf.Sin(Mathf.PI * k) : 0) * (1 - Mathf.Clamp01(shut)));
            e.SetWeight(ExpressionKey.Aa, mouth); e.SetWeight(ExpressionKey.Ou, pout); e.SetWeight(ExpressionKey.BlinkRight, wink);
        }
    }
}
