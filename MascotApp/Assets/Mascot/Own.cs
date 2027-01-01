using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UniVRM10;
using UnityEngine;
using B = UnityEngine.HumanBodyBones;
using Random = UnityEngine.Random;

namespace Mascot
{
    /// その子だけの動き。character.json の motions に書く。書いていない動きは、みんなで使う動き(Motions.cs)になる
    public class OwnMotions
    {
        public string file = "motions.json";    // このフォルダの中の、記録された動き
        public string stand = "", walk = "";     // 立つ、歩く
        public OwnSeat[] sit = { };              // 窓のふちに腰かける姿。毎回くじ引き
        public string[] talk = { };              // 話している間。順にくり返す
        public string think = "";                // 返事を考えている間
        /// しぐさ。左は返事の [ ] やメニューで使う言葉。みんなのしぐさと同じ言葉なら、立っているときはこちらを使う
        public Dictionary<string, string> signs = new Dictionary<string, string>();
        public string[] idle = { };              // 自分からするしぐさ(signs の言葉)
        public string[] smile = { };             // 笑ってするしぐさ(signs の言葉)
    }
    public class OwnSeat { public string clip = ""; public float height = 0.23f, yaw; }   // height は足元から座面まで(身長に対する割合)

    /// 記録された動き。骨の向きは、T字の姿から見た体全体での向き。x は体の右、y は上、z は前。指だけは、すぐ上の骨から見た向き。
    /// hips は腰の移動(身長に対する割合)、pace は歩く速さ(1秒に進む距離、身長に対する割合)
    public class Clips
    {
        class Clip { public float fps = 30, pace; public int n; public int[] ids = { }, fids = { }; public float[] q = { }, f = { }, hips = { }; }
        class Book { public Dictionary<string, Clip> clips = new Dictionary<string, Clip>(); }
        Dictionary<string, Clip> clips;
        readonly Quaternion[] all = new Quaternion[(int)B.LastBone];

        public static Clips Load(string path)
        {
            try
            {
                var c = JsonConvert.DeserializeObject<Book>(File.ReadAllText(path)).clips;
                foreach (var k in c.Keys.ToArray())
                {
                    var v = c[k];
                    if (v.n > 1 && v.fps > 0 && v.q.Length == v.n * v.ids.Length * 4 && v.f.Length == v.n * v.fids.Length * 4 && v.hips.Length == v.n * 3 && v.ids.Concat(v.fids).All(i => i >= 0 && i < (int)B.LastBone)) continue;
                    Debug.LogWarning("[mascot] 動きの記録がおかしい " + k); c.Remove(k);
                }
                return new Clips { clips = c };
            }
            catch (Exception e) { Debug.LogWarning($"[mascot] 動きの記録が読めない {e.Message}"); return null; }
        }
        public bool Has(string name) => !string.IsNullOrEmpty(name) && clips.ContainsKey(name);
        public float Length(string name) => Has(name) ? (clips[name].n - 1) / clips[name].fps : 0;
        public float Pace(string name) => Has(name) ? clips[name].pace : 0;

        static int Above(int i)
        {
            switch ((B)i)
            {
                case B.Hips: return -1;
                case B.LeftLowerLeg: return (int)B.LeftUpperLeg; case B.RightLowerLeg: return (int)B.RightUpperLeg;
                case B.LeftFoot: return (int)B.LeftLowerLeg; case B.RightFoot: return (int)B.RightLowerLeg;
                case B.Chest: return (int)B.Spine; case B.UpperChest: return (int)B.Chest;
                case B.Neck: case B.LeftShoulder: case B.RightShoulder: return (int)B.UpperChest;
                case B.Head: return (int)B.Neck;
                case B.LeftUpperArm: return (int)B.LeftShoulder; case B.RightUpperArm: return (int)B.RightShoulder;
                case B.LeftLowerArm: return (int)B.LeftUpperArm; case B.RightLowerArm: return (int)B.RightUpperArm;
                case B.LeftHand: return (int)B.LeftLowerArm; case B.RightHand: return (int)B.RightLowerArm;
                default: return (int)B.Hips;        // 太ももと背骨
            }
        }
        static readonly int[] order = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 54, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18 };

