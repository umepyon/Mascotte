using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Mascot
{
    /// 設定の画面で変えられたことを、出ている子が自分で取り入れる
    public partial class Actor
    {
        float tuneAt; DateTime tuned;
        DateTime TuneStamp()
        {
            var files = new[] { Path.Combine(settings.Folder, "character.json"), Path.Combine(root, "settings.json") }.AsEnumerable(); var ai = Path.Combine(root, "AI"); if (Directory.Exists(ai)) files = files.Concat(Directory.GetFiles(ai, "*.json"));
            return files.Select(File.GetLastWriteTimeUtc).Max();
        }
        void TuneTick()
        {
            if (now < tuneAt || desk is FakeDesktop) return;
            tuneAt = now + 1;
            if (Crew.ToldToGo()) { Application.Quit(); return; }
            var at = TuneStamp(); if (tuned == default) { tuned = at; return; }
            if (at == tuned || Resizing) return;
            CharacterSettings n; try { n = CharacterSettings.Load(); } catch (Exception e) { Debug.LogWarning("[mascot] 設定が読めない " + e.Message); return; }
            tuned = at; var s = settings;
            // 体が変わるときは、起動し直す
            if (n.ModelPath != s.ModelPath) { Debug.Log("[mascot] モデルが変わったので、出直す"); Crew.Call(Crew.Me); Application.Quit(); return; }
            s.name = n.name; s.you = n.you; s.persona = n.persona; s.quarrel = n.quarrel; s.grabbed = n.grabbed; s.skipArms = n.skipArms; s.calm = n.calm; s.smileMouth = body.smileMouth = n.smileMouth; s.signs = n.signs; if (s.snack != n.snack) { s.snack = n.snack; LoadSnack(); }
            if (!s.strollMinutes.SequenceEqual(n.strollMinutes)) { s.strollMinutes = n.strollMinutes; nextStroll = now + UnityEngine.Random.Range(n.strollMinutes[0], n.strollMinutes[1]) * 60; }
            if (n.light != s.light) { s.light = n.light; Debug.Log("[mascot] 軽い動き " + s.light); }
            s.sitMinutes = n.sitMinutes; if (!(s.sits ?? new string[0]).SequenceEqual(n.sits ?? new string[0])) { s.sits = n.sits; mySits = null; _ = Sits; }
            if (Mathf.Abs(n.size - s.size) > 0.6f) wanted = n.size;
            var had = Mind?.Key; var model = Mind?.model;
            if (!Thinking) { brains = null; s.ai = n.ai; if (Mind?.Key != had || Mind?.model != model) { flow = new Flow(); Debug.Log("[mascot] AIが変わった " + Mind?.Key); } } else tuned = default(DateTime).AddTicks(1);
            string By(CharacterSettings c) => c.speakers != null && c.speakers.TryGetValue(c.tts ?? "", out var w) ? w : "";
            if (n.tts != s.tts || By(n) != By(s) || n.voice != s.voice)
            {
                var whole = n.tts != s.tts; Hush(); voice?.Kill(); voiceLoaded = false; s.tts = n.tts; s.speakers = n.speakers; s.voice = n.voice; s.speak = n.speak; Debug.Log("[mascot] 声が変わった " + s.tts + " " + By(s));
                // 仕組みを変えるとみんなが一斉に気づくので、声では話さずに準備だけする。話す人を変えたときは、その子だけが話す
                if (s.speak && Tts != null) { if (whole) { WarmVoice(); Say($"声を{Tts.name}にしたよ。" + (Tts.Picks ? "\n" + Tts.Credit : ""), 5); } else Greet(); }
            }
            else if (n.speak != s.speak) { Hush(); s.speak = n.speak; if (s.speak) { WarmVoice(); Say("声で話すね。", 3); Speak("声で話すね。", null); } else { voice?.Close(); Say("声は出さないでおくね。", 3); } }
            s.speakers = n.speakers;
            Debug.Log("[mascot] 設定を取り入れた");
        }
    }
}
