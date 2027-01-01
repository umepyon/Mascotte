using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Mascot
{
    /// キャラクターのフォルダにある character.json の中身
    public class CharacterSettings
    {
        public string name = "";
        public string model = "model.vrm";      // このフォルダから見たVRMの場所
        public float size = 380;                // 画面での身長(ポイント)
        public float[] strollMinutes = { 1, 3 };
        public float[] sitMinutes = { 1, 3 };

        /// できる座り方。flat ぺたんこ座り、hug 体育座り、back 足を投げ出す、catHands と catKnees 猫ずわり。
        /// ぺたんこ座りは女の子だけなので、書いてある子だけがする
        public string[] sits = { "hug", "back" };
        /// 着ているもの。kimono なら着物の動きにする(小股で歩く、跳ねない、床では正座)。空ならいつもの動き
        public string wear = "";
        public float armsOut = 8;               // 着物のとき、袖が体に入らないように腕を離す角度(度)。肩幅の細い子は大きめにする
        public string skipArms = "swing";       // スキップの腕。swing は振る、up はひじを曲げて横に上げる
        public string snack = "";               // 食べる動き。squid(イカ焼き。持ってスキップもする)、juice(赤いジュース)、niboshi(煮干し)
        /// けんかのせりふ。言い分を2つ、そっぽを向くとき、あやまるとき
        public string[] quarrel = { "もう！", "しらない！", "ふんっ", "ごめんね" };
        /// 持ち上げられたときのせりふ。どれか1つを言う。空なら黙っている
        public string[] grabbed = { "わっ、どこへ行くの？" };
        /// 性格や話し方。1行に1つ
        public string[] persona = { };
        public string ai = "";                  // 使うAI。AI フォルダのファイル名。空なら settings.json の ai
        public string voice = "voice.gguf";     // このフォルダの中の、声のファイル。なければ声なし
        /// 声の仕組みごとの、話す人。{"voicevox": "四国めたん"} のように書く。「名前/スタイル」でもよい
        public Dictionary<string, string> speakers = new Dictionary<string, string>();
        public bool speak = true;               // 声で話すか(右クリックで切り替え)
        public OwnMotions motions;              // その子だけの動き。ない子には書かない
        public OutsideVoice hear;               // 口を合わせる、アプリの外の声
        public float smileMouth = 1;            // 笑顔で話すときに、口を何倍開けるか
        public bool calm;                       // 落ち着いた子。自分からは、散歩、窓に腰かける、motions の idle だけをする
        public string[] signs;                  // 返事に付けるしぐさのうち、みんなのもの。書かなければ全部
        public TwitchSettings twitch;            // 耳としっぽ。ない子には書かない

        [JsonIgnore] public string you = "あなた";  // 使う人の呼び名。settings.json に書く
        /// 声の仕組み。みんなで同じものを使う。settings.json に書く。TTS フォルダのファイル名
        [JsonIgnore] public string tts = "irodori";
        /// 描く回数を減らして、パソコンを休ませる。みんなで同じ。settings.json の light
        [JsonIgnore] public bool light;
        [JsonIgnore] public string Root;
        [JsonIgnore] public string Folder;
        [JsonIgnore] public string ModelPath => Path.GetFullPath(Path.Combine(Folder, model));

        /// settings.json のあるフォルダ。アプリの場所から上へ順に探す。なければ、アプリの中に入れてあるものを使う
        public static string FindRoot()
        {
            var env = Environment.GetEnvironmentVariable("MASCOT_HOME");
            if (!string.IsNullOrEmpty(env)) return env;
            for (var d = new DirectoryInfo(Application.dataPath); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "settings.json"))) return d.FullName;
            var packed = Path.Combine(Application.dataPath, "Resources", "Mascotte");
            if (File.Exists(Path.Combine(packed, "settings.json"))) return Unpack(packed, Path.Combine(Application.persistentDataPath, "home"), Application.buildGUID);
            throw new FileNotFoundException("settings.json が見つかりません");
        }

        /// アプリの中身は書きかえられないので、最初の1回だけ home へ写す。
        /// アプリが新しくなったときは、つなぎ方(AI、TTS)と声の部品だけを入れ替える。設定とキャラクターには触らない
        public static string Unpack(string from, string home, string version)
        {
            var mark = Path.Combine(home, "version.txt");
            if (!File.Exists(Path.Combine(home, "settings.json")))
            {
                // 途中で止まっても、半分だけのものが残らないように、別の名前で写してから置きかえる
                var half = home + "." + System.Diagnostics.Process.GetCurrentProcess().Id;
                CopyAll(from, half); File.WriteAllText(Path.Combine(half, "version.txt"), version);
                if (Directory.Exists(home)) Directory.Move(home, home + ".old-" + DateTime.Now.ToString("yyyyMMddHHmmss"));
                Directory.Move(half, home);
            }
            else if (!File.Exists(mark) || File.ReadAllText(mark) != version)
            {
                foreach (var part in new[] { "AI", "TTS", "Voice" }) CopyAll(Path.Combine(from, part), Path.Combine(home, part));
                File.WriteAllText(mark, version);
            }
            return home;
        }
