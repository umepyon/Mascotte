using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Mascot
{
    /// 2人遊び。並んで立っているときだけ、1人がさそい、もう1人が受けると始まる。
    /// 一時フォルダの mascotte_duet で合図しあい、決めた時刻に同じ筋書きを始める
    public partial class Actor
    {
        class Status { public int pid; public double at; public float x, y, size; public bool free; public string duet; }
        class Invite { public string id, from, to; public int play, seed; public double start; public float fromX, toX, y; }
        static readonly string duetFolder = Environment.GetEnvironmentVariable("NAKAMA_DIR") is string d ? d + "_duet" : Path.Combine(Path.GetTempPath(), "mascotte_duet");
        static double Clock => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;
        static string StatusFile(string who) => Path.Combine(duetFolder, who + ".json");
        static string InviteFile(string who) => Path.Combine(duetFolder, who + ".invite");

        Invite duet; bool duetMine, duetTaken; double duetAsked; string duetLast;
        List<DuetScript.Beat> beats; bool duetFirst, duetLeft; int beat; Look duetLook; string bubble;
        float duetNext; double duetLocal = -1;          // 写真を撮るときは、実際の時計を使わない
        bool Dueting => state == State.Act && act == Act.Duet;
        bool DuetFree => state == State.Stand && duet == null && gesture == null && !menu && wish == null;

        static T Read<T>(string path) where T : class
        {
            try { return File.Exists(path) ? JsonConvert.DeserializeObject<T>(File.ReadAllText(path)) : null; } catch (Exception) { return null; }
        }
        static void Write(string path, object v)
        {
            Directory.CreateDirectory(duetFolder);
            var tmp = path + "." + System.Diagnostics.Process.GetCurrentProcess().Id;
            File.WriteAllText(tmp, JsonConvert.SerializeObject(v));
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        }
        static Status StatusOf(string who) { var s = Read<Status>(StatusFile(who)); return s != null && Clock - s.at < 2 ? s : null; }

        /// すぐそばに並んで立っている子。いなければ null
        string Partner(out Status s)
        {
            s = null; string best = null;
            foreach (var w in Crew.Others)
            {
                var o = StatusOf(w);
                if (o == null || !o.free || Mathf.Abs(o.y - feet.y) > 12 || Mathf.Abs(o.x - feet.x) > (o.size + Height) * 0.8f) continue;
                if (s == null || Mathf.Abs(o.x - feet.x) < Mathf.Abs(s.x - feet.x)) { s = o; best = w; }
            }
            return best;
        }
        /// となりの子をさそう。並んでいなければ false
        public bool Propose(DuetScript.Play play)
        {
            if (state != State.Stand || duet != null) return false;
            var to = Partner(out var o);
            if (to == null) { Debug.Log("[mascot] 並んでいる子がいない"); return false; }
            var a = Area(); float gap = (Height + o.size) * 0.31f, big = Mathf.Max(Height, o.size) * 0.3f; var left = feet.x < o.x;
            float lo = a.xMin + big + gap / 2, hi = a.xMax - big - gap / 2;
            if (hi < lo) return false;
            // 2人の真ん中で向かいあう。ほかの子がいたら、少しずらす
            var mid = Mathf.Clamp((feet.x + o.x) / 2, lo, hi); var ok = false;
            foreach (var d in Enumerable.Range(0, 25).Select(i => (i + 1) / 2 * (i % 2 == 0 ? 24f : -24f)))
            {
                var m = mid + d; if (m < lo || m > hi) continue;
                if (neighbors.Blocked(Rect.MinMaxRect(m - gap / 2 - big, feet.y, m + gap / 2 + big, feet.y + Height), o.pid.ToString())) continue;
                mid = m; ok = true; break;
            }
            if (!ok) return false;
            var mine = mid + (left ? -gap / 2 : gap / 2); var theirs = mid + (left ? gap / 2 : -gap / 2);
            var walk = Mathf.Max(Mathf.Abs(mine - feet.x) / Height, Mathf.Abs(theirs - o.x) / o.size) * Height / (WalkSpeed * Scale);
            duet = new Invite { id = Guid.NewGuid().ToString("N"), from = Crew.Me, to = to, play = (int)play, seed = Random.Range(0, 1 << 30), start = Clock + walk * 1.15 + 1.5, fromX = mine, toX = theirs, y = feet.y };
            duetMine = true; duetTaken = false; duetAsked = Clock; duetNext = 0;
            Write(InviteFile(to), duet);
            return true;
        }

        void DuetTick()
        {
            if (duetLocal >= 0 || Crew.Others.Count == 0) return;
            if (duet != null) { nextStroll = Mathf.Max(nextStroll, now + 2); nextFidget = Mathf.Max(nextFidget, now + 15); }
            if (now < duetNext) return;
            duetNext = now + 0.2f;
            try
            {
                if (duet == null && DuetFree)
                {
                    var i = Read<Invite>(InviteFile(Crew.Me));
                    if (i != null && i.id != duetLast && i.start > Clock && i.start < Clock + 30) { duet = i; duetMine = false; duetTaken = true; Approach(i.toX); }
                }
                else if (duet != null)
                {
                    var o = StatusOf(duetMine ? duet.to : duet.from); var with = o != null && o.duet == duet.id;
                    if (duetMine && !duetTaken)
                    {
                        if (with) { duetTaken = true; Approach(duet.fromX); }
                        else if (Clock > duetAsked + 1.4) EndDuet("返事がない");
                    }
                    // 相手がやめた、または自分がつままれたりしたら、おしまい
                    else if (!with && Clock > duet.start - 0.2) EndDuet("相手がやめた");
                    else if (state != State.Walk && !Dueting) EndDuet("中断");
                }
                Write(StatusFile(Crew.Me), new Status { pid = System.Diagnostics.Process.GetCurrentProcess().Id, at = Clock, x = feet.x, y = feet.y, size = Height, free = DuetFree, duet = duet?.id });
            }
            catch (IOException e) { Debug.LogWarning("[mascot] " + e.Message); }
        }
        void Approach(float x)
        {
            var left = duetMine ? duet.fromX < duet.toX : duet.toX < duet.fromX;
            WalkTo(new Vector2(x, duet.y), () => { neighbors.goal = null; StartDuet((DuetScript.Play)duet.play, duet.seed, duetMine, left); });
        }
        void StartDuet(DuetScript.Play play, int seed, bool first, bool left)
        {
            beats = DuetScript.Make(play, seed); duetFirst = first; duetLeft = left; beat = -1; bubble = null;
            BeginAct(Act.Duet, 0.35f);
            Debug.Log($"[mascot] 2人で{DuetScript.Names[(int)play]} 種{seed} {(first ? "さそった方" : "受けた方")} {(left ? "左" : "右")}");
        }
        /// 写真を撮るとき用。1人だけで、筋書きの片方を演じる
        public List<DuetScript.Beat> TryDuet(DuetScript.Play play, int seed, bool first, bool left) { duetLocal = 0; StartDuet(play, seed, first, left); return beats; }

        void EndDuet(string why)
        {
            if (duet != null) duetLast = duet.id;
            Debug.Log("[mascot] 2人遊びおしまい: " + why);
            var walking = state == State.Walk; duet = null; bubble = null;
            if (Dueting || walking) Stand();
        }
        static readonly DuetScript.Part waiting = new DuetScript.Part { move = DuetScript.Move.Face };
        void Dueling(float dt)
        {
            if (duetLocal >= 0) duetLocal += dt;
            else if (duet == null) { Stand(); return; }
            var t = (float)(duetLocal >= 0 ? duetLocal : Clock - duet.start);
            var last = beats[beats.Count - 1];
            if (t >= last.at + last.len) { EndDuet("終わり"); return; }
            var n = t < 0 ? -1 : beats.FindLastIndex(b => b.at <= t);
            if (n != beat) { beat = n; Go(State.Act, n >= 0 && beats[n].a.move == DuetScript.Move.Throw ? 0.12f : 0.28f); }
            var part = n < 0 ? waiting : duetFirst ? beats[n].a : beats[n].b;
            duetLook = DuetScript.Apply(target, Size, part, duetLeft, now, n < 0 ? 0 : t - beats[n].at);
            bubble = part.say != null && part.say.StartsWith("@") ? settings.quarrel[Mathf.Min(part.say[1] - '0', settings.quarrel.Length - 1)] : part.say;
        }

        GUIStyle bubbleStyle;
        /// 頭の上のふきだし
        void DrawBubble()
        {
            if (!Dueting || string.IsNullOrEmpty(bubble)) return;
            var f = Mathf.Clamp(Height * 0.052f, 13, 30);
            bubbleStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset(0, 0, 0, 0) };
            bubbleStyle.fontSize = Mathf.RoundToInt(f); bubbleStyle.normal.textColor = new Color(0.18f, 0.15f, 0.17f, 1);
            var size = bubbleStyle.CalcSize(new GUIContent(bubble)); float w = size.x + f * 1.4f, h = f * 1.75f;
            // 相手のふきだしと重ならないように、外側へ少し寄せる
            var r = new Rect(Mathf.Clamp(feet.x - window.xMin - w / 2 + (duetLeft ? -1 : 1) * Height * 0.09f, 2, Mathf.Max(2, window.width - w - 2)), Mathf.Max(2, window.yMax - feet.y - Height * 1.06f - h), w, h);
            GUI.DrawTexture(new Rect(r.x - 1.5f, r.y - 1.5f, w + 3, h + 3), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.35f, 0.30f, 0.33f, 1), 0, h / 2 + 1.5f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, 0.99f, 0.97f, 1), 0, h / 2);
            bubbleStyle.Draw(r, bubble, false, false, false, false);
        }
        void LeaveDuet() { try { File.Delete(StatusFile(Crew.Me)); } catch (IOException) { } }
    }
}
