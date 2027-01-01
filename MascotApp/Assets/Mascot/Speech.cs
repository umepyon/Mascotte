using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UniVRM10;
using UnityEngine;

namespace Mascot
{
    /// 返事を声で話す。口は、音の大きさに合わせて開ける
    public partial class Actor
    {
        const int Rate = 48000, Step = Rate / 50;
        Voice voice; bool voiceLoaded; AudioSource speaker; float voiceAt, makeAt;
        Voice Tts
        {
            get
            {
                if (voiceLoaded) return voice;
                voiceLoaded = true;
                return voice = Voice.Load(root, Application.persistentDataPath, settings.tts, System.IO.Path.Combine(settings.Folder, System.IO.Path.GetFileName(settings.voice)), settings.speakers != null && settings.speakers.TryGetValue(settings.tts ?? "", out var who) ? who : null);
            }
        }
        bool Voiced => settings.speak && Tts != null;
        void WarmVoice() { if (debug && float.TryParse(Environment.GetEnvironmentVariable("MASCOT_REST"), out var rest)) Voice.RestSeconds = rest; voiceAt = Mathf.Max(now, 0.01f); if (Voiced) Tts.Warm(); }
        /// 声の部品に読ませる文。名前は、読み間違えないように character.json の callNames のかなにする
        string Reading(string text)
        {
            foreach (var w in Crew.Others.Append(Crew.Me))
            {
                var kana = Crew.CallNames(w).FirstOrDefault(n => n != "" && n.All(c => c >= 'ぁ' && c <= 'ヿ'));
                if (kana != null) text = text.Replace(Crew.NameOf(w), kana);
            }
            return text.Replace("\n", " ");
        }
        /// 1つの文の声。できた分から話す
        class Take
        {
            public string text; public Task<int> task; public float moved; public bool waited, ready; public readonly ConcurrentQueue<float[]> come = new ConcurrentQueue<float[]>();
            public AudioClip clip; public List<float[]> keep; public int have; public float[] loud; public float loudest = 0.02f;
            public bool Done => task.IsCompleted && come.IsEmpty;
        }
        readonly Queue<(string text, string mood)> lineup = new Queue<(string, string)>(); readonly Queue<Take> takes = new Queue<Take>(); Take making, playing;
        /// 話している途中か、これから話す文があるか
        bool Voicing => making != null || lineup.Count > 0 || takes.Count > 0 || playing != null;
        /// 続けて話す。前の文が終わってから、間をあけずに次の文を話す
        void Speak(string text, string mood)
        {
            if (!Voiced) return;
            foreach (var s in Talk.Sentences(text)) if (s.Any(char.IsLetterOrDigit)) { voiceAt = now; lineup.Enqueue((s, mood)); }
        }
        /// 決まったせりふを1つ言う。返事をしている間や、聞いている間は言わない
        void Blurt(string[] lines)
        {
            if (lines == null || lines.Length == 0 || Thinking || Voicing || Hearing || talk.IsOpen) return;
            var some = lines.Length > 1 ? lines.Where(l => l != blurted).ToArray() : lines; var text = blurted = some[UnityEngine.Random.Range(0, some.Length)];
            askedAt = now; sayLook = new Look { mood = ExpressionKey.Surprised, weight = 0.4f }; Say(text, 3 + 0.17f * text.Length);
            mouthUntil = Voiced ? 0 : now + 0.11f * text.Length; lookUntil = now + 1.4f; canned.Add(text); Speak(text, null);
        }
        // 決まったせりふは、一度作った声をとっておき、次からはすぐに話す
        string blurted; readonly HashSet<string> canned = new HashSet<string>(); readonly Dictionary<string, float[]> kept = new Dictionary<string, float[]>();
        string KeepKey(string text) => $"{settings.tts}|{Tts.speaker}|{text}";
        /// 話すのをやめる
        void Hush()
        {
            var was = Voicing; making = null; lineup.Clear(); foreach (var t in takes) if (t.clip != null) Destroy(t.clip); takes.Clear(); EndTake();
            if (was) { lookUntil = Mathf.Min(lookUntil, now + LookFade); sayUntil = Mathf.Min(sayUntil, now + 4); }
        }
        void SetSpeak(bool on) { Hush(); settings.speak = on; settings.Save("speak", on); if (on) WarmVoice(); else voice?.Close(); Say(on ? "声で話すね。" : "声は出さないでおくね。", 3); if (on) Speak("声で話すね。", null); }

