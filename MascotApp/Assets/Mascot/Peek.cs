using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Mascot
{
    /// どこかからひょっこり。画面の外へ出てから、画面の上下左右や、窓の後ろの、思いがけない所から顔を出す。
    /// 何度か出たら、最後は画面の端から戻ってくる
    public partial class Actor
    {
        enum Nook { Left, Right, Top, Bottom, WindowTop, WindowLeft, WindowRight }
        Nook nook; Nook? lastNook; uint nookWindow; Rect nookFrame; Vector2 nookAt; int peeks; float hideFor, peekFor;
        bool Upside => state == State.Act && act == Act.Peek && step == 2 && nook == Nook.Top;

        bool Leave()
        {
            var r = Area(); var s = feet.x > r.center.x ? 1f : -1f; if (!NoScreen(s, r)) s = -s;
            lastNook = null;
            if (Random.value < 0.5f && NoScreen(s, r))
                WalkTo(new Vector2((s > 0 ? r.xMax : r.xMin) + s * Height * 0.5f, feet.y), () => { neighbors.goal = null; lastNook = s > 0 ? Nook.Right : Nook.Left; BeginAct(Act.Peek, 0.3f); Hide(true); });
            else { line = r.yMin; start = feet; BeginAct(Act.Peek, 0.15f); }
            return true;
        }
        void Hide(bool first = false) { if (first) peeks = Random.Range(1, 4); hideFor = Random.Range(0.7f, 1.8f); Next(1); }

        /// 0 下へとび下りる、1 隠れている、2 顔を出して、引っこむ
        void Peeking(float t)
        {
            if (step == 0)
            {
                var k = t / 0.55f; wall = Wall.Under; wallAt = line;
                feet.y = start.y + Height * (0.55f * k - 1.78f * k * k); Motions.Jump(target, Size, 0.5f);
                if (feet.y < line - Height * 1.2f) { lastNook = Nook.Bottom; Hide(true); }
                return;
            }
            if (step == 1)
            {
                wall = Wall.Under; wallAt = feet.y + Height * 3; ActMotions.PeekBelow(target, Size, now, 1.2f * Size.height, 0);
                if (t < hideFor || menu) return;
                if (peeks-- <= 0 || !FindNook()) { ComeBack(); return; }
                peekFor = Random.Range(2.2f, 4.2f); Next(2);
                return;
            }
            // 場所を移ったばかりは髪がなびくので、おさまるまで隠れておく
            const float wait = 0.6f; var quick = SidePeeking ? PeekSlow : 0.4f; var end = wait + quick + peekFor;
            if (nookWindow != 0)
            {
                var all = desk.Windows(); var i = all.FindIndex(l => l.id == nookWindow);
                // 窓が閉じたり、動いたり、隠れたりしたら、引っこむ
                if ((i < 0 || (all[i].frame.position - nookFrame.position).magnitude > 40 || (all[i].frame.size - nookFrame.size).magnitude > 40) && t < end) { since = now - end; t = end; }
            }
            var o = Pose.Ease((t - wait) / quick) * (1 - Pose.Ease((t - end) / 0.3f)); var bob = Height * 0.012f * Mathf.Sin(t * 2.2f) * o;
            if (nook == Nook.Top || nook == Nook.Bottom || nook == Nook.WindowTop)
            {
                // m は、ふちが足元から体のどの高さに来るか
                var m = Mathf.Lerp(Height * 1.2f, Height * 0.80f, o) - bob; wallAt = nookAt.y;
                if (nook == Nook.Top) { wall = Wall.Above; theta = Mathf.PI; feet = new Vector2(nookAt.x, nookAt.y + m - 2 * NapeY); }
                else { wall = Wall.Under; feet = new Vector2(nookAt.x, nookAt.y - m); }
                ActMotions.PeekBelow(target, Size, now, m / Scale, 0);
            }
            else
            {
                var s = nook == Nook.Right || nook == Nook.WindowLeft ? 1f : -1f; wall = s > 0 ? Wall.Right : Wall.Left; wallAt = nookAt.x;
                feet = new Vector2(PeekX(nookAt.x, s, o), nookAt.y);
                ActMotions.PeekSide(target, Size, now, s, (feet.x - nookAt.x) / Scale, o);
            }
            if (t > end + 0.35f && !menu) { lastNook = nook; Hide(); }
        }

        // 試すとき用。MASCOT_NOOK=0〜6 で、そこからだけ出る
        static readonly string onlyNook = System.Environment.GetEnvironmentVariable("MASCOT_NOOK");
        /// 出られる所を1つ、くじ引きで決める。続けて同じ所からは出ない
        bool FindNook()
        {
            var r = Area(); var all = desk.Windows(); var h = Height;
            var kinds = Enumerable.Range(0, 7).Select(i => (Nook)i).Where(n => n != lastNook).OrderBy(_ => Random.value).ToList();
            if (debug && int.TryParse(onlyNook, out var only)) kinds = new List<Nook> { (Nook)only };
            foreach (var n in kinds)
                for (var i = 0; i < 12; i++)
                {
                    nookWindow = 0; nookFrame = default; Vector2 head;
                    if (n == Nook.Left || n == Nook.Right)
                    {
                        var s = n == Nook.Right ? 1f : -1f; if (!NoScreen(s, r)) break;
                        nookAt = new Vector2(s > 0 ? r.xMax : r.xMin, Random.Range(r.yMin + 8, Mathf.Max(r.yMin + 8, r.yMax - h))); head = nookAt - new Vector2(s * h * 0.2f, 0);
                    }
                    else if (n == Nook.Top || n == Nook.Bottom)
                    {
                        if (n == Nook.Top && Above(r)) break;
                        nookAt = new Vector2(Random.Range(r.xMin + h * 0.3f, r.xMax - h * 0.3f), n == Nook.Top ? r.yMax : r.yMin); head = nookAt - new Vector2(0, n == Nook.Top ? h * 0.3f : h * 0.8f);
                    }
                    else
                    {
                        if (all.Count == 0) break;
                        var l = all[Random.Range(0, all.Count)]; var f = l.frame;
                        if (n == Nook.WindowTop)
                        {
                            float lo = Mathf.Max(f.xMin, r.xMin) + h * 0.3f, hi = Mathf.Min(f.xMax, r.xMax) - h * 0.3f; if (hi < lo || f.yMax + h * 0.3f > r.yMax || f.yMax < r.yMin + h * 0.2f) continue;
                            nookAt = new Vector2(Random.Range(lo, hi), f.yMax); head = nookAt - new Vector2(0, h * 0.8f);
                            if (!Shows(l, nookAt - new Vector2(h * 0.2f, 4), all) || !Shows(l, nookAt - new Vector2(-h * 0.2f, 4), all)) continue;
                        }
                        else
                        {
                            // 顔から手までが窓の高さに入ることと、顔を出すすき間がいる。その下の体は、見えない壁で隠れる
                            var s = n == Nook.WindowLeft ? 1f : -1f; var x = s > 0 ? f.xMin : f.xMax; var tip = x - s * h * 0.45f;
                            float lo = Mathf.Max(f.yMin, r.yMin) - h * 0.35f, hi = Mathf.Min(f.yMax, r.yMax) - h; if (hi < lo || f.width < h * 0.5f || tip < r.xMin || tip > r.xMax) continue;
                            nookAt = new Vector2(x, Random.Range(lo, hi)); head = nookAt - new Vector2(s * h * 0.2f, 0);
                            if (!Shows(l, nookAt + new Vector2(s * 4, h * 0.9f), all) || !Shows(l, nookAt + new Vector2(s * 4, h * 0.55f), all)) continue;
                        }
                        nookWindow = l.id; nookFrame = f;
                    }
                    if (neighbors.Blocked(BodyAt(head))) continue;
                    nook = n; Debug.Log($"[mascot] ひょっこり {n} {nookAt}"); return true;
                }
            return false;
        }
        /// 最後は、画面の端からのぞいて入ってくるか、下からよじ登る
        void ComeBack()
        {
            var r = Area(); var ways = new List<float> { 0 }; foreach (var s in new[] { 1f, -1f }) if (NoScreen(s, r)) ways.Add(s);
            var way = ways[Random.Range(0, ways.Count)]; Debug.Log($"[mascot] 戻ってくる {way}");
            if (way != 0)
            {
                side = way; line = way > 0 ? r.xMax : r.xMin; feet = new Vector2(line + way * Height * 0.5f, r.yMin + 8); act = Act.PeekSide; Next(0);
                return;
            }
            line = r.yMin; feet.x = Random.value < 0.5f ? r.xMin + 1 : r.xMax - 1; var e = Edge();
            feet = new Vector2(FreeSpot(Random.Range(e.lo, e.hi), line + 8) ?? Mathf.Clamp(feet.x, e.lo, e.hi), line - Height * 1.2f); act = Act.PeekBelow; Next(1);
        }
        /// その側の外に、別の画面がつながっていないか
        bool NoScreen(float s, Rect r) { var b = new Rect(s > 0 ? r.xMax + Height * 0.2f : r.xMin - Height * 0.7f, r.yMin, Height * 0.5f, r.height); return !desk.Screens().Any(o => o != home && o.Overlaps(b)); }
        bool Above(Rect r) { var b = new Rect(r.xMin, r.yMax + Height * 0.2f, r.width, Height * 0.5f); return desk.Screens().Any(o => o != home && o.Overlaps(b)); }
    }
}
