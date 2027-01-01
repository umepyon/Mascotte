using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Mascot
{
    /// Codex の会話は App Server の読み取り操作だけで見る。
    static class CodexHistory
    {
        const int TimeoutMs = 4000;

        public static string Read(ProcessStartInfo info, string thread, string you, string me)
        {
            foreach (var arg in new[] { "app-server", "--listen", "stdio://", "--disable", "memories", "--disable", "hooks", "--disable", "plugins", "--disable", "apps" })
                info.ArgumentList.Add(arg);
            try
            {
                using var process = Process.Start(info);
                if (process == null) return "";
                process.BeginErrorReadLine();
                try { return ReadThreads(process, thread, you, me); }
                finally
                {
                    try { process.StandardInput.Close(); } catch (IOException) { }
                    if (!process.WaitForExit(250)) process.Kill();
                }
            }
            catch (Exception e) when (e is IOException || e is Win32Exception || e is InvalidOperationException || e is JsonException || e is TimeoutException || e is AggregateException)
            {
                return "";
            }
        }

        static string ReadThreads(Process process, string thread, string you, string me)
        {
            var clock = Stopwatch.StartNew();
            var request = 0;
            void Send(JObject message)
            {
                process.StandardInput.WriteLine(message.ToString(Formatting.None));
                process.StandardInput.Flush();
            }
            JObject Call(string method, JObject args)
            {
                var id = ++request;
                Send(new JObject { ["id"] = id, ["method"] = method, ["params"] = args });
                while (true)
                {
                    var next = process.StandardOutput.ReadLineAsync();
                    if (!next.Wait(Math.Max(0, TimeoutMs - (int)clock.ElapsedMilliseconds))) throw new TimeoutException();
                    if (next.Result == null) return null;
                    var message = JObject.Parse(next.Result);
                    if (message["id"]?.Type == JTokenType.Integer && (int)message["id"] == id)
                        return message["result"] as JObject;
                }
            }

            if (Call("initialize", new JObject { ["clientInfo"] = new JObject { ["name"] = "nurubo_mascot", ["version"] = "1.0" } }) == null)
                return "";
            Send(new JObject { ["method"] = "initialized" });

            IEnumerable<string> ids;
            if (!string.IsNullOrWhiteSpace(thread)) ids = new[] { thread.Trim() };
            else
            {
                var list = Call("thread/list", new JObject
                {
                    ["limit"] = 5, ["sortKey"] = "updated_at", ["archived"] = false,
                    ["currentAccountOnly"] = true, ["sourceKinds"] = new JArray("cli", "vscode")
                });
                if (!(list?["data"] is JArray data)) return "";
                ids = data.OfType<JObject>().Select(item => (string)item["id"]);
            }
            foreach (var id in ids.Where(id => !string.IsNullOrEmpty(id)))
            {
                var read = Call("thread/read", new JObject { ["threadId"] = id, ["includeTurns"] = true });
                var turns = read?.SelectToken("thread.turns") as JArray;
                if (turns == null) continue;
                var context = string.Join("\n", turns.OfType<JObject>().Reverse().Select(turn => Pair(turn, you, me))
                    .Where(pair => pair != "").Take(6).Reverse());
                if (context != "") return context;
            }
            return "";
        }

        static string Pair(JObject turn, string you, string me)
        {
            if ((string)turn["status"] != "completed" || !(turn["items"] is JArray entries)) return "";
            var items = entries.OfType<JObject>().ToArray();
            var user = items.LastOrDefault(item => (string)item["type"] == "userMessage")?["content"] as JArray;
            var answer = items.LastOrDefault(item => (string)item["type"] == "agentMessage" && (string)item["phase"] == "final_answer")
                ?? items.LastOrDefault(item => (string)item["type"] == "agentMessage" && item["phase"]?.Type != JTokenType.String);
            if (user == null || answer == null) return "";
            var question = Short(string.Join("\n", user.OfType<JObject>().Where(part => (string)part["type"] == "text").Select(part => (string)part["text"])));
            var reply = Short((string)answer["text"] ?? "");
            return question == "" || reply == "" ? "" : $"{you}: {question}\n{me}: {reply}";
        }

        static string Short(string text)
        {
            text = Regex.Replace(text, @"<(INSTRUCTIONS|environment_context|user_action|subagent_notification|system-reminder)\b[^>]*>.*?</\1>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"(?m)^# AGENTS\.md instructions\s*", "");
            text = Regex.Replace(text, @"\s+", " ").Trim();
            const int limit = 300;
            if (text.Length <= limit) return text;
            return text.Substring(0, char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit) + "…";
        }
    }
}