        // ── 声のメニュー ──
        // 仕組み(irodori-cpu、VOICEVOX など)は、みんなで1つ。選ぶのも、データを取るのも、設定の画面の「声のつなぎ方」
        bool trouble, troubled; string[] tones = { }, people = { }; int peopleAt; bool peopleWait; float slowAt;
        const int PeoplePage = 9;
        string[] TonePage()
        {
            var list = new List<string>();
            if (Tts != null && (Tts.Picks || Voice.OwnVoices(Application.persistentDataPath).Count > 0)) list.Add("話す人を選ぶ  ›");
            if (Tts != null) list.Add(settings.speak ? "声を止める" : "声で話す");
            return list.Append("声のつなぎ方…").Append("‹  もどる").ToArray();
        }
        void ChooseTone(int i)
        {
            if (tones[i].StartsWith("話す人")) { peopleAt = 0; ShowPeople(); }
            else if (tones[i].StartsWith("声のつなぎ方")) Crew.OpenSettings(Tuning.Voices);
            else SetSpeak(!settings.speak);
        }
        float fetchAt; bool hinted, lacking; Fetch data; string dataKey;
        /// 今の声の仕組みに、まだ取っていないデータがあれば、それ
        Fetch Lacks()
        {
            if (dataKey != settings.tts) { dataKey = settings.tts; data = Voice.Data(root, Application.persistentDataPath, dataKey); }
            return data != null && !data.Have ? data : null;
        }
        /// 設定の画面で声のデータを取り終わったら、声を使い始める
        void FetchTick()
        {
            if (now < fetchAt) return;
            fetchAt = now + 1; var was = lacking; lacking = Lacks() != null;
            if (was && !lacking && voice == null) { voiceLoaded = false; if (settings.speak) WarmVoice(); }
        }
        /// 声のデータがまだなら、最初に話しかけられたときに一度だけ教える
        void HintVoice()
        {
            if (hinted || !settings.speak || Tts != null) return;
            var f = Lacks(); if (f == null || f.Busy) return;
            hinted = true; Say($"右クリックの「声」→「声のつなぎ方」でデータ（{f.Size}）を入れると、声で話せるよ。", 9);
        }
        void Greet() { WarmVoice(); Say((Tts.Picks ? Tts.Credit + "\n" : "") + "この声で話すね。よろしくね。", 6); Speak("この声で話すね。よろしくね。", null); }
        const string MyVoice = "この子の声"; List<string> folk;
        /// 話す人の一覧。まだ聞いていなければ、聞けたところで開く
        void ShowPeople()
        {
            if (!Tts.Picks) folk = Voice.OwnVoices(Application.persistentDataPath).Prepend(MyVoice).ToList();
            else if (Tts.People == null) { peopleWait = true; Tts.Warm(); Say("だれがいるか聞いてくるね。", 20); return; }
            else folk = Tts.People.Select(s => s.name).ToList();
            var who = Tts.speaker == "" ? MyVoice : Tts.speaker.Split('/')[0];
            var now9 = folk.Skip(peopleAt).Take(PeoplePage).Select(n => (n == who ? "● " : "　 ") + n);
            items = people = now9.Append("次の人たち  ›").Append("‹  もどる").ToArray(); menu = true;
        }
        void ChoosePerson(int i)
        {
            if (i == people.Length - 2) { peopleAt = peopleAt + PeoplePage < folk.Count ? peopleAt + PeoplePage : 0; ShowPeople(); return; }
            Hush(); var name = folk[peopleAt + i]; Tts.speaker = name == MyVoice ? "" : name;
            settings.speakers ??= new Dictionary<string, string>(); settings.speakers[settings.tts] = Tts.speaker;
            settings.Save("speakers", Newtonsoft.Json.Linq.JObject.FromObject(settings.speakers));
            // irodori-cpuは、声のファイルを読み直すために起動し直す
            if (!Tts.Picks) { voice.Kill(); voiceLoaded = false; }
            Greet();
        }

