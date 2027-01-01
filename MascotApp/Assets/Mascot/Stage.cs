using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UniVRM10;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Mascot
{
    /// 何人かを並べて座らせ、あいさつの動画の素材を作る。画面には出さず、背景の透けた絵を ffmpeg へ渡す(環境変数 MASCOT_STAGE に筋書きの JSON)
    public class Stage : MonoBehaviour
    {
        class Who { public string id = ""; public float x, z, yaw, height = 1.5f, mouth = 0.8f, shut = -1; [JsonIgnore] public Body body; [JsonIgnore] public float gaze, nod, smile; }
        class Line { public string who = "", wav = ""; public float at; [JsonIgnore] public float[] loud; [JsonIgnore] public float peak; [JsonIgnore] public float End => at + (loud?.Length ?? 0) / 50f; }
        class Script
        {
            public Who[] people = { }; public Line[] lines = { }; public float[] bows = { }, stills = { };      // stills があれば、その時刻の絵だけを撮る
            public float seconds = 30, camY = 0.8f, camZ = 9, pitch = 4, fov = 20, bowFor = 2.4f, bow = 1, sun = 1, ambient = 0.24f, rim = 0;
            public int fps = 30, width = 1920, height = 1080, fine = 2; public string ffmpeg = "/opt/homebrew/bin/ffmpeg", to = "";
        }
        Script s; Camera cam; RenderTexture rt; Texture2D page; Process pipe;

        public static bool Wanted => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MASCOT_STAGE"));
        public async void Begin(Camera c, Light sun)
        {
            try
            {
                cam = c; s = JsonConvert.DeserializeObject<Script>(File.ReadAllText(Environment.GetEnvironmentVariable("MASCOT_STAGE")));
                var root = CharacterSettings.FindRoot(); Time.captureDeltaTime = 1f / s.fps;
                sun.intensity = s.sun; RenderSettings.ambientLight = Color.white * s.ambient;
                if (s.rim > 0) { var r = new GameObject("Rim").AddComponent<Light>(); r.type = LightType.Directional; r.intensity = s.rim; r.color = new Color(1, 0.78f, 0.5f); r.transform.rotation = Quaternion.Euler(24, 12, 0); }
                foreach (var w in s.people)
                {
                    var folder = Path.Combine(root, "Characters", w.id); var set = JsonConvert.DeserializeObject<CharacterSettings>(File.ReadAllText(Path.Combine(folder, "character.json")));
                    w.body = new Body { smileMouth = set.smileMouth }; await w.body.Load(Path.Combine(folder, set.model)); w.body.size.kimono = true; w.body.size.armsOut = set.armsOut;
                    w.body.root.localScale = Vector3.one * (w.height / w.body.size.height);
                }
                foreach (var l in s.lines) l.loud = Outside.Loud(l.wav) ?? throw new Exception("声が読めない " + l.wav);
                // 床より下へたれたすそを隠す
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); Destroy(floor.GetComponent<Collider>()); floor.GetComponent<Renderer>().material = new Material(Shader.Find("Mascot/Floor")); floor.transform.position = new Vector3(0, -0.004f, 0); floor.transform.localScale = Vector3.one * 2;
                foreach (var l in s.lines) l.peak = Mathf.Max(0.01f, l.loud.OrderBy(v => v).ElementAt(l.loud.Length * 9 / 10));      // 声の大きさに関わらず、口がはっきり開くように
                rt = new RenderTexture(s.width * s.fine, s.height * s.fine, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; page = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                cam.targetTexture = rt; cam.nearClipPlane = 1; cam.fieldOfView = s.fov; cam.transform.SetPositionAndRotation(new Vector3(0, s.camY, s.camZ), Quaternion.Euler(s.pitch, 180, 0));
                StartCoroutine(Play());
            }
            catch (Exception e) { Debug.LogException(e); Application.Quit(1); }
        }
        /// 0(起きている)から1(深くおじぎ)まで
        float Bow(float t) { var k = 0f; foreach (var b in s.bows) { var u = (t - b) / s.bowFor; if (u > 0 && u < 1) k = Mathf.Max(k, Mathf.Min(Pose.Ease(u / 0.36f), Pose.Ease((1 - u) / 0.40f))); } return k; }
        void Tick(float t, float dt)
        {
            for (var i = 0; i < s.people.Length; i++)
            {
                var w = s.people[i]; var b = w.body; var own = t + i * 3.7f; var mouth = 0f; Line speaking = null;
                foreach (var l in s.lines)
                {
                    if (t > l.at - 0.35f && t < l.End + 0.25f) { if (speaking == null || l.who == w.id) speaking = l; }
                    if (l.who == w.id && t >= l.at && t < l.End) { var k = Mathf.Clamp((int)((t - l.at) * 50), 1, l.loud.Length - 2); mouth = Mathf.Pow(Mathf.Clamp01((l.loud[k - 1] + l.loud[k] + l.loud[k + 1]) / 3 / l.peak), 0.8f) * w.mouth; }
                }
                var mine = speaking != null && speaking.who == w.id; var all = speaking != null && s.lines.Count(l => Mathf.Abs(l.at - speaking.at) < 0.2f) > 1;
                var bow = Bow(t - i * 0.05f) * s.bow; var p = new Pose();
                KimonoMotions.Seiza(p, b.size, own, 1, bow); p.yaw = w.yaw + 1.2f * Mathf.Sin(own * 0.5f);
                // 話している子は少し前へ乗り出して、うなずく。ほかの子は、その子の方をちらっと見る
                w.nod = Mathf.MoveTowards(w.nod, mine && !all ? 1 : 0, dt / 0.4f); var n = Pose.Ease(w.nod);
                p[HumanBodyBones.Head] *= Pose.X(n * (2 + 2.2f * Mathf.Sin((t - (speaking?.at ?? 0)) * 5.2f))) * Pose.Z(n * 3 * Mathf.Sin(own * 1.3f));
                var other = speaking != null && !mine && !all ? s.people.First(x => x.id == speaking.who) : null;
                w.gaze = Mathf.Lerp(w.gaze, other == null ? 0 : Mathf.Sign(w.x - other.x) * 34, 1 - Mathf.Exp(-dt / 0.3f));
                b.root.SetPositionAndRotation(new Vector3(w.x, 0, w.z), Quaternion.AngleAxis(p.yaw, Vector3.up));
                b.Apply(p); b.LookAt(p, p.yaw + w.gaze, -50 * bow, dt);
                w.smile = Mathf.MoveTowards(w.smile, mine ? 0.75f : 0.6f, dt / 0.5f);
                b.Face(own, ExpressionKey.Happy, w.smile, 0.95f * Pose.Ease((bow / Mathf.Max(0.01f, s.bow) - 0.35f) / 0.4f), mouth, smile: Pose.Ease((Mathf.Sin(own * 0.9f) - 0.55f) * 4) * (mine ? 1 : 0.0f));
                // 笑顔の形は口を開けたままにするので、口の分だけ打ち消して、にっこり閉じた形にする(shut は口角の上がり方。負なら何もしない)
                if (w.shut >= 0) { b.Morph("Fcl_MTH_Joy", -w.smile); b.Morph("Fcl_MTH_Up", w.shut); }
            }
        }
        IEnumerator Play()
        {
            var dt = 1f / s.fps; for (var i = 0; i < 60; i++) { Tick(0, dt); yield return null; }       // 袖と髪が落ち着くまで
            var still = s.stills.Length > 0; var frames = Mathf.RoundToInt(s.seconds * s.fps); byte[] row = null;
            if (!still)
            {
                var info = new ProcessStartInfo(s.ffmpeg, $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {rt.width}x{rt.height} -r {s.fps} -i - -vf vflip,scale={s.width}:{s.height}:flags=area -c:v qtrle -pix_fmt argb \"{s.to}\"") { UseShellExecute = false, RedirectStandardInput = true };
                pipe = Process.Start(info);
            }
            for (var i = 0; i < frames; i++)
            {
                var t = i * dt; Tick(t, dt); yield return new WaitForEndOfFrame();
                if (still && !s.stills.Any(x => Mathf.Abs(x - t) < dt / 2)) continue;
                cam.Render(); RenderTexture.active = rt; page.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); RenderTexture.active = null;
                if (still) File.WriteAllBytes($"{s.to}_{t:00.0}.png", page.EncodeToPNG());
                else { row = page.GetRawTextureData(); pipe.StandardInput.BaseStream.Write(row, 0, row.Length); }
            }
            if (pipe != null) { pipe.StandardInput.Close(); pipe.WaitForExit(20000); }
            foreach (var w in s.people) Debug.Log($"[stage] {w.id} 足元 {cam.WorldToViewportPoint(new Vector3(w.x, 0, w.z)):F3} 頭 {cam.WorldToViewportPoint(new Vector3(w.x, w.height * 0.6f, w.z)):F3}");
            Debug.Log("[stage] できた " + frames); Application.Quit();
        }
    }
}
