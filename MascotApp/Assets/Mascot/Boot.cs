using System;
using Kirurobo;
using UnityEngine;

namespace Mascot
{
    /// 起動。カメラと明かりを用意し、設定にある子を読み込む
    public class Boot : MonoBehaviour
    {
        Actor mascot;
        IDesktop desk;
        bool ready;
#if UNITY_STANDALONE_OSX
        readonly Awake awake = new Awake();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Run() => new GameObject("Boot").AddComponent<Boot>();

        static void Mark(string what) { try { using var p = System.Diagnostics.Process.GetCurrentProcess(); Debug.Log($"[mascot] 起動から{(DateTime.Now - p.StartTime).TotalSeconds:F1}秒 {what}"); } catch (Exception) { } }
        async void Start()
        {
            try
            {
                if (Tuning.Wanted(out var who)) { var t = gameObject.AddComponent<Tuning>(); t.Begin(who); if (Environment.GetEnvironmentVariable("MASCOT_TUNE") is string to && to != "") StartCoroutine(t.Try(to)); return; }
                Application.targetFrameRate = 60;
                Application.runInBackground = true;
                var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.clear;
                cam.nearClipPlane = 5; cam.farClipPlane = 30; cam.allowHDR = false;
                var sun = new GameObject("Light").AddComponent<Light>();
                sun.type = LightType.Directional; sun.intensity = 1; sun.transform.rotation = Quaternion.Euler(18, 195, 0);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.22f, 0.22f, 0.24f);

                if (Stage.Wanted) { gameObject.AddComponent<Stage>().Begin(cam, sun); return; }

                var shots = Environment.GetEnvironmentVariable("MASCOT_SHOTS");
                if (!string.IsNullOrEmpty(shots)) desk = new FakeDesktop();
                else
                {
                    var w = new GameObject("Window").AddComponent<UniWindowController>();
                    w.isTransparent = true;
#if UNITY_STANDALONE_OSX
                    desk = new MacDesktop(w);
#elif UNITY_STANDALONE_WIN
                    desk = new WinDesktop(w);
#endif
                }
                // 体の窓を透明にする部品が、窓をつかむまで待つ。先に入力欄やふきだしの窓を作ると、Windowsではそちらをつかんでしまい、
                // 体が枠のある窓の中に閉じこめられる(試し版2で起きた)
                if (UniWindowController.current is UniWindowController body0) { for (var i = 0; i < 600 && body0.windowSize.x < 1; i++) await Awaitable.NextFrameAsync(); if (body0.windowSize.x < 1) Debug.LogWarning("[mascot] 体の窓をつかめない"); else Mark("窓をつかんだ"); }
                TourDesktop tour = null;
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MASCOT_TOUR")))
                {
                    // MASCOT_SHOTS も付けると、画面に出さずに早回しで筋書きだけを確かめる
                    if (desk is FakeDesktop fake) { fake.area = new Rect(0, 49, 1470, 874); fake.ledges.Add(new Ledge { id = 7, finder = true, frame = new Rect(660, 210, 760, 330) }); }
                    desk = tour = new TourDesktop(desk);
                }
                Mark("用意"); var body = new Body();
                var c = CharacterSettings.Load();
                await body.Load(c.ModelPath); body.smileMouth = c.smileMouth; body.size.kimono = c.wear == "kimono"; if (body.size.kimono) body.size.armsOut = Mathf.Clamp(c.armsOut, 0, 30); Mark("体を読んだ");
                // 待っている間に2回呼ばれたときは、先に来た子だけにする。出直しのときは、前の自分が帰るのを少し待つ
                if (!(desk is FakeDesktop)) { for (var i = 0; i < 30 && Crew.Twin(); i++) await System.Threading.Tasks.Task.Delay(100); if (Crew.Twin()) { Debug.Log("[mascot] もう出ているので、帰る");
#if UNITY_STANDALONE_WIN
                        Win.End();
#endif
                        Application.Quit(); return; } Crew.Arrive(); }
                mascot = gameObject.AddComponent<Actor>();
                mascot.settings = c; mascot.desk = desk; mascot.cam = cam; mascot.body = body;
                mascot.root = c.Root;
#if UNITY_STANDALONE_OSX
                if (desk is MacDesktop || tour != null && !tour.Dry) mascot.talk = new MacTalkWindow();
#elif UNITY_STANDALONE_WIN
                if (desk is WinDesktop || tour != null && !tour.Dry) mascot.talk = new WinTalkWindow();
#endif
                mascot.Begin();
                if (desk is FakeDesktop f) gameObject.AddComponent<Shots>().Begin(mascot, f, shots);
                else
                {
                    ready = true;
                    Mark("出た");
                    if (tour == null) Crew.CallAtStart();
#if UNITY_STANDALONE_OSX
                    if (tour == null) awake.Watch();
#endif
                }
                if (tour != null) mascot.BeginTour(tour);
            }
            catch (Exception e) { Debug.LogException(e); Application.Quit(1); }
        }
        void Update()
        {
            if (!ready) return;
            mascot.Tick(Mathf.Min(0.05f, Time.deltaTime));
#if UNITY_STANDALONE_OSX
            awake.Beat(mascot.feet);
            if (desk is MacDesktop && awake.Stuck(UniWindowController.current)) { ready = false; mascot.StartOver(); return; }
#endif
            // 体の上にマウスがある間とメニューが出ている間は、短いクリックを見落とさないよう、細かく見る
            // 立っているときと座っているときは動きが小さいので、描く回数を減らして休ませる
            Application.targetFrameRate = desk is TourDesktop { Dry: true } ? 1000 : !(desk is TourDesktop) && mascot.Pointed ? 60 : mascot.settings.light ? (mascot.Calm ? 20 : 30) : mascot.Calm ? 30 : 60;     // 20より減らすと、上の 0.05 のせいで動きが遅くなる
        }
    }
}
