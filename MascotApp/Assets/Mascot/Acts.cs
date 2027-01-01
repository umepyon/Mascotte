using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Mascot
{
    /// 遊びの動きの進め方
    public partial class Actor
    {
        public enum Act { Skip, Bored, PeekSide, PeekBelow, Dangle, StuckFace, StuckTail, Duet, SnackSkip, Peek }
        public Act act { get; private set; }
        /// 筋書きの何番目か。のぞく、突き刺さるなどで使う
        public int step { get; private set; }
        Action wish;                            // 立ち上がったら始めること
        float side, line, actUntil, holeX, holeY, swing;
        bool under;                             // 窓の下のふちにぶら下がっている

        void Next(int n, float blend = -1)
        {
            step = n; since = now;
            if (blend >= 0) Go(State.Act, blend);
        }
        void BeginAct(Act a, float blend) { act = a; step = 0; Go(State.Act, blend); }

        /// メニューや気まぐれから呼ぶ。始められなければ false
        public bool Play(Act a)
        {
            if (state == State.Sit) { wish = () => Play(a); GetUp("遊ぶ"); return true; }
            if (state != State.Stand) return false;
            switch (a)
            {
                case Act.Skip: case Act.Bored: return Travel(a);
                case Act.SnackSkip: return SnackSkips && Travel(a);
                case Act.Peek: return Leave();
                case Act.PeekSide: return LeaveSide();
                case Act.PeekBelow: line = Area().yMin; start = feet; BeginAct(a, 0.15f); return true;
                default: return ToWindow(a);
            }
        }

        // ── 歩き方ちがい ──
        bool Travel(Act a)
        {
            var r = Area(); float lo = r.xMin + Height * 0.4f, hi = r.xMax - Height * 0.4f;
            // 真ん中は作業のじゃまになるので、なるべく今いる側で行き来する
            var right = feet.x > r.center.x;
            if (right) lo = Mathf.Max(lo, r.xMax - Mathf.Max(r.width * 0.42f, Height * 2.2f)); else hi = Mathf.Min(hi, r.xMin + Mathf.Max(r.width * 0.42f, Height * 2.2f));
            for (var i = 0; i < 60; i++)
            {
                var p = new Vector2(Random.Range(lo, hi), feet.y);
                if (Mathf.Abs(p.x - feet.x) < Height * Mathf.Lerp(1.2f, 0.4f, i / 40f) || neighbors.Blocked(BodyAt(p))) continue;
                start = feet; goal = p; neighbors.goal = BodyAt(p);
                BeginAct(a, 0.3f);
                return true;
            }
            return false;
        }

        // ── 画面の端 ──
        /// 左右からのぞくときの足元の位置。lean が1で、顔のまん中が端に来る(顔半分だけ見える)
        float PeekX(float edge, float s, float lean) => edge + s * Mathf.Lerp(Height * 0.5f, ActMotions.FaceReach(Size, s) * Scale, lean);
        const float PeekSlow = 0.75f;       // 左右から、そっと顔を出すのにかける秒数
        /// 左右からのぞいている間は、首を振らず、目だけ動かす
        bool SidePeeking => state == State.Act && (act == Act.PeekSide || act == Act.Peek && step == 2 && nook != Nook.Top && nook != Nook.Bottom && nook != Nook.WindowTop);
        /// 出てきて少し止まり、画面の中をちらっと見て、正面に戻り、もう一度見る。画面の右が正
        float Glance(float s) { var t = Mathf.Repeat(now - since - 1.6f, 2.2f); return now - since > 1.6f && t < 1.1f ? -s * 40 : 0; }

        /// 外に別の画面がつながっていない側だけを使う
        bool LeaveSide()
        {
            var r = Area(); var all = desk.Screens();
            bool Outside(float s) { var b = new Rect(s > 0 ? r.xMax + Height * 0.2f : r.xMin - Height * 0.7f, feet.y, Height * 0.5f, Height); return !all.Any(o => o != home && o.Overlaps(b)); }
            side = feet.x > r.center.x ? 1 : -1;
            if (!Outside(side)) side = -side;
            if (!Outside(side)) { Debug.Log("[mascot] のぞける端がない"); return false; }
            line = side > 0 ? r.xMax : r.xMin;
            WalkTo(new Vector2(line + side * Height * 0.5f, feet.y), () => { neighbors.goal = null; BeginAct(Act.PeekSide, 0.3f); });
            return true;
        }

        // ── 窓 ──
        float GripY => ActMotions.Grip(Size) * Scale;
        /// 突き刺さるとき、足元から穴までの高さ
        float WaistY => Size.hipY * Scale;
        bool ToWindow(Act a)
        {
            var all = desk.Windows(); var r = Area();
            // ファインダーがあれば、そちらを先に選ぶ
            foreach (var l in all.OrderBy(l => l.finder ? 0 : 1))
            {
                float lo = Mathf.Max(l.frame.xMin, r.xMin) + Height * 0.32f, hi = Mathf.Min(l.frame.xMax, r.xMax) - Height * 0.32f;
                if (hi < lo) continue;
                for (var i = 0; i < 10; i++)
                {
                    var x = i == 0 ? Mathf.Clamp(feet.x, lo, hi) : Random.Range(lo, hi);
                    if (!Place(a, l, x, r, all)) continue;
                    var id = l.id;
                    WalkTo(new Vector2(x, feet.y), () =>
                    {
                        neighbors.goal = null;
                        var now2 = desk.Windows(); var n = now2.FindIndex(o => o.id == id);
                        if (n < 0 || !Place(a, now2[n], x, Area(), now2)) { Stand(); return; }
                        Leap(a, now2[n], x);
                    });
                    return true;
                }
            }
            Debug.Log("[mascot] 遊べる窓がない " + a);
            return false;
        }
        /// その窓のそこで遊べるか。遊べるなら holeY や under も決める
        bool Place(Act a, Ledge l, float x, Rect r, List<Ledge> all)
        {
            var f = l.frame;
            if (a == Act.Dangle)
            {
                under = f.yMin - GripY > r.yMin + 8 && Shows(l, new Vector2(x, f.yMin + 4), all);
                var y = under ? f.yMin : f.yMax;
                return under || f.yMax - GripY > r.yMin && f.yMax < r.yMax + 2 && Shows(l, new Vector2(x, f.yMax - 4), all) && y > 0;
            }
            if (f.height < Height * 0.5f) return false;
            holeY = Mathf.Clamp(f.center.y, Mathf.Max(f.yMin, r.yMin) + Height * 0.25f, Mathf.Min(f.yMax, r.yMax) - Height * 0.25f);
            if (a == Act.StuckFace && f.yMax + Height * 0.2f > r.yMax + Height) return false;
            var h = Height * 0.18f;
            return Shows(l, new Vector2(x, holeY), all) && Shows(l, new Vector2(x - h, holeY + h), all) && Shows(l, new Vector2(x + h, holeY - h), all);
        }
        /// その点が、手前の窓に隠れていないか
        static bool Shows(Ledge l, Vector2 p, List<Ledge> all)
        {
            foreach (var o in all) { if (o.id == l.id) return o.frame.Contains(p); if (o.frame.Contains(p)) return false; }
            return false;
        }
        void Leap(Act a, Ledge l, float x)
        {
            seat = l.id; seatFrame = l.frame; seatX = x - l.frame.xMin; holeX = seatX; holeY -= l.frame.yMax;
            Debug.Log($"[mascot] 窓で遊ぶ {a} ファインダー{l.finder}");
            aim = a; act = a;
            if (a == Act.Dangle) JumpTo(DanglePoint, 0.6f, () => { actUntil = now + Random.Range(9f, 16f); BeginAct(a, 0.18f); });
            else if (a == Act.StuckFace) JumpTo(new Vector2(x, l.frame.yMax), 0.7f, () => { actUntil = now + Random.Range(10f, 16f); BeginAct(a, 0.2f); });
            else { start = feet; actUntil = now + Random.Range(9f, 14f); BeginAct(a, 0.35f); }
        }
        Act? aim;                               // 飛びつく途中の遊び
        Vector2 DanglePoint => new Vector2(seatFrame.xMin + seatX, (under ? seatFrame.yMin : seatFrame.yMax) - GripY);
        Vector2 Hole => new Vector2(seatFrame.xMin + holeX, seatFrame.yMax + holeY);
        Vector2 AimPoint => aim == Act.Dangle ? DanglePoint : aim == Act.StuckFace ? new Vector2(seatFrame.xMin + seatX, seatFrame.yMax) : SeatPoint;

        /// 遊んでいる窓に付いていく。なくなったら下りる
        bool Attached()
        {
            if (!desk.Find(seat, out var f)) { GetDown("閉じた"); return false; }
            seatFrame = f;
            if (now < nextLook) return true;
            nextLook = now + 0.33f;
            seatX = Mathf.Min(seatX, f.width - 10); holeX = seatX;
            if (Shows(new Ledge { id = seat, frame = f }, act == Act.Dangle ? new Vector2(DanglePoint.x, under ? f.yMin + 4 : f.yMax - 4) : Hole, desk.Windows())) return true;
            GetDown("隠れた"); return false;
        }

        // ── 毎フレーム ──
        void Acting(float dt, float t)
        {
            switch (act)
            {
                case Act.Skip:
                case Act.Bored:
                    var right = goal.x > start.x;
                    float way;
                    if (act == Act.Skip) { ActMotions.Skip(target, Size, t, right, settings.skipArms == "up"); way = ActMotions.SkipSpeed(Size) * t; }
                    else { ActMotions.Bored(target, Size, t, right); way = ActMotions.BoredWay(Size, t); }
                    var k = Mathf.Clamp01(way * Scale / Mathf.Max(1, Vector2.Distance(start, goal)));
                    feet = Vector2.Lerp(start, goal, k);
                    if (k >= 1) Stand();
                    break;

                case Act.SnackSkip:
                    // 0 背中から両手に出す、1 持ってスキップする。着いたら、その場で食べる
                    if (step == 0)
                    {
                        PoseStand(); Gestures.Apply(target, Size, Gesture.Snack, t, false); Carry(t);
                        if (t > Snack.Held) Next(1, 0.3f);
                        break;
                    }
                    ActMotions.Skip(target, Size, t, goal.x > start.x, carry: true); Carry(Snack.Held);
                    var done = Mathf.Clamp01(ActMotions.SkipSpeed(Size) * t * Scale / Mathf.Max(1, Vector2.Distance(start, goal)));
                    feet = Vector2.Lerp(start, goal, done);
                    if (done >= 1) { Stand(); if (Do(Gesture.Snack)) gestureAt = now - Snack.Held; }
                    break;

                case Act.PeekSide:
                    // 0 外で待つ、1 のぞく、2 引っこむ
                    var lean = step == 0 ? 0 : step == 1 ? Pose.Ease(t / PeekSlow) : 1 - Pose.Ease(t / 0.35f);
                    feet.x = PeekX(line, side, lean);
                    ActMotions.PeekSide(target, Size, now, side, (feet.x - line) / Scale, lean);
                    if (step == 0 && t > 0.9f) Next(1);
                    else if (step == 1 && t > 4.2f) Next(2);
                    else if (step == 2 && t > 0.7f)
                    {
                        var p = new Vector2(line - side * Height * Random.Range(0.55f, 0.95f), feet.y);
                        WalkTo(new Vector2(FreeSpot(p.x, p.y) ?? p.x, p.y), Stand);
                    }
                    break;

                case Act.Duet:
                    Dueling(dt);
                    break;

                case Act.Peek:
                    Peeking(t);
                    break;
                case Act.PeekBelow:
                    Below(t);
                    break;

                case Act.Dangle:
                    if (!Attached()) return;
                    swing = 0.13f * Mathf.Sin(t * 2.3f) * (0.5f + 0.5f * Mathf.Sin(t * 0.31f + 1));
                    theta = swing;
                    feet = DanglePoint + new Vector2(Mathf.Sin(swing) * GripY * 0.32f, 0);
                    // 体が傾いても、手は窓のふちから動かさない
                    var turn = Quaternion.Inverse(Quaternion.AngleAxis(-theta * Mathf.Rad2Deg, Vector3.forward));
                    var nape = new Vector3(0, Size.neckY, 0); var off = DanglePoint - feet;
                    ActMotions.Dangle(target, Size, t, nape + turn * (new Vector3(-off.x / Scale, GripY / Scale, 0) - nape), turn, -swing * 60);
                    if (now > actUntil && !menu) GetDown("手をはなす");
                    break;

                case Act.StuckFace:
                    if (!Attached()) return;
                    Face(t);
                    break;
                case Act.StuckTail:
                    if (!Attached()) return;
                    Tail(t);
                    break;
            }
        }

        /// 0 下へとび下りる、1 隠れている、2 顔を出す、3 よじ登る
        void Below(float t)
        {
            wall = Wall.Under; wallAt = line;
            float hid = line - Height * 1.2f, peek = line - Height * 0.80f, y = line + 8, k;
            switch (step)
            {
                case 0:
                    k = t / 0.55f;
                    feet.y = start.y + Height * (0.55f * k - 1.78f * k * k);
                    Motions.Jump(target, Size, 0.5f);
                    if (feet.y > hid) return;
                    var e = Edge(); feet = new Vector2(FreeSpot(Random.Range(e.lo, e.hi), y) ?? feet.x, hid); Next(1);
                    break;
                case 1:
                    ActMotions.PeekBelow(target, Size, now, (line - feet.y) / Scale, 0);
                    if (t > 1.1f) Next(2);
                    break;
                case 2:
                    feet.y = Mathf.Lerp(hid, peek, Pose.Ease(t / 0.4f)) + Height * 0.012f * Mathf.Sin(t * 2.2f) * Mathf.Clamp01(t - 0.4f);
                    ActMotions.PeekBelow(target, Size, now, (line - feet.y) / Scale, 0);
                    if (t > 3.4f) { start = feet; Next(3); }
                    break;
                default:
                    // いったん沈んでから、うんしょと体を持ち上げる
                    k = Mathf.Clamp01((t - 0.25f) / 1.5f);
                    var dip = Height * 0.05f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.35f));
                    feet.y = (k < 0.5f ? Mathf.Lerp(start.y, line - Height * 0.46f, Pose.Ease(k * 2)) : Mathf.Lerp(line - Height * 0.46f, y, Pose.Ease(k * 2 - 1))) - dip;
                    ActMotions.PeekBelow(target, Size, now, (line - feet.y) / Scale, k);
                    if (t > 1.95f) Stand();
                    break;
            }
        }

        /// ときどき力む。0〜1
        static float Effort(float t) => Pose.Ease((Mathf.Sin(t * 1.5f - 0.9f) + 0.25f) * 1.8f);

        /// 0 窓の裏へ落ちる、1 静まる、2 突き破って顔を出す、3 抜ける
        void Face(float t)
        {
            var hole = Hole - new Vector2(0, WaistY);
            if (step == 0)
            {
                wall = Wall.Under; wallAt = seatFrame.yMax;
                feet = new Vector2(Hole.x, seatFrame.yMax - Height * 2.1f * t * t);
                Motions.Jump(target, Size, 0.5f);
                if (feet.y < seatFrame.yMax - Height * 1.2f) Next(1, 0);
                return;
            }
            wall = Wall.Plane; feet = hole;
            var depth = step == 1 ? -1.5f : step == 2 ? Mathf.Lerp(-1.1f, -0.09f, 1 - Mathf.Pow(1 - Mathf.Clamp01(t / 0.16f), 2)) : Mathf.Lerp(-0.09f, 0.75f, Pose.Ease(t / 0.3f));
            holeSize = step == 1 ? 0 : Mathf.Clamp01(t / 0.08f + (step == 3 ? 1 : 0));
            ActMotions.StuckFace(target, Size, t, depth, step == 3 ? 1 : step == 2 && t > 1.2f ? Effort(t - 1.2f) : 0);
            if (step == 1 && t > 0.6f) Next(2);
            else if (step == 2 && now > actUntil && !menu) Next(3);
            else if (step == 3 && t > 0.32f) GetDown("抜けた");
        }
        /// 0 頭からとびこむ、1 突き刺さっている、2 抜ける
        void Tail(float t)
        {
            var hole = Hole - new Vector2(0, WaistY);
            if (step == 0)
            {
                var k = Mathf.Clamp01(t / 0.55f);
                feet = Vector2.Lerp(start, hole, k) + new Vector2(0, Height * 0.12f * 4 * k * (1 - k));
                ActMotions.StuckTail(target, Size, 0, 0.95f, 0);
                if (k >= 1) Next(1);
                return;
            }
            wall = Wall.Plane; feet = hole;
            var depth = step == 1 ? Mathf.Lerp(0.95f, -0.04f, t / 0.11f) : Mathf.Lerp(-0.04f, 0.8f, Pose.Ease(t / 0.3f));
            holeSize = step == 1 ? Mathf.Clamp01((t - 0.02f) / 0.07f) : 1;
            ActMotions.StuckTail(target, Size, t, depth, step == 2 ? 1 : t > 0.9f ? Effort(t - 0.9f) : 0);
            if (step == 1 && now > actUntil && !menu) Next(2);
            else if (step == 2 && t > 0.32f) GetDown("抜けた");
        }

        // ── 見えない壁と穴 ──
        enum Wall { None, Under, Plane, Above, Left, Right }     // なし、ふちより下を隠す、窓の面より奥を隠す、ふちより上、左、右を隠す
        Wall wall; float wallAt, holeSize;
        GameObject board, holeMark;
        /// eye はカメラの位置(メートル)
        void Walls(Vector3 root, float s, float eyeX, float eyeY, float far)
        {
            board ??= MakeBoard();
            holeMark ??= MakeHole();
            board.SetActive(wall != Wall.None);
            holeMark.SetActive(wall == Wall.Plane && holeSize > 0);
            if (wall == Wall.Left || wall == Wall.Right)
            {
                // 画面の右は、世界の -X
                const float z = 1.2f; var x = eyeX + (-wallAt / s - eyeX) * (far - z) / far;
                board.transform.position = new Vector3(x + (wall == Wall.Left ? 5 : -5), eyeY, z);
            }
            else if (wall == Wall.Under || wall == Wall.Above)
            {
                // 体より手前に置くので、遠近の分だけ高さを直す
                const float z = 1.2f; var y = eyeY + (wallAt / s - eyeY) * (far - z) / far;
                board.transform.position = new Vector3(root.x, y + (wall == Wall.Above ? 5 : -5), z);
            }
            else if (wall == Wall.Plane)
            {
                board.transform.position = root;
                holeMark.transform.position = root + new Vector3(0, Size.hipY, 0.004f);
                holeMark.transform.localScale = Vector3.one * (holeSize * Size.height / 1.6f);
            }
        }
        static GameObject MakeBoard()
        {
            var g = MakeFloor(); g.transform.rotation = Quaternion.Euler(90, 0, 0);
            return g;
        }
        /// ぎざぎざに割れた穴。明るいふちと、暗い中
        static GameObject MakeHole()
        {
            var g = new GameObject("Hole");
            var rnd = new System.Random(7);
            const int n = 26; var r = new float[n];
            for (var i = 0; i < n; i++) r[i] = (i % 2 == 0 ? 0.25f : 0.19f) + (float)rnd.NextDouble() * 0.05f + (i % 6 == 0 ? 0.11f : 0);
            for (var layer = 0; layer < 2; layer++)
            {
                var v = new Vector3[n + 1]; var tri = new int[n * 3];
                for (var i = 0; i < n; i++)
                {
                    var a = 2 * Mathf.PI * i / n; var q = layer == 0 ? r[i] + 0.022f : r[i] * 0.94f;
                    v[i + 1] = new Vector3(Mathf.Cos(a) * q * 1.08f, Mathf.Sin(a) * q * 0.95f, layer * 0.003f);
                    tri[i * 3] = 0; tri[i * 3 + 1] = i + 1; tri[i * 3 + 2] = (i + 1) % n + 1;
                }
                v[0] = new Vector3(0, 0, layer * 0.003f);
                var part = new GameObject("part"); part.transform.SetParent(g.transform, false);
                part.AddComponent<MeshFilter>().mesh = new Mesh { vertices = v, triangles = tri };
                part.AddComponent<MeshRenderer>().material = new Material(Shader.Find("Mascot/Hole")) { color = layer == 0 ? new Color(0.90f, 0.91f, 0.94f, 1) : new Color(0.025f, 0.025f, 0.035f, 1) };
            }
            return g;
        }
    }
}
