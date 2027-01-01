using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Mascot
{
    /// ネットのAIの鍵。Mac のキーチェーンか、Windows の資格情報マネージャーにしまう。設定ファイル、記録、画面には出さない
    public static class Secrets
    {
        static readonly Dictionary<string, string> got = new Dictionary<string, string>();
        // 試すときは、本物の鍵に触らないように、別の名前でしまう
        static readonly string service = Environment.GetEnvironmentVariable("MASCOT_KEYCHAIN") is string s && s != "" ? s : "NuruboMascot";

        public static string Get(string name)
        {
            var env = Environment.GetEnvironmentVariable(name); if (!string.IsNullOrEmpty(env)) return env.Trim();
            lock (got)
            {
                if (got.TryGetValue(name, out var k)) return k;
                k = Load(name, out var ok).Trim();
                // しまっていないことは覚えない(あとで、ほかの子がしまうことがある)
                if (!ok || k == "") return ""; return got[name] = k;
            }
        }
        /// 鍵は、ほかのアプリから見える「コマンドの引数」に書かず、標準入力で渡す
        public static bool Put(string name, string key)
        {
            if (!Regex.IsMatch(key, @"^[A-Za-z0-9_\-.:+/=]+$")) return false;
            lock (got)
            {
                Keep(name, key);
                got.Remove(name);
            }
            return Get(name) == key;
        }
#if UNITY_STANDALONE_WIN
        /// しまう場所の呼び名。画面に出す
        public const string Place = "このパソコンの資格情報マネージャー";
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct CREDENTIAL { public uint flags, type; public string target, comment; public long written; public uint size; public IntPtr blob; public uint persist, count; public IntPtr attributes; public string alias, user; }
        [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredReadW(string target, uint type, uint flags, out IntPtr c);
        [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredWriteW(ref CREDENTIAL c, uint flags);
        [DllImport("advapi32")] static extern void CredFree(IntPtr c);
        static string Load(string name, out bool ok)
        {
            ok = CredReadW(service + "/" + name, 1, 0, out var at); if (!ok) return "";
            try { var c = Marshal.PtrToStructure<CREDENTIAL>(at); var b = new byte[c.size]; if (b.Length > 0) Marshal.Copy(c.blob, b, 0, b.Length); return System.Text.Encoding.UTF8.GetString(b); } finally { CredFree(at); }
        }
        static void Keep(string name, string key)
        {
            var b = System.Text.Encoding.UTF8.GetBytes(key); var at = Marshal.AllocHGlobal(b.Length);
            try
            {
                Marshal.Copy(b, 0, at, b.Length); var c = new CREDENTIAL { type = 1, target = service + "/" + name, user = name, blob = at, size = (uint)b.Length, persist = 2 };
                if (!CredWriteW(ref c, 0)) UnityEngine.Debug.LogWarning("[mascot] 鍵をしまえない " + Marshal.GetLastWin32Error());
            }
            finally { Marshal.FreeHGlobal(at); }
        }
#else
        /// しまう場所の呼び名。画面に出す
        public const string Place = "このMacのキーチェーン";
        static string Load(string name, out bool ok) => Run(new[] { "find-generic-password", "-s", service, "-a", name, "-w" }, null, out ok);
        static void Keep(string name, string key) => Run(new[] { "-i" }, $"add-generic-password -U -s \"{service}\" -a \"{name}\" -w \"{key}\"\n", out _);
        static string Run(string[] args, string input, out bool ok)
        {
            ok = false;
#if UNITY_STANDALONE_OSX
            try
            {
                var i = new ProcessStartInfo("/usr/bin/security") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
                foreach (var a in args) i.ArgumentList.Add(a);
                using var p = Process.Start(i); if (input != null) p.StandardInput.Write(input); p.StandardInput.Close();
                var o = p.StandardOutput.ReadToEndAsync(); p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(20000)) { p.Kill(); return ""; }
                ok = p.ExitCode == 0; return o.Result;
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[mascot] 鍵を扱えない " + e.GetType().Name); }
#endif
            return "";
        }
#endif
    }
}
