using System.Linq;
using UnityEngine;

namespace Mascot
{
    /// にっこりした目の形。VRoid の「喜び」の目は、下まぶたが上がりすぎて目じりも上がり、つり目に見えるので、
    /// 目を閉じる形と混ぜて、目じりを下げ、まん中を少し上げた形を作って足す
    public static class SmileEyes
    {
        public const string Name = "MascotSmileEyes", Joy = "Fcl_EYE_Joy", Close = "Fcl_EYE_Close";

        /// 作れたら true。元になる形を持たないモデルでは、何もしない
        public static bool Add(Transform root)
        {
            var skin = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.sharedMesh != null && r.sharedMesh.GetBlendShapeIndex(Joy) >= 0 && r.sharedMesh.GetBlendShapeIndex(Close) >= 0);
            if (skin == null || !skin.sharedMesh.isReadable) return false;
            float share = 0.3f, tilt = Mathf.Tan(14 * Mathf.Deg2Rad), arch = 0.18f;
            var mesh = skin.sharedMesh; var at = mesh.vertices; int n = at.Length, j = mesh.GetBlendShapeIndex(Joy), c = mesh.GetBlendShapeIndex(Close);
            Vector3[] a = new Vector3[n], an = new Vector3[n], b = new Vector3[n], bn = new Vector3[n], to = new Vector3[n], tn = new Vector3[n];
            mesh.GetBlendShapeFrameVertices(j, mesh.GetBlendShapeFrameCount(j) - 1, a, an, new Vector3[n]); mesh.GetBlendShapeFrameVertices(c, mesh.GetBlendShapeFrameCount(c) - 1, b, bn, new Vector3[n]);
            for (var i = 0; i < n; i++) { to[i] = Vector3.Lerp(a[i], b[i], share); tn[i] = Vector3.Lerp(an[i], bn[i], share); }
            var most = to.Max(d => d.magnitude); if (most < 0.001f) return false;
            foreach (var side in new[] { -1, 1 })
            {
                // よく動く所を目とみなして、閉じたときの真ん中と幅を測る
                var eye = Enumerable.Range(0, n).Where(i => at[i].x * side > 0 && to[i].magnitude > most * 0.35f).Select(i => at[i] + to[i]).ToArray(); if (eye.Length == 0) return false;
                float inner = eye.Min(p => p.x * side), outer = eye.Max(p => p.x * side), half = (outer - inner) / 2, mid = (outer + inner) / 2, y = eye.Average(p => p.y);
                for (var i = 0; i < n; i++)
                {
                    if (at[i].x * side <= 0) continue;
                    var p = at[i] + to[i]; float u = (p.x * side - mid) / half, v = (p.y - y) / half, r = Mathf.Sqrt(u * u + v * v) / 1.5f;
                    to[i].y += Mathf.Exp(-r * r * r * r) * half * (-tilt * u + arch * (1 - u * u));
                }
            }
            mesh.AddBlendShapeFrame(Name, 100, to, tn, new Vector3[n]); skin.sharedMesh = mesh;
            return true;
        }
    }
}