        /// t 秒のときの姿を写す
        public void Put(Pose p, BodySize b, string name, float t, bool loop)
        {
            if (!clips.TryGetValue(name, out var c)) return;
            var at = (loop ? Mathf.Repeat(t, Length(name)) : t) * c.fps; var i = Mathf.Clamp((int)at, 0, c.n - 2); var k = Mathf.Clamp01(at - i);
            Quaternion Q(float[] v, int w, int m) { int x = (i * w + m) * 4, y = x + w * 4; return Quaternion.Slerp(new Quaternion(v[x], v[x + 1], v[x + 2], v[x + 3]), new Quaternion(v[y], v[y + 1], v[y + 2], v[y + 3]), k); }
            Vector3 H(int j) => new Vector3(c.hips[j * 3], c.hips[j * 3 + 1], c.hips[j * 3 + 2]);
            var known = new bool[all.Length];
            for (var m = 0; m < c.ids.Length; m++) { all[c.ids[m]] = Q(c.q, c.ids.Length, m); known[c.ids[m]] = true; }
            foreach (var id in order)
            {
                var up = Above(id); var above = up < 0 ? Quaternion.identity : all[up];
                if (!known[id]) all[id] = above;                    // 記録にない骨は、すぐ上の骨に付いていく
                p.q[id] = Quaternion.Inverse(above) * all[id];
            }
            for (var m = 0; m < c.fids.Length; m++) p.q[c.fids[m]] = Q(c.f, c.fids.Length, m);
            p.hips = Vector3.Lerp(H(i), H(i + 1), k) * b.height;
        }
    }

    public partial class Actor
    {
        Clips clips; OwnMotions own = new OwnMotions(); OwnSeat ownSeat;
        string sign, playingClip; float clipAt; int talkTurn;
        string[] extras = { };                  // みんなのしぐさにない、その子だけのしぐさ
        void LoadOwn()
        {
            if (settings.motions == null) return;
            clips = Clips.Load(Path.Combine(settings.Folder, Path.GetFileName(settings.motions.file))); if (clips == null) return;
            own = settings.motions;
            own.signs = own.signs.Where(s => clips.Has(s.Value)).ToDictionary(s => s.Key, s => s.Value);
            own.sit = own.sit.Where(s => clips.Has(s.clip)).ToArray(); own.talk = own.talk.Where(clips.Has).ToArray(); own.idle = own.idle.Where(own.signs.ContainsKey).ToArray();
            extras = own.signs.Keys.Where(s => !Talk.Gestures.ContainsKey(s)).ToArray();
            Talk.Extras = extras; PickSeat();
            Debug.Log($"[mascot] その子だけの動き しぐさ[{string.Join(" ", own.signs.Keys)}] 座り方{own.sit.Length}");
        }
        /// 腰かける姿をくじ引きで決める
        void PickSeat() { if (own.sit.Length > 0) ownSeat = own.sit[Random.Range(0, own.sit.Length)]; }
        bool OwnWalk => clips != null && clips.Has(own.walk);
        float WalkSpeed => OwnWalk ? clips.Pace(own.walk) * Size.height * Mathf.Sin(Motions.WalkYaw * Mathf.Deg2Rad) : Motions.WalkSpeed(Size);
        void PoseWalk(float t, bool right)
        {
            if (!OwnWalk) { Motions.Walk(target, Size, t, right); return; }
            clips.Put(target, Size, own.walk, t, true); target.yaw = right ? -Motions.WalkYaw : Motions.WalkYaw;
        }
        void PoseEdge(float t)
        {
            if (ownSeat == null) { Motions.Sit(target, Size, t); return; }
            clips.Put(target, Size, ownSeat.clip, t, true); target.yaw = ownSeat.yaw;
        }
        /// 立っているとき。しぐさ、話す手ぶり、考える姿があれば、立ち姿の代わりにする
        void PoseStand()
        {
            var t = now - clipAt;
            // 終わりの少し前から、立ち姿へもどる
            if (playingClip != null && playingClip != own.think && t > clips.Length(playingClip) - 0.4f) { sign = null; Change(null); }
            if (playingClip != null && playingClip == own.think && sign == null && !(Thinking && !flow.begun)) Change(null);
            if (clips != null && playingClip == null && sign == null && !menu)
            {
                if (own.talk.Length > 0 && Mouthing && now > blendAt + blendFor) Change(own.talk[talkTurn++ % own.talk.Length]);
                else if (clips.Has(own.think) && Thinking && !flow.begun && now > askedAt + 0.4f) Change(own.think);
            }
            if (playingClip != null) clips.Put(target, Size, playingClip, now - clipAt, playingClip == own.think && sign == null);
            else if (clips != null && clips.Has(own.stand)) clips.Put(target, Size, own.stand, now, true);
            else Motions.Stand(target, Size, now);
            if (sign != null) { nextStroll = Mathf.Max(nextStroll, now + 1); nextFidget = Mathf.Max(nextFidget, now + 30); }
        }
        /// 今の姿から、なめらかに次の動きへ移る。clip が null なら立ち姿
        void Change(string clip)
        {
            playingClip = clip; clipAt = now;
            var old = from; from = shown; shown = old; blendAt = now; blendFor = 0.4f;
        }
        bool Mouthing => playing != null || Hearing || now < mouthUntil;
        bool OwnSigning => sign != null && state == State.Stand;
        /// その子だけのしぐさをする
        public bool DoOwn(string name)
        {
            if (clips == null || !own.signs.TryGetValue(name, out var clip)) return false;
            if (state == State.Sit) { wish = () => DoOwn(name); GetUp("しぐさ"); return true; }
            if (state != State.Stand) return false;
            gesture = null; sign = name; Change(clip); return true;
        }
        void EndOwn() { sign = null; playingClip = null; }
    }
}