        void SpeechTick()
        {
            FetchTick();
            if (making != null && !voice.Ready && voice.startSeconds > 100 && now > makeAt + (voice.Picks ? 20 : 8) && now > slowAt) { slowAt = now + 60; Say($"{voice.name}の準備をしているよ。初めてのときは、数分かかることがあるよ。", 10); }
            if (peopleWait && Tts?.People != null) { peopleWait = false; saying = ""; menuAt = feet + new Vector2(Height * 0.2f, Height * 0.8f); ShowPeople(); }
            // 聞いている間は黙る(自分の声を聞き取らないように)
            if (talk.Hearing) Hush();
            // 止まってしまったら、部品ごとあきらめる(読み待ちが切れて、下で声なしの返事になる)
            // 準備(声のデータを読む)と、作り始めは、古いパソコンでは長くかかる。音が届いている間は待つ
            if (making != null && (making.come.Count > 0 || !voice.Ready && !making.waited)) { making.moved = now; making.waited = true; }
            if (making != null && voice.Ready && !making.ready) { making.ready = true; making.moved = now; }
            if (making != null && !making.task.IsCompleted && now > making.moved + (!voice.Ready ? voice.startSeconds + 20 : voice.Picks ? 25 : 60)) { Debug.LogWarning($"[mascot] 声が{now - makeAt:0}秒待っても来ない 準備{(voice.Ready ? "ずみ" : "中")}"); making.moved = now; voice.Kill(); }
            // 声が出なかったことは、返事のあとに1回だけ教える
            if (trouble && !Voicing && !Thinking && saying == "") { trouble = false; Say($"{voice?.name}の声が作れなかったよ。「声のつなぎ方」で、ほかの声も選べるよ。", 8); }
            if (making != null && making.task.IsCompleted)
            {
                var t = making; making = null;
                if (t.task.IsFaulted || t.task.Result == 0)
                {
                    Debug.LogWarning("[mascot] 声なし " + t.task.Exception?.GetBaseException().Message); if (!troubled) trouble = troubled = true;
                    // 声を作れなくても、口だけは動かして普通に返事をする
                    if (t.clip == null && t.come.IsEmpty) { mouthUntil = Mathf.Max(now, mouthUntil) + 0.11f * t.text.Length; lookUntil = mouthUntil + 1.4f; sayUntil = now + 3 + 0.17f * saying.Length; }
                }
                else if (t.keep != null) kept[KeepKey(t.text)] = t.keep.SelectMany(s => s).ToArray();
                if (!t.task.IsFaulted && t.task.Result > 0) Debug.Log($"[mascot] 声 {t.task.Result / (float)Rate:0.0}秒を{now - makeAt:0.0}秒で作った");
            }
            if (making == null && lineup.Count > 0)
            {
                var (text, mood) = lineup.Dequeue(); var t = making = new Take { text = text, moved = now }; makeAt = now;
                if (kept.TryGetValue(KeepKey(text), out var ready)) { t.come.Enqueue(ready); t.task = Task.FromResult(ready.Length); }
                else if (canned.Contains(text)) { var keep = t.keep = new List<float[]>(); t.task = Tts.Speak(Reading(text), mood, s => { keep.Add(s); t.come.Enqueue(s); }); }
                else t.task = Tts.Speak(Reading(text), mood, t.come.Enqueue);
                takes.Enqueue(t);
            }
            Play();
            if (Voicing) { lookUntil = Mathf.Max(lookUntil, now + 1.4f); sayUntil = Mathf.Max(sayUntil, now + 4); }
            if (Talking || playing != null) voiceAt = now;
            // しばらく話さなければ、部品を止めてメモリを返す
            else if (voiceAt > 0 && now > voiceAt + Voice.RestSeconds) { voiceAt = 0; voice?.Close(); Mind?.Rest(); Debug.Log("[mascot] 声の部品を休ませた"); }
        }
        const int Ahead = Rate / 5;
        /// 届いた音を足しながら流す。作るのが間に合わなければ、続きが届くまで待つ
        void Play()
        {
            if (playing != null)
            {
                Pour(playing); var at = speaker.timeSamples;
                if (playing.Done && (at >= playing.have || !speaker.isPlaying)) EndTake();
                else if (speaker.isPlaying && !playing.Done && at + Rate / 20 > playing.have) speaker.Pause();
                else if (!speaker.isPlaying && (playing.Done || playing.have > at + Ahead)) speaker.UnPause();
            }
            while (playing == null && takes.Count > 0)
            {
                var t = takes.Peek(); Pour(t);
                if (t.Done && t.have == 0) { takes.Dequeue(); continue; }
                if (!t.Done && t.have < Ahead) return;
                playing = takes.Dequeue(); speaker.clip = t.clip; speaker.timeSamples = 0; speaker.Play(); Debug.Log($"[mascot] 話し始め {now - askedAt:0.0}秒");
            }
        }
        void Pour(Take t)
        {
            if (t.come.IsEmpty) return;
            if (speaker == null)
            {
                speaker = gameObject.AddComponent<AudioSource>(); speaker.spatialBlend = 0; speaker.playOnAwake = false;
                if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
                // 試すときは音を出さない(MASCOT_SOUND=1 で出す)
                speaker.mute = debug && Environment.GetEnvironmentVariable("MASCOT_SOUND") != "1";
            }
            if (t.clip == null)
            {
                // 長さは、できあがるまで分からないので、長めに取っておく(ふつうは1文字0.2秒くらい)
                t.clip = AudioClip.Create("voice", (int)(Rate * (6 + 0.6f * t.text.Length)), 1, Rate, false); t.loud = new float[t.clip.samples / Step + 1];
            }
            var parts = new List<float>(); while (t.come.TryDequeue(out var c)) parts.AddRange(c);
            var s = parts.Take(t.clip.samples - t.have).ToArray(); if (s.Length == 0) return;
            t.clip.SetData(s, t.have);
            for (var i = 0; i < s.Length; i++) t.loud[(t.have + i) / Step] += s[i] * s[i] / Step;
            t.have += s.Length;
            var known = t.loud.Take(t.have / Step).OrderBy(v => v).ToArray();
            if (known.Length > 0) t.loudest = Mathf.Max(0.02f, Mathf.Sqrt(known[(int)(known.Length * 0.95f)]));
        }
        void EndTake()
        {
            if (speaker != null) { speaker.Stop(); speaker.clip = null; }
            if (playing?.clip != null) Destroy(playing.clip); playing = null;
        }
        bool VoiceIdle => playing == null;
        float VoiceMouth
        {
            get
            {
                if (playing == null || !speaker.isPlaying) return 0;
                var i = speaker.timeSamples / Step; var loud = playing.loud;
                float At(int k) => k >= 0 && k < loud.Length ? Mathf.Sqrt(loud[k]) : 0;
                return Mathf.Clamp01((At(i) + At(i + 1) + At(i - 1)) / 3 / playing.loudest) * 0.7f;
            }
        }
    }
}