#if UNITY_STANDALONE_OSX
        [System.Runtime.InteropServices.DllImport("libc")] static extern int access(string path, int mode);
        [System.Runtime.InteropServices.DllImport("libc")] static extern int chmod(string path, ushort mode);
#endif
        static void CopyAll(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from))
            {
                // File.Copy だと「インターネットから来た」という印まで写り、許可ずみのアプリの中の声の部品が macOS に止められる。中身だけを新しいファイルに書く
                var t = Path.Combine(to, Path.GetFileName(f)); var tmp = t + ".new";
                using (var r = File.OpenRead(f)) using (var w = File.Create(tmp)) r.CopyTo(w);
#if UNITY_STANDALONE_OSX
                if (access(f, 1) == 0) chmod(tmp, 0x1ED);     // 実行できるものは、実行できるまま(755)
#endif
                if (File.Exists(t)) File.Delete(t); File.Move(tmp, t);
            }
            foreach (var d in Directory.GetDirectories(from)) CopyAll(d, Path.Combine(to, Path.GetFileName(d)));
        }

        public static CharacterSettings Load()
        {
            var root = FindRoot();
            var who = Crew.Choose(root);
            var folder = Path.Combine(root, "Characters", who);
            var c = JsonConvert.DeserializeObject<CharacterSettings>(File.ReadAllText(Path.Combine(folder, "character.json")),
                new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace });
            c.Folder = folder; c.Root = root;
            var common = JObject.Parse(File.ReadAllText(Path.Combine(root, "settings.json")));
            if (!string.IsNullOrEmpty((string)common["you"])) c.you = (string)common["you"];
            if (string.IsNullOrEmpty(c.ai)) c.ai = (string)common["ai"] ?? "";
            c.tts = CommonVoice(common); c.light = (bool?)common["light"] ?? false;
            c.size = Mathf.Clamp(c.size, Actor.MinSize, Actor.MaxSize);
            c.strollMinutes = Range(c.strollMinutes);
            c.sitMinutes = Range(c.sitMinutes);
            if (c.quarrel == null || c.quarrel.Length == 0) c.quarrel = new CharacterSettings().quarrel;
            if (c.twitch != null) { c.twitch.earSeconds = Range(c.twitch.earSeconds); c.twitch.tailSeconds = Range(c.twitch.tailSeconds); }
            return c;
        }
        public static string CommonVoice(JObject common) => (string)common["tts"] is string t && t != "" ? t : "irodori";
        static float[] Range(float[] v) => v == null || v.Length < 2 ? new float[] { 1, 3 } : new[] { Mathf.Max(0.1f, v[0]), Mathf.Max(0.1f, v[1]) };

        public void SaveSize() => Save("size", Mathf.Round(size));
        /// 1つの項目だけを書きかえる。ほかの項目はそのまま残す
        public void Save(string key, JToken value)
        {
            Edit(Path.Combine(Folder, "character.json"), j => j[key] = value);
        }
        /// JSON を読み直して、一部だけ変えて書く。書きかけをほかの子が読まないように、別の名前で書いてから置きかえる
        public static void Edit(string file, Action<JObject> change)
        {
            var j = JObject.Parse(File.ReadAllText(file)); change(j);
            var tmp = file + "." + System.Diagnostics.Process.GetCurrentProcess().Id; File.WriteAllText(tmp, j + "\n"); File.Replace(tmp, file, null);
        }
    }
}
