using System;
using System.Collections.Generic;
using System.Linq;
using UniVRM10;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Mascot
{
    /// 一人分の動き。立つ、歩く、窓に座る、つままれる、を切り替える
    public partial class Actor : MonoBehaviour
    {
        /// 座り方。ふちに腰かける、ぺたんこ座り、体育座り、足を投げ出す。
        /// 寝転がり方。片手でほおづえ、両手でほおづえ、突っ伏す、腕にあごを乗せる、仰向けで爆睡
        public enum Seat { Edge, Flat, Hug, Back, OneHand, TwoHands, Flop, Arms, Sprawl, Curl, CatHands, CatKnees, Seiza }
        static bool Lies(Seat s) => s >= Seat.OneHand && s <= Seat.Curl;
        /// 目を閉じて眠る姿
        static bool Sleeps(Seat s) => s == Seat.Flop || s == Seat.Sprawl || s == Seat.Curl;
        /// 設定の画面に出す、座り方の一覧
        public static (string key, string label)[] SitNames => sitting_ways.Select(w => (w.key, w.label)).ToArray();
        static readonly (string key, Seat seat, string label)[] sitting_ways =
        {
            ("flat", Seat.Flat, "ぺたんこ座り"), ("hug", Seat.Hug, "体育座り"), ("back", Seat.Back, "足を投げ出す"),
            ("catHands", Seat.CatHands, "猫ずわり（手をつく）"), ("catKnees", Seat.CatKnees, "猫ずわり（ひざに手）"),
        };
        /// 着物のときの、床の座り方。character.json の sits の代わりに使う。
        /// ぺたんこ座り、体育座り、足を投げ出す形は、すそが割れて裏地が出るのでしない
        static readonly (string key, Seat seat, string label)[] kimono_ways = { ("seiza", Seat.Seiza, "正座") };
        bool Kimono => Size.kimono;
        Seat[] mySits; string[] sits;
        /// この子ができる、床の座り方
        public Seat[] Sits
        {
            get
            {
                if (mySits != null) return mySits;
                var can = (settings.sits ?? new string[0]).SelectMany(k => sitting_ways.Where(w => w.key == k)).ToArray();
                if (Kimono) can = kimono_ways;
                if (can.Length == 0) can = sitting_ways.Where(w => w.seat == Seat.Hug).ToArray();
                sits = can.Select(w => w.label).Append("‹  もどる").ToArray();
                return mySits = can.Select(w => w.seat).ToArray();
            }
        }
        /// しない座り方を頼まれたら、代わりの座り方にする
        Seat Fit(Seat s) => Kimono && s == Seat.Arms ? Seat.Flop : s == Seat.Edge || Lies(s) || Sits.Contains(s) ? s : Low;
        Seat Low => Kimono ? Seat.Seiza : Sits.Contains(Seat.Flat) ? Seat.Flat : Sits.Contains(Seat.CatHands) ? Seat.CatHands : Sits[0];
        Seat Any()
        {
            if (Kimono) { var i = Random.Range(0, Sits.Length + LieWays.Length); return i < Sits.Length ? Sits[i] : LieWays[i - Sits.Length]; }
            var n = Random.Range(0, Sits.Length + 6); return n < Sits.Length ? Sits[n] : Seat.OneHand + (n - Sits.Length);
        }
        static readonly Seat[] allLies = { Seat.OneHand, Seat.TwoHands, Seat.Flop, Seat.Arms, Seat.Sprawl, Seat.Curl }, kimonoLies = allLies.Where(s => s != Seat.Arms).ToArray();
        /// この子ができる、寝転がり方。着物では、腕にあごを乗せる形はくずれるのでしない
        Seat[] LieWays => Kimono ? kimonoLies : allLies;
        string[] myLies;
        string[] LiePage => myLies ??= LieWays.Select(w => lies[w - Seat.OneHand]).Append(lies[lies.Length - 1]).ToArray();
        bool Lying => state == State.Sit && Lies(sitting);
        /// 寝転がる前と起き上がるときに、いったんこの座り方をはさむ
        Seat Bridge(Seat s) => Kimono ? Low : s == Seat.Sprawl ? Seat.Back : s == Seat.Curl ? Seat.Hug : Low;
        bool kneel, settled;                    // 正座から立つ前に、ひざ立ちになっている。寝た姿から戻るので、はじめから腰をおろしている
        Seat? lieNext; string rise;
        float perk;                             // 猫ずわりのしぐさで、上体を起こす度合い
        public Seat sitting { get; private set; }
        public enum State { Stand, Walk, Jump, Sit, Act, Held, Settle, Land }
        public State state { get; private set; }
        /// マウスで触られそうなとき
        public bool Pointed => menu || desk.OverBody;
        public bool Calm => (state == State.Stand || state == State.Sit) && !menu && !Resizing && gesture == null && now > blendAt + blendFor;
        public CharacterSettings settings;
        public IDesktop desk;
        public Camera cam;
        public Body body;
        public Vector2 feet;                    // 足元の位置(画面のポイント)
        readonly Neighbors neighbors = new Neighbors();

        float now, since;                       // 今の時刻と、今の動きが始まった時刻
        Pose shown = new Pose(), from = new Pose(), target = new Pose();
        float blendAt, blendFor;
        Action then;
        Vector2 start, goal;
        float jumpFor;
        uint seat; Rect seatFrame; float seatX;
        float nextStroll, sitUntil, nextLook;

        BodySize Size => body.size;
        float Height => settings.size;
        float Scale => Height / Size.height;                            // 1メートルが何ポイントか
        float SeatY => ownSeat != null ? ownSeat.height * Height : (Size.hipY - 0.045f * Size.height) * Scale;      // 足元から座面まで
        float SeatDrop => sitting == Seat.Edge ? SeatY : 0;               // 床に座る形なら、窓の上辺が床になる
        float NapeY => Size.neckY * Scale;
        Rect BodyAt(Vector2 p) => BodyAt(p, Lying || state == State.Sit && lieNext.HasValue);
        Rect BodyAt(Vector2 p, bool lie) => lie ? new Rect(p.x - Height * LieHalf, p.y, Height * LieHalf * 2, Height * 0.55f) : new Rect(p.x - Height * 0.23f, p.y, Height * 0.46f, Height);
        const float LieHalf = 0.6f;

        public Twitch twitch;
        public void Begin()
        {
            if (settings.twitch != null) twitch = Twitch.Add(body.root, settings.twitch);
            var a = desk.Areas()[0];
            feet = new Vector2(a.xMax - Height * 0.8f, a.yMin + 8);
            // 出直してきたときは、前にいた所の下に立つ
            if (Crew.TakeSpot() is Vector2 was) { var all = desk.Areas(); var b = all.OrderBy(r => Mathf.Abs(Mathf.Clamp(was.x, r.xMin, r.xMax) - was.x)).First(); feet = new Vector2(Mathf.Clamp(was.x, b.xMin + Height * 0.3f, b.xMax - Height * 0.3f), b.yMin + 8); }
            else feet.x = FreeSpot(feet.x, feet.y) ?? feet.x;
            nextStroll = Random.Range(settings.strollMinutes[0], settings.strollMinutes[1]) * 60;
            _ = Sits;
            LoadOwn(); LoadSnack(); PoseStand(); shown.Blend(target, target, 1);
            Show(0);
            // 初めての返事で待たせないように、声を先に読み込んでおく
            if (!(desk is FakeDesktop)) { WarmVoice(); if (Mind?.kind == "openai") Mind.Early(Persona()); }
        }

        /// 絵が止まったときに、次の自分を呼んでから帰る
        public void StartOver() { Debug.LogWarning($"[mascot] 絵が止まっているので、出直す {DateTime.Now:M/d HH:mm:ss}"); Crew.LeaveSpot(feet); Crew.Call(Crew.Me); Crew.EndSoon(); Application.Quit(); }

        Rect home;                              // いまいる画面
        /// いまいる画面が何番目か。別の画面へ移るのは、つままれたときと、乗っている窓ごと運ばれたときだけ
        int Home(List<Rect> screens)
        {
            var i = screens.IndexOf(home);
            if (i >= 0 && state != State.Held && seat == 0) return i;
            var p = state == State.Held ? pivot : feet + new Vector2(0, Height / 2);
            // 境目で行ったり来たりしないように、少し入ってから移る
            const float inside = 8;
            var to = screens.FindIndex(r => p.x > r.xMin + inside && p.x < r.xMax - inside && p.y > r.yMin + inside && p.y < r.yMax - inside);
            if (to < 0) to = i >= 0 ? i : screens.IndexOf(screens.OrderBy(r => (r.center - p).magnitude).First());
            home = screens[to];
            return to;
        }
        Rect Area() { var i = Home(desk.Screens()); var all = desk.Areas(); return all[Mathf.Min(i, all.Count - 1)]; }
        /// 画面が2つ以上あるとき、窓をいまいる画面の中に収める。
        /// 窓が境目をまたぐと、macOSがどちらの画面の窓か決めかねて、表示が行ったり来たりするため
        Rect Inside(Rect w)
        {
            var all = desk.Screens();
            // ひょっこりのときは、上の端より上へ窓が出ないようにもする
            if (all.Count < 2 && !(state == State.Act && act == Act.Peek)) return w;
            var s = all[Home(all)];
            float wide = Mathf.Min(w.width, s.width), tall = Mathf.Min(w.height, s.height);
            return new Rect(Mathf.Clamp(w.x, s.xMin, s.xMax - wide), Mathf.Clamp(w.y, s.yMin, s.yMax - tall), wide, tall);
        }
        /// 試すとき用。MASCOT_AT=x,y;x,y… で、その場所に5秒ずつ順に立つ
        static readonly string at = Environment.GetEnvironmentVariable("MASCOT_AT");
        int atStep = -1;
        void StandAt()
        {
            var spots = at.Split(';'); var i = Mathf.Min((int)(now / 5), spots.Length - 1); var p = spots[i].Split(',');
            feet = new Vector2(float.Parse(p[0]), float.Parse(p[1])); nextStroll = now + 99;
            if (i == atStep) return;
            atStep = i; home = default; Debug.Log($"[mascot] ここに立つ {feet} 画面{Home(desk.Screens())}");
        }

        void Go(State s, float blend)
        {
            state = s; since = now; gesture = null; EndOwn();
            var old = from; from = shown; shown = old;
            blendAt = now; blendFor = blend;
        }

        // ── 毎フレーム ──
        bool wasLeft, wasRight, pressed;
        Vector2 pressAt; float clickAt = -9;

        public void Tick(float dt)
        {
            now += dt;
            Buttons();
            // 試すとき用。MASCOT_MENU=1〜3 で、メニューを出したままにする
            if (debug && now > 3 && int.TryParse(Environment.GetEnvironmentVariable("MASCOT_MENU"), out var page)) { menu = true; items = page == 2 ? sits : page == 3 ? LiePage : page == 4 ? walks : page == 5 ? plays : page == 6 ? signs : page == 7 ? (minds = MindPage()) : page == 8 ? (tones = TonePage()) : items; if (page == 1) TopMenu(); menuAt = feet + new Vector2(Height * 0.2f, Height * 0.8f); }
            Resize(dt);
            DuetTick(); TuneTick();
            var t = now - since;
            theta = state >= State.Held ? theta : 0;
            target.Clear(); wall = Wall.None; holeSize = 0;
            switch (state)
            {
                case State.Stand:
                    PoseStand();
                    if (debug && at != null) StandAt();
                    if (wish != null && t > 0.35f) { var w = wish; wish = null; w(); }
                    else if (now > nextStroll && !menu) Wander();
                    break;
                case State.Walk:
                    PoseWalk(t, goal.x > start.x);
                    var k = Mathf.Clamp01(WalkSpeed * Scale * t / Mathf.Max(1, Vector2.Distance(start, goal)));
                    feet = Vector2.Lerp(start, goal, k);
                    if (k >= 1) Finish();
                    break;
                case State.Jump:
                    var j = Mathf.Clamp01(t / jumpFor);
                    if (seat != 0) { if (desk.Find(seat, out var f)) seatFrame = f; goal = AimPoint; }
                    Motions.Jump(target, Size, j);
                    feet = Vector2.Lerp(start, goal, j) + new Vector2(0, Height * 0.18f * 4 * j * (1 - j));
                    if (j >= 1) Finish();
                    break;
                case State.Sit:
                    if (lieNext.HasValue && t > 0.75f) { sitting = lieNext.Value; lieNext = null; Go(State.Sit, 0.9f); t = 0; }
                    if (rise != null && t > 0.8f && Kimono && sitting == Seat.Seiza && !kneel) { kneel = true; Go(State.Sit, 0.05f); t = 0; }
                    if (rise != null && t > (kneel ? 0.55f : 0.8f)) { var why = rise; rise = null; GetDown(why); break; }
                    if (sitting == Seat.OneHand || sitting == Seat.TwoHands) Motions.LieChin(target, Size, t, sitting == Seat.TwoHands);
                    else if (sitting == Seat.Flop) Motions.LieFlop(target, Size, t);
                    else if (sitting == Seat.Arms) Motions.LieArms(target, Size, t);
                    else if (sitting == Seat.Sprawl) Motions.LieSprawl(target, Size, t);
                    else if (sitting == Seat.Curl) Motions.LieCurl(target, Size, t);
                    else if (sitting == Seat.Seiza) KimonoMotions.Seiza(target, Size, now, kneel ? 1 - Pose.Ease(t / 0.55f) : settled ? 1 : Pose.Ease((t - 0.85f) / 0.95f));
                    else if (sitting == Seat.Flat) Motions.SitFlat(target, Size, t);
                    else if (sitting == Seat.Hug) Motions.SitHug(target, Size, t);
                    else if (sitting == Seat.CatHands) Motions.SitCatHands(target, Size, t);
                    else if (sitting == Seat.CatKnees) Motions.SitCatKnees(target, Size, t);
                    else if (sitting == Seat.Back) Motions.SitBack(target, Size, t);
                    else PoseEdge(t);
                    perk = Mathf.MoveTowards(perk, Gesturing ? 1 : 0, dt / 0.4f);
                    if (sitting == Seat.CatHands || sitting == Seat.CatKnees) Motions.CatPerk(target, Size, t, perk);
                    if (seat != 0) Follow();
                    else if (now > sitUntil && !menu) GetUp("時間");
                    break;
                case State.Act:
                    Acting(dt, t);
                    break;
                default:
                    Hanging(dt, t);
                    break;
            }
            Gesturize();
            TalkTick();
            if (twitch != null) twitch.Tick(dt);
            Show(dt);
            var busy = state != State.Stand && state != State.Walk || menu;
            if (neighbors.Tick(now, BodyAt(feet), busy) && state == State.Stand)
            {
                var x = FreeSpot(feet.x, feet.y);
                if (x.HasValue && Mathf.Abs(x.Value - feet.x) > 8) WalkTo(new Vector2(x.Value, feet.y), Stand);
            }
        }

        void Finish() { neighbors.goal = null; var d = then; then = null; if (d != null) d(); else Stand(); }

        void Show(float dt)
        {
            var e = Pose.Ease((now - blendAt) / Mathf.Max(0.001f, blendFor));
            shown.Blend(from, target, blendFor <= 0 ? 1 : e);
            var s = Scale;
            // 画面の右は、カメラから見ると世界の -X
            Vector3 World(Vector2 p) => new Vector3(-p.x / s, p.y / s, 0);
            var turn = Quaternion.AngleAxis(-theta * Mathf.Rad2Deg, Vector3.forward);
            var nape = new Vector3(0, Size.neckY - 0.04f * crouch * Size.height, 0);
            var root = World(feet);
            body.root.SetPositionAndRotation(root + nape - turn * new Vector3(0, Size.neckY, 0), turn * Quaternion.AngleAxis(shown.yaw, Vector3.up));
            body.Apply(shown);
            body.HideHead(state == State.Act && act == Act.StuckTail && step == 1 && now - since > 0.1f);
            // 立っているときと座っているときは、カーソルの方を見る
            var head = Pose.Y(shown.yaw) * shown.Joint(Size, HumanBodyBones.Head).at;
            var eye = desk.Cursor - (feet + new Vector2(-head.x, head.y + 0.05f * Size.height) * s);
            var near = !Gesturing && !OwnSigning && (state == State.Stand || state == State.Sit || state == State.Act && act != Act.Skip && act != Act.SnackSkip && act != Act.Bored && act != Act.StuckTail && act != Act.Duet && !Upside) && eye.magnitude < Height * 2.2f;
            // 眠っている度合い。腕にあごを乗せているときは、うとうとする(話している間は目を開ける)
            var sleep = !Lying ? 0 : Sleeps(sitting) ? 1 : sitting == Seat.Arms && !Talking ? Pose.Ease((Mathf.Sin((now - since) * 0.35f - 1.2f) + 0.35f) * 1.6f) : 0;
            asleep = Mathf.MoveTowards(asleep, sleep, dt / 0.6f);
            if (Lying) body.LookAt(shown, asleep > 0.5f ? 0 : (near ? Mathf.Clamp(eye.x / Height * 40, -45, 45) : 0) + shown.yaw + 18, near && asleep < 0.5f ? Mathf.Clamp(eye.y / Height * 35, -30, 25) : 0, dt, 0);
            else if (SidePeeking) body.LookAt(shown, near ? Mathf.Clamp(eye.x / Height * 40, -45, 45) : Glance(act == Act.PeekSide ? side : nook == Nook.Right || nook == Nook.WindowLeft ? 1 : -1), near ? Mathf.Clamp(eye.y / Height * 35, -30, 25) : 0, dt, 0);
            else body.LookAt(shown, near ? Mathf.Clamp(eye.x / Height * 40, -45, 45) + shown.yaw : 0, near ? Mathf.Clamp(eye.y / Height * 35, -30, 25) : 0, dt);
            // 声が鳴っている間は、歩いていても、何をしていても、口を動かす
            var voiced = Mathf.Max(VoiceMouth, HeardMouth);
            if (Gesturing) body.Face(now, face.mood, face.weight, face.closed, Mathf.Max(face.mouth, voiced), face.wink, face.pout, glad: face.glad);
            else if (state == State.Held) body.Face(now, ExpressionKey.Surprised, 0.7f * weight[1], 0, now < lookUntil ? SayMouth : voiced);
            else if (Speaking) body.Face(now, sayLook.mood, SayLookWeight, 0, SayMouth, smile: Pose.Ease((Mathf.Sin(now * 1.1f) + 0.1f) * 4));      // 笑顔で話すときは、ときどき目を開ける
            else if (OwnSigning) body.Face(now, own.smile.Contains(sign) ? ExpressionKey.Happy : ExpressionKey.Relaxed, (own.smile.Contains(sign) ? 0.6f : 0.2f) * Pose.Ease((now - clipAt) / 0.4f), 0, voiced);
            else if (asleep > 0) body.Face(now, ExpressionKey.Relaxed, 0.2f * (1 - asleep), asleep, Mathf.Max(voiced, sitting == Seat.Sprawl ? asleep * (0.22f + 0.1f * Mathf.Sin(now * 1.3f)) : 0));
            else if (Dueting) body.Face(now, duetLook.mood, duetLook.weight, duetLook.closed, Mathf.Max(duetLook.mouth, voiced));
            else if (state == State.Act && act == Act.SnackSkip) body.Face(now, ExpressionKey.Happy, 0.6f * Pose.Ease((now - since + (step > 0 ? 9 : -1)) / 0.4f), 0, voiced);
            else if (state == State.Act && act == Act.Skip) body.Face(now, ExpressionKey.Relaxed, 0.6f, 0, voiced);
            else if (state == State.Act && act == Act.Bored) body.Face(now, ExpressionKey.Sad, 0.35f, 0.3f, voiced);
            else if (state == State.Act && act == Act.StuckFace) body.Face(now, now - since < 1.2f && step == 2 ? ExpressionKey.Surprised : ExpressionKey.Sad, 0.8f, 0, voiced);
            else if (state == State.Act) body.Face(now, ExpressionKey.Relaxed, 0.6f, 0, voiced);
            else if (state == State.Sit) body.Face(now, ExpressionKey.Relaxed, 0.35f, 0, voiced);
            else body.Face(now, ExpressionKey.Relaxed, 0.2f, 0, voiced);

            var full = new Rect(Mathf.Round(feet.x - Height * 1.0f), Mathf.Round(feet.y - Height * 0.14f), Mathf.Round(Height * 2.0f), Mathf.Round(Height * 1.45f));
            var w = Inside(full);
            desk.Place(w);
            // 床に座っている間は、床より下へはみ出した服を隠す
            floor ??= MakeFloor();
            var low = state == State.Sit && sitting != Seat.Edge;
            if (low) floorUntil = now + 0.5f;
            floor.SetActive(low || state == State.Stand && now < floorUntil);
            floor.transform.position = root + new Vector3(0, -0.004f, 0);
            const float far = 12;
            var c = World(full.center);
            // 見下ろすときは、足元を中心にカメラを上へ回す。画面の中の足元の位置は変わらない
            var up = Pose.X(-shown.view);
            cam.transform.SetPositionAndRotation(root + up * (new Vector3(c.x, c.y, far) - root), up * Quaternion.Euler(0, 180, 0));
            cam.ResetProjectionMatrix();
            cam.fieldOfView = 2 * Mathf.Atan(full.height / s / 2 / far) * Mathf.Rad2Deg;
            if (w != full)
            {
                // 窓をずらした分だけ、写す範囲をずらす。カメラは動かさないので、体の見え方と場所は変わらない
                var k = cam.nearClipPlane / far / s; var o = full.center;
                cam.projectionMatrix = Matrix4x4.Frustum((w.xMin - o.x) * k, (w.xMax - o.x) * k, (w.yMin - o.y) * k, (w.yMax - o.y) * k, cam.nearClipPlane, cam.farClipPlane);
            }
            window = w;
            PlaceTalk();
            Walls(root, s, c.x, c.y, far);
            Hearts(root); PlaceSnack(dt);
        }
        Rect window; float asleep;
        GameObject floor; float floorUntil;
        static GameObject MakeFloor()
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Plane);        // 10メートル四方
            Destroy(g.GetComponent<Collider>());
            g.GetComponent<Renderer>().material = new Material(Shader.Find("Mascot/Floor"));
            return g;
        }

        // ── 立つ、歩く ──
        void Stand()
        {
            seat = 0; aim = null; then = null; neighbors.goal = null; crouch = 0; lieNext = null; rise = null;
            nextStroll = now + Random.Range(settings.strollMinutes[0], settings.strollMinutes[1]) * 60;
            Go(State.Stand, kneel ? 0.65f : 0.4f); kneel = settled = false;
        }
        void WalkTo(Vector2 p, Action done)
        {
            if (Vector2.Distance(p, feet) < 8) { done(); return; }
            start = feet; goal = p; then = done; neighbors.goal = BodyAt(p);
            Go(State.Walk, 0.3f);
        }
        void JumpTo(Vector2 p, float seconds, Action done)
        {
            start = feet; goal = p; jumpFor = seconds; then = done;
            Go(State.Jump, 0.15f);
        }
        void Wander()
        {
            // 試すとき用。MASCOT_PAIR=0〜2 で、2人遊びだけをする
            if (debug && int.TryParse(Environment.GetEnvironmentVariable("MASCOT_PAIR"), out var pair)) { if (!Propose((DuetScript.Play)pair)) Stand(); return; }
            // 試すとき用。MASCOT_SEAT=1〜11 で、その座り方だけをする
            if (debug && int.TryParse(Environment.GetEnvironmentVariable("MASCOT_SEAT"), out var only)) { SitDown((Seat)only); return; }
            if (debug && int.TryParse(Environment.GetEnvironmentVariable("MASCOT_GESTURE"), out var sign)) { Do((Gesture)sign); return; }
            if (debug && int.TryParse(Environment.GetEnvironmentVariable("MASCOT_ACT"), out var play)) { if (!Play((Act)play)) Stand(); return; }
            if (settings.calm) { if (Random.value < 0.4f && VisitWindow(Seat.Edge)) return; Stroll(); return; }
            // となりに並んでいる子がいれば、ときどき2人で遊ぶ
            if (Random.value < 0.35f && Propose((DuetScript.Play)Random.Range(0, 3))) return;
            var r = Random.value;
            if (r < 0.25f && VisitWindow()) return;
            if (r < 0.45f) { SitDown(Any()); return; }
            if (r < 0.62f && Play(Random.value < 0.4f ? Act.Peek : (Act)Random.Range((int)Act.Dangle, (int)Act.StuckTail + 1))) return;
            if (r < 0.82f && Play(r >= 0.73f ? Act.Bored : SnackSkips && Random.value < 0.5f ? Act.SnackSkip : Act.Skip)) return;
            Stroll();
        }
        /// その場に座る。窓の上にいるときは、窓の上で座り直す
        public void SitDown(Seat s)
        {
            s = Fit(s);
            if (state == State.Sit && seat != 0)
            {
                if (Lies(s) && !Roomy(seatFrame)) { Debug.Log("[mascot] ここは寝転がるには狭い"); return; }
                if (Lies(s) || Lying) { seatX = Lies(s) ? Mathf.Clamp(seatX, Height * LieHalf, seatFrame.width - Height * LieHalf) : seatX; Settle(s); }
                else if (s != sitting) { sitting = s; TakeSeat(new Ledge { id = seat, frame = seatFrame }, seatFrame.xMin + seatX, 0.35f); }
                return;
            }
            if (state != State.Stand && state != State.Sit) return;
            // 寝転がるときは、体が画面からはみ出さない所まで歩いてから
            var a = Area(); var x = Mathf.Clamp(feet.x, a.xMin + Height * 0.7f, a.xMax - Height * 0.7f);
            if (Lies(s) && state == State.Stand && Mathf.Abs(x - feet.x) > 8) { WalkTo(new Vector2(x, feet.y), () => { seat = 0; Settle(s); }); return; }
            seat = 0; Settle(s);
        }
        /// その場で姿を変える。立つか座るかしていれば、寝転がる前にいったん座る
        void Settle(Seat s)
        {
            rise = null; lieNext = null;
            if (Lies(s) != Lying || Lying && Bridge(s) != Bridge(sitting)) { lieNext = Lies(s) ? s : (Seat?)null; sitting = Lies(s) ? Bridge(s) : s; }
            else sitting = s;
            Rest(Lies(s) && !lieNext.HasValue ? 0.9f : Kimono && s == Seat.Seiza ? 1.15f : 0.7f);
        }
        bool Roomy(Rect f) => f.width > Height * LieHalf * 2.1f;
        /// 寝転がっていれば、起き上がってから下りる
        public void GetUp(string why)
        {
            if (!Lying)
            {
                if (rise != null) return;
                if (!Kimono || sitting != Seat.Seiza || state != State.Sit) { GetDown(why); return; }
                rise = why; kneel = true; lieNext = null; Go(State.Sit, 0.2f); return;      // 正座からは、ひざ立ちになってから立つ
            }
            sitting = Bridge(sitting); lieNext = null; rise = why; settled = true;
            Go(State.Sit, 0.8f);
        }
        void Rest(float blend)
        {
            kneel = settled = false;
            sitUntil = now + Random.Range(settings.sitMinutes[0], settings.sitMinutes[1]) * 60;
            Go(State.Sit, blend);
        }

        /// 画面の端のうち、ふだん過ごす幅。真ん中は作業のじゃまになるので使わない
        (float lo, float hi) Edge()
        {
            var a = Area();
            float near = Mathf.Min(Height * 0.4f, a.width * 0.2f), wide = Mathf.Clamp(a.width * 0.13f, Height * 0.7f, Mathf.Max(Height * 0.7f, a.width * 0.25f));
            return feet.x > a.center.x ? (a.xMax - near - wide, a.xMax - near) : (a.xMin + near, a.xMin + near + wide);
        }
        float? FreeSpot(float x, float y)
        {
            var a = Area(); float lo = a.xMin + Height * 0.25f, hi = a.xMax - Height * 0.25f;
            var spots = new List<float>();
            for (var v = lo; v <= hi; v += 12) spots.Add(v);
            foreach (var v in spots.OrderBy(v => Mathf.Abs(v - x))) if (!neighbors.Blocked(BodyAt(new Vector2(v, y)))) return v;
            return null;
        }
        public void Stroll()
        {
            if (state != State.Stand) return;
            var a = Area(); var e = Edge(); var y = Mathf.Clamp(feet.y, a.yMin + 8, a.yMax - Height);
            for (var i = 0; i < 60; i++)
            {
                var p = new Vector2(Random.Range(e.lo, e.hi), y);
                if (Mathf.Abs(p.x - feet.x) > Height * 0.3f && !neighbors.Blocked(BodyAt(p))) { WalkTo(p, Stand); return; }
            }
            Stand();
        }

        // ── 窓に座る ──
        Vector2 SeatPoint => new Vector2(seatFrame.xMin + seatX, seatFrame.yMax - SeatDrop);
        bool Fits(Rect f)
        {
            var a = Area();
            return f.width > Height * 0.6f && f.height > Height * 0.3f && f.yMax + Height - SeatY < a.yMax && f.yMax > a.yMin + Height * 0.2f;
        }
        /// 上辺のその位置が、手前のウィンドウに隠れていないか
        bool Open(Ledge l, float x, List<Ledge> all)
        {
            foreach (var o in all)
            {
                if (o.id == l.id) return true;
                if (x > o.frame.xMin - Height * 0.12f && x < o.frame.xMax + Height * 0.12f && l.frame.yMax - 2 > o.frame.yMin && l.frame.yMax - 2 < o.frame.yMax) return false;
            }
            return false;
        }
        public bool VisitWindow(Seat? how = null)
        {
            if (state != State.Stand) return false;
            var pick = how.HasValue ? Fit(how.Value) : Random.value < 0.15f ? Seat.Edge : Any();
            sitting = Lies(pick) ? Bridge(pick) : pick;
            var half = Lies(pick) ? LieHalf : 0.25f;
            var all = desk.Windows(); var a = Area(); var e = Edge();
            foreach (var l in all.Where(l => Fits(l.frame) && (!Lies(pick) || Roomy(l.frame))))
            {
                float lo = Mathf.Max(l.frame.xMin, a.xMin, e.lo - Height * 0.3f) + Height * half, hi = Mathf.Min(l.frame.xMax, a.xMax, e.hi + Height * (half + 0.05f)) - Height * half;
                for (var i = 0; i < 12 && lo < hi; i++)
                {
                    var x = Random.Range(lo, hi);
                    if (!Open(l, x, all) || neighbors.Blocked(BodyAt(new Vector2(x, l.frame.yMax - SeatDrop), Lies(pick)))) continue;
                    var id = l.id;
                    WalkTo(new Vector2(x, Mathf.Clamp(feet.y, a.yMin + 8, a.yMax - Height)), () => { lieThen = Lies(pick) ? pick : (Seat?)null; Hop(id, x); });
                    return true;
                }
            }
            Debug.Log("[mascot] 座れるウィンドウがない");
            return false;
        }
        Seat? lieThen;
        void Hop(uint id, float x)
        {
            // 歩いている間に動いたかもしれないので、もう一度見る
            var all = desk.Windows();
            var i = all.FindIndex(l => l.id == id);
            if (i < 0 || !Fits(all[i].frame) || !Open(all[i], x, all)) { Stand(); return; }
            TakeSeat(all[i], x, 0.7f);
        }
        void TakeSeat(Ledge l, float x, float seconds)
        {
            if (sitting == Seat.Edge) { lieThen = null; PickSeat(); }
            aim = null;
            seat = l.id; seatFrame = l.frame; seatX = x - l.frame.xMin;
            JumpTo(SeatPoint, seconds, () =>
            {
                Rest(sitting == Seat.Edge ? 0.3f : 0.6f);
                lieNext = lieThen; lieThen = null; rise = null;
                Debug.Log("[mascot] 窓に腰かけた " + (lieNext ?? sitting));
            });
        }
        /// 座っているウィンドウに付いていく。なくなったり隠れたりしたら下りる
        void Follow()
        {
            if (!desk.Find(seat, out var f)) { GetDown("閉じた"); return; }
            if (f != seatFrame) { seatFrame = f; seatX = Mathf.Clamp(seatX, Height * 0.2f, Mathf.Max(Height * 0.2f, f.width - Height * 0.2f)); if (Lying && !Roomy(f)) { GetUp("狭くなった"); return; } }
            feet = SeatPoint;
            if (now < nextLook) return;
            nextLook = now + 0.33f;
            if (!Fits(f)) GetDown("場所がない");
            else if (!Open(new Ledge { id = seat, frame = f }, feet.x, desk.Windows())) GetDown("隠れた");
            else if (now > sitUntil && !menu) GetUp("時間");
        }
        public void GetDown(string why)
        {
            if (seat == 0) { Stand(); return; }
            Debug.Log("[mascot] 窓から下りる: " + why);
            seat = 0; aim = null; crouch = 0;
            var a = Area();
            JumpTo(new Vector2(Mathf.Clamp(feet.x, a.xMin + Height * 0.25f, a.xMax - Height * 0.25f), a.yMin + 8), 0.8f, Stand);
        }
        bool LedgeHere(out Ledge ledge)
        {
            var all = desk.Windows();
            foreach (var l in all)
            {
                var near = Mathf.Abs(feet.y - l.frame.yMax) < Height * 0.12f || Mathf.Abs(feet.y + SeatY - l.frame.yMax) < Height * 0.12f;
                if (near && feet.x > l.frame.xMin + Height * 0.1f && feet.x < l.frame.xMax - Height * 0.1f && Fits(l.frame) && Open(l, feet.x, all)) { ledge = l; return true; }
            }
            ledge = default; return false;
        }

        // ── つままれる ──
        float theta, omega, legs, crouch, hangYaw;                      // theta は足が画面の右へ振れる角度
        Vector2 pivot, velocity, grab, landing, dropFrom;
        readonly float[] weight = new float[3];                         // ぶらん、バタバタ、ちぢこまる
        int mode; float modeUntil, theta0, yaw0;
        readonly float[] weight0 = new float[3];
        Vector2 Nape => new Vector2(0, NapeY);

        void PickUp()
        {
            then = null; seat = 0; neighbors.goal = null; lieNext = lieThen = null; rise = null; aim = null; wish = null;
            pivot = desk.Cursor; grab = pivot - feet; velocity = Vector2.zero;
            theta = omega = legs = crouch = 0; hangYaw = shown.yaw;
            Array.Clear(weight, 0, 3); mode = 1; modeUntil = now + 1.6f;
            Go(State.Held, 0.18f); Blurt(settings.grabbed);
        }
        void Drop()
        {
            feet = pivot - Vector2.Lerp(grab, Nape, Pose.Ease((now - since) / 0.25f));
            neighbors.placed = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            var a = Area();
            dropFrom = feet;
            landing = new Vector2(Mathf.Clamp(feet.x, a.xMin + Height * 0.25f, a.xMax - Height * 0.25f), Mathf.Clamp(feet.y - Height * 0.06f, a.yMin + 8, a.yMax - Height));
            theta0 = theta; yaw0 = hangYaw; Array.Copy(weight, weight0, 3);
            Go(State.Settle, 0.1f);
        }
        void Hanging(float dt, float t)
        {
            if (state == State.Held)
            {
                // カーソルの加速度をならして、振り子に渡す
                var c = desk.Cursor;
                var v = Vector2.Lerp(velocity, (c - pivot) / Mathf.Max(0.001f, dt), 1 - Mathf.Exp(-dt / 0.045f));
                var acc = (v - velocity) / Mathf.Max(0.001f, dt) / (0.5f * Height);
                pivot = c; velocity = v;
                var push = -0.55f * Mathf.Clamp(acc.x, -80, 80) * Mathf.Cos(theta) - (32 + Mathf.Clamp(acc.y, -20, 40)) * Mathf.Sin(theta) - 1.7f * omega + weight[1] * 5 * Mathf.Sin(t * 15);
                omega += push * dt; theta += omega * dt;
                if (Mathf.Abs(theta) > 0.95f) { theta = Mathf.Sign(theta) * 0.95f; omega *= -0.3f; }
                // 大きく振り回すとバタバタし、そうでなければ時々姿を変える
                if (Mathf.Abs(omega) > 5.5f) { mode = 1; modeUntil = now + 1.8f; }
                else if (now > modeUntil) { mode = new[] { 0, 0, 1, 2 }[Random.Range(0, 4)]; modeUntil = now + Random.Range(1.8f, 3.5f); }
                if (mode == 2 && Mathf.Abs(omega) > 1.5f) mode = 0;
                for (var i = 0; i < 3; i++) weight[i] += ((i == mode ? 1 : 0) - weight[i]) * (1 - Mathf.Exp(-dt / 0.13f));
                legs = Mathf.Lerp(legs, Mathf.Clamp(-omega * 0.07f, -0.4f, 0.4f) * (1 - 0.9f * weight[2]), 1 - Mathf.Exp(-dt / 0.06f));
                hangYaw = Mathf.Lerp(hangYaw, 14 * Mathf.Sin(t * 1.1f), 1 - Mathf.Exp(-dt / 0.3f));
                feet = pivot - Vector2.Lerp(grab, Nape, Pose.Ease(t / 0.25f));
            }
            else if (state == State.Settle)
            {
                var k = Mathf.Clamp01(t / (0.28f + 0.35f * Mathf.Abs(theta0))); var e = Pose.Ease(k);
                theta = theta0 * (1 - e); hangYaw = yaw0 * (1 - e); legs *= 1 - e;
                for (var i = 0; i < 3; i++) weight[i] = weight0[i] * (1 - e);
                feet = Vector2.Lerp(dropFrom, landing, k * k);
                if (k >= 1)
                {
                    theta = 0;
                    // 離した所がウィンドウの上辺の近くなら、そこに腰かける
                    feet = dropFrom;
                    var sit = LedgeHere(out var l);
                    feet = landing;
                    if (sit) { sitting = Seat.Edge; TakeSeat(l, feet.x, 0.35f); return; }
                    state = State.Land; since = now; t = 0;
                }
            }
            else
            {
                var k = t / 0.34f;
                if (k >= 1) { Stand(); return; }
                crouch = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.7f));
            }
            Motions.Hang(target, t, weight[0], weight[1], weight[2], -legs * Mathf.Rad2Deg, crouch, hangYaw);
            if (state == State.Land) LandingLegs();
        }
        /// 着地のときは、足を床に置いたままひざを曲げる
        void LandingLegs()
        {
            var down = 0.04f * crouch * Size.height;
            for (var i = 0; i < 2; i++) target.Leg(Size, i == 0, new Vector3(0, -(Size.hipY - Size.ankleY) + down, 0), 0, 4);
        }

        // ── 大きさ ──
        float wanted, saveAt;
        static readonly bool debug = Environment.GetEnvironmentVariable("MASCOT_DEBUG") == "1";
        public const float MinSize = 200, MaxSize = 900;
        /// キャラクターの上で上下にスライドすると、足元(座っているときは座面)を動かさずに伸び縮みする
        void Resize(float dt)
        {
            if (wanted == 0) wanted = settings.size;
            var s = desk.Scroll;
            if (s != 0 && debug) Debug.Log($"[mascot] スクロール {s} 前面{Application.isFocused} 体の上{desk.OverBody}");
            if (s != 0 && state < State.Held && !menu && desk.OverBody)
            {
                wanted = Mathf.Clamp(wanted * Mathf.Exp(Mathf.Clamp(s, -120, 120) * 0.0018f), MinSize, MaxSize);
                saveAt = now + 0.6f;
            }
            if (Mathf.Abs(wanted - settings.size) > 0.2f) settings.size = Mathf.Lerp(settings.size, wanted, 1 - Mathf.Exp(-dt / 0.06f));
            else if (saveAt > 0 && now > saveAt) { settings.size = wanted; saveAt = 0; settings.SaveSize(); }
        }
        public bool Resizing => saveAt > 0;

        // ── マウス ──
        void Buttons()
        {
            bool l = desk.LeftButton, r = desk.RightButton, over = desk.OverBody;
            if (r && !wasRight) { if (over && state != State.Held) { TopMenu(); menuAt = desk.Cursor; } else menu = false; }
            if (l && !wasLeft)
            {
                if (menu) { var i = MenuItem(desk.Cursor); menu = false; if (i >= 0) Choose(i); }
                else if (over) { pressed = true; pressAt = desk.Cursor; }
            }
            if (pressed && l && state < State.Held && Vector2.Distance(desk.Cursor, pressAt) > 5) PickUp();
            // 2回続けて押すと、話しかける欄を開け閉めする
            if (pressed && !l && state != State.Held) { if (now - clickAt < 0.45f) { clickAt = -9; if (talk.IsOpen) talk.Close(); else OpenTalk(); } else clickAt = now; }
            if (!l) { pressed = false; if (state == State.Held) Drop(); }
            wasLeft = l; wasRight = r;
        }

        public bool MenuOpen => menu;
        bool menu; Vector2 menuAt;
        static readonly string[] basic = { "話しかける", "歩く  ›", "窓に座る", "座る  ›", "寝転がる  ›", "しぐさ  ›", "遊ぶ  ›", "大きさ  ›", "AI  ›", "声  ›", "設定…" };
        static string[] top = basic;
        static readonly string[] sizes = { "大きくする", "小さくする", "‹  もどる" };
        string[] minds = { };
        List<string> absent = new List<string>(); string[] crew = { }, starts = { }; int crewAt, startAt; const int CrewPageSize = 9;
        /// 出ていない子を呼ぶページ。呼べる子が多いときは、9人ずつ
        string[] CrewPage()
        {
            absent = Crew.Missing(); if (crewAt >= absent.Count) crewAt = 0;
            return absent.Skip(crewAt).Take(CrewPageSize).Select(w => Crew.NameOf(w) + "を呼ぶ").Concat(absent.Count > CrewPageSize ? new[] { "次の子たち  ›" } : new string[0]).Append("最初から出す子を選ぶ  ›").Append("‹  もどる").ToArray();
        }
        void ChooseCrew(int i)
        {
            if (crew[i].StartsWith("最初から")) { startAt = 0; items = starts = StartPage(); menu = true; }
            else if (crew[i].StartsWith("次の子")) { crewAt += CrewPageSize; items = crew = CrewPage(); menu = true; }
            else { var w = absent[crewAt + i]; Crew.Call(w); Say(Crew.NameOf(w) + "を呼んだよ。少し待ってね。", 5); }
        }
        /// アプリを開いたときに出る子を選ぶページ。押すたびに切り替わる
        string[] StartPage()
        {
            if (startAt >= Crew.All.Count) startAt = 0; var on = Crew.Starts();
            return Crew.All.Skip(startAt).Take(CrewPageSize).Select(w => (on.Contains(w) ? "● " : "　 ") + Crew.NameOf(w)).Concat(Crew.All.Count > CrewPageSize ? new[] { "次の子たち  ›" } : new string[0]).Append("‹  もどる").ToArray();
        }
        void ChooseStart(int i)
        {
            if (starts[i].StartsWith("次の子")) startAt += CrewPageSize;
            else if (!Crew.FlipStart(Crew.All[startAt + i])) Say("1人は出るようにしておいてね。", 4);
            items = starts = StartPage(); menu = true;
        }
        static readonly string[] duets = DuetScript.Names.Append("‹  もどる").ToArray();
        /// 一番上のメニュー。ほかの子がいれば「みんな」を足す
        void TopMenu()
        {
            var with = state == State.Stand && duet == null ? Partner(out _) : null;
            top = basic.Concat(Crew.All.Count > 1 ? new[] { "みんな  ›" } : new string[0]).Concat(with == null ? new string[0] : new[] { Crew.NameOf(with) + "と遊ぶ  ›" }).Append("終わる").ToArray();
            items = top; menu = true;
        }
        static readonly string[] commonWalks = { "散歩する", "スキップする", "退屈そうに歩く" };
        string[] walks, signs;                  // 好物のある子は、その分が増える(LoadSnack)
        static readonly string[] commonSigns = { "あくび", "伸び", "手を振る", "投げキッス", "グッジョブ", "グッジョブ＋ウインク", "指ハート", "両手でハート", "万歳ジャンプ" };
        static readonly string[] plays = { "どこかからひょっこり", "窓にぶら下がる", "窓に刺さる（顔）", "窓に刺さる（お尻）", "‹  もどる" };
        static readonly string[] lies = { "片手でほおづえ", "両手でほおづえ", "突っ伏して寝る", "腕にあごを乗せる", "爆睡する", "丸くなって昼寝", "‹  もどる" };
        string[] mySigns;
        string[] items = top;
        /// 長い言葉があれば、入るまで広げる
        float ItemW = 190; string[] sized;
        /// 小さくしているときは、窓に収まるように詰める
        float ItemH => Mathf.Min(26, (window.height - 16) / items.Length);
        /// メニューの位置。左上が原点のポイント
        Rect MenuRect()
        {
            var x = Mathf.Clamp(menuAt.x - window.xMin, 4, window.width - ItemW - 4);
            var y = Mathf.Clamp(window.yMax - menuAt.y, 4, window.height - ItemH * items.Length - 12);
            return new Rect(x, y, ItemW, ItemH * items.Length + 8);
        }
        int MenuItem(Vector2 cursor)
        {
            var m = MenuRect(); var p = new Vector2(cursor.x - window.xMin, window.yMax - cursor.y);
            return m.Contains(p) ? Mathf.Clamp((int)((p.y - m.y - 4) / ItemH), 0, items.Length - 1) : -1;
        }
        void Choose(int i)
        {
            if (items != top)
            {
                if (i == items.Length - 1) TopMenu();
                else if (items == walks) { if (i > 0) Play(i == 1 ? Act.Skip : i == 2 ? Act.Bored : Act.SnackSkip); else if (state == State.Sit) GetUp("メニュー"); else Stroll(); }
                else if (items == signs) Do((Gesture)i);
                else if (items == mySigns) { if (i < extras.Length) DoOwn(extras[i]); else Do((Gesture)(i - extras.Length)); }
                else if (items == sizes) { wanted = Mathf.Clamp(wanted * (i == 0 ? 1.12f : 1 / 1.12f), MinSize, MaxSize); saveAt = now + 0.6f; }
                else if (items == minds) { if (i < Brains.Count) UseBrain(Brains[i]); else Forget(); }
                else if (items == tones) ChooseTone(i);
                else if (items == people) ChoosePerson(i);
                else if (items == crew) ChooseCrew(i);
                else if (items == starts) ChooseStart(i);
                else if (items == duets) Propose((DuetScript.Play)i);
                else if (items == plays) Play(i == 0 ? Act.Peek : Act.Dangle + i - 1);
                else SitDown(items == sits ? Sits[i] : LieWays[i]);
                return;
            }
            void Page(string[] page) { items = page; menu = true; }
            if (i == 0) OpenTalk();
            else if (i == 1) Page(walks);
            else if (i == 2) { if (state == State.Sit && seat == 0) Stand(); VisitWindow(); }
            else if (i == 3) Page(sits);
            else if (i == 4) Page(LiePage);
            else if (i == 5) Page(extras.Length > 0 ? mySigns ??= extras.Concat(signs).ToArray() : signs);
            else if (i == 6) Page(plays);
            else if (i == 7) Page(sizes);
            else if (i == 8) Page(minds = MindPage());
            else if (i == 9) Page(tones = TonePage());
            else if (i == 10) Crew.OpenSettings();
            else if (i == top.Length - 1) Application.Quit();
            else if (top[i].StartsWith("みんな")) { crewAt = 0; Page(crew = CrewPage()); }
            else Page(duets);
        }
        string[] MindPage() => Brains.Select(b => (b == Mind ? "● " : "　 ") + b.name).Append("会話を忘れる").Append("‹  もどる").ToArray();
        GUIStyle style;
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * (Screen.width / window.width));
            DrawBubble();
            if (!menu) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = false, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 4, 0, 0) };
            GUI.matrix = Matrix4x4.Scale(Vector3.one * (Screen.width / window.width));
            if (sized != items) { sized = items; ItemW = Mathf.Min(window.width - 8, Mathf.Max(190, items.Max(s => style.CalcSize(new GUIContent(s)).x) + 16)); }
            var m = MenuRect(); var hot = MenuItem(desk.Cursor);
            GUI.DrawTexture(m, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.13f, 0.12f, 0.14f, 1), 0, 7);
            for (var i = 0; i < items.Length; i++)
            {
                var r = new Rect(m.x + 4, m.y + 4 + i * ItemH, m.width - 8, ItemH);
                if (i == hot) GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.62f, 0.25f, 0.16f, 1), 0, 5);
                style.normal.textColor = Color.white;
                style.Draw(r, items[i], false, false, false, false);
            }
        }
        void OnApplicationQuit()
        {
            // どれかがつまずいても、残りの片づけをして、必ず終わる
            foreach (var f in new System.Action[] { neighbors.Leave, Crew.Leave, LeaveDuet, () => voice?.Kill(), () => Mind?.Rest() }) try { f(); } catch (System.Exception e) { Debug.LogException(e); }
#if UNITY_STANDALONE_WIN
            Win.End();
#endif
        }
    }
}
