using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mascot
{
    /// character.json の twitch。耳やしっぽのある子だけに書く
    public class TwitchSettings
    {
        public string[] ears = { };                 // 耳の根元の骨の名前
        public string[] tail = { };                 // しっぽの骨の名前。根元から先へ順に
        public float[] earSeconds = { 3, 8 };       // 次に動かすまでの間(秒)
        public float[] tailSeconds = { 5, 12 };
    }

    /// 耳としっぽを、ときどきピクッと動かす。
    /// 揺れの計算(11010番)のあとに足すので、いつもの揺れはそのまま残る
    [DefaultExecutionOrder(11020)]
    public class Twitch : MonoBehaviour
    {
        const float EarFor = 0.6f, TailFor = 1.5f;
        class Ear { public Transform bone; public Quaternion rest; public float side, at = -9; }
        readonly List<Ear> ears = new List<Ear>();
        Transform[] tail;
        TwitchSettings set;
        float now, nextEar, nextTail, tailAt = -9;

        public static Twitch Add(Transform root, TwitchSettings s)
        {
            var all = root.GetComponentsInChildren<Transform>();
            Transform Find(string n)
            {
                var b = all.FirstOrDefault(x => x.name == n);
                if (b == null) Debug.LogWarning("[mascot] twitch の骨がない: " + n);
                return b;
            }
            var t = root.gameObject.AddComponent<Twitch>();
            t.set = s;
            foreach (var b in s.ears.Select(Find).Where(b => b != null)) t.ears.Add(new Ear { bone = b, rest = b.localRotation, side = Mathf.Sign(b.localPosition.x) });
            t.tail = s.tail.Select(Find).Where(b => b != null).ToArray();
            t.nextEar = Random.Range(s.earSeconds[0], s.earSeconds[1]); t.nextTail = Random.Range(s.tailSeconds[0], s.tailSeconds[1]);
            return t;
        }

        public void Tick(float dt)
        {
            now += dt;
            if (now > nextEar) FlickEars(Random.Range(0, 3));
            if (now > nextTail) FlickTail();
        }
        /// which: 0と1は片方の耳、2は両方
        public void FlickEars(int which)
        {
            for (var i = 0; i < ears.Count; i++) if (which >= 2 || i % 2 == which) ears[i].at = now;
            nextEar = now + EarFor + Random.Range(set.earSeconds[0], set.earSeconds[1]);
        }
        public void FlickTail() { tailAt = now; nextTail = now + TailFor + Random.Range(set.tailSeconds[0], set.tailSeconds[1]); }

        void LateUpdate()
        {
            foreach (var e in ears)
            {
                // ピクッ、ピクッと2回。2回目は小さい
                var t = now - e.at;
                var k = Pulse(t / 0.2f) + 0.65f * Pulse((t - 0.27f) / 0.2f);
                e.bone.localRotation = Quaternion.Euler(-14 * k, 0, -e.side * 26 * k) * e.rest;
            }
            var u = (now - tailAt) / TailFor;
            if (u <= 0 || u >= 1) return;
            var on = Mathf.Sin(Mathf.PI * u);
            // 根元から先へ、波を送る。先ほど大きい
            for (var i = 0; i < tail.Length; i++)
                tail[i].localRotation *= Quaternion.Euler(0, on * (9 + 13f * i / tail.Length) * Mathf.Sin(u * TailFor * 2 * Mathf.PI * 1.9f - i * 0.45f), 0);
        }
        static float Pulse(float x) => x <= 0 || x >= 1 ? 0 : Mathf.Sin(Mathf.PI * Mathf.Sqrt(x));
    }
}
