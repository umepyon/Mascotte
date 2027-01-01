using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Mascot
{
    /// 同じ画面にいるほかのマスコットと、立つ所をゆずり合う。
    /// 一時フォルダの madomate_mascots に、1秒ごとに自分の体の範囲を書く
    public class Neighbors
    {
        class Spot { public float[] body; public float[] goal; public double placed; public bool busy; }
        static float[] List(Rect r) => new[] { r.x, r.y, r.width, r.height };
        readonly string folder = Environment.GetEnvironmentVariable("NAKAMA_DIR") ?? Path.Combine(Path.GetTempPath(), "madomate_mascots");
        readonly string me = System.Diagnostics.Process.GetCurrentProcess().Id.ToString();
        public Rect? goal;
        public double placed;
        float next;
        int overlapped;

        System.Collections.Generic.IEnumerable<(string pid, Spot s, Rect r)> Others()
        {
            if (!Directory.Exists(folder)) yield break;
            foreach (var f in Directory.GetFiles(folder))
            {
                var pid = Path.GetFileName(f);
                if (pid == me || (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalSeconds > 5) continue;      // 終わった子の分は見ない
                Spot s = null;
                try { s = JsonConvert.DeserializeObject<Spot>(File.ReadAllText(f)); } catch (Exception) { }
                var a = s?.goal ?? s?.body;
                if (a != null && a.Length == 4) yield return (pid, s, new Rect(a[0], a[1], a[2], a[3]));
            }
        }
        public System.Collections.Generic.IEnumerable<Rect> Around { get { foreach (var o in Others()) yield return o.r; } }
        /// except は、数に入れない子のプロセス番号
        public bool Blocked(Rect r, string except = null) { foreach (var o in Others()) if (o.pid != except && o.r.Overlaps(r)) return true; return false; }

        /// 1秒ごとに自分の場所を知らせる。重なったままで、自分がよける番なら true
        public bool Tick(float now, Rect body, bool busy)
        {
            if (now < next) return false;
            next = now + 1;
            try
            {
                Directory.CreateDirectory(folder);
                var tmp = Path.Combine(Path.GetTempPath(), "mascot-spot-" + me);
                File.WriteAllText(tmp, JsonConvert.SerializeObject(new Spot { body = List(body), goal = goal.HasValue ? List(goal.Value) : null, placed = placed, busy = busy },
                    new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));
                var to = Path.Combine(folder, me);
                if (File.Exists(to)) File.Replace(tmp, to, null); else File.Move(tmp, to);
            }
            catch (IOException e) { Debug.LogWarning("[mascot] " + e.Message); }
            var give = false;
            if (!busy && goal == null)
                foreach (var o in Others())
                {
                    if (o.s.goal != null || !o.r.Overlaps(new Rect(body.x + body.width * 0.08f, body.y, body.width * 0.84f, body.height * 0.97f))) continue;
                    if (o.s.busy || (o.s.placed != placed ? placed < o.s.placed : string.CompareOrdinal(me, o.pid) > 0)) give = true;
                }
            overlapped = give ? overlapped + 1 : 0;
            if (overlapped < 2) return false;
            overlapped = 0;
            return true;
        }
        public void Leave() { try { File.Delete(Path.Combine(folder, me)); } catch (IOException) { } }
    }
}
