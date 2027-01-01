#if UNITY_STANDALONE_WIN
using System;
using System.Runtime.InteropServices;

namespace Mascot
{
    /// ファイルを選ぶ窓(Windows版)
    static class WinFile
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OPENFILENAME
        {
            public int size; public IntPtr owner, instance; public string filter; public IntPtr custom; public int maxCustom, index; public IntPtr file; public int maxFile;
            public IntPtr title; public int maxTitle; public string folder, caption; public int flags; public short offset, ext; public string defExt; public IntPtr data, hook; public string template; public IntPtr reserved; public int zero, flagsEx;
        }
        [DllImport("comdlg32", CharSet = CharSet.Unicode)] static extern bool GetOpenFileNameW(ref OPENFILENAME o);
        [DllImport("user32")] static extern IntPtr GetActiveWindow();
        /// 選ばなければ空。kind は「.vrm」の形
        public static string Choose(string ask, string kind)
        {
            const int max = 4096; var at = Marshal.AllocHGlobal(max * 2); Marshal.WriteInt16(at, 0);
            try
            {
                // 今いるフォルダは変えない、あるファイルだけ、読み取り専用の印は出さない
                var o = new OPENFILENAME { size = Marshal.SizeOf(typeof(OPENFILENAME)), owner = GetActiveWindow(), filter = $"*{kind}\0*{kind}\0\0", file = at, maxFile = max, caption = ask, flags = 0x8 | 0x800 | 0x1000 | 0x4 | 0x80000 };
                return GetOpenFileNameW(ref o) ? Marshal.PtrToStringUni(at) : "";
            }
            finally { Marshal.FreeHGlobal(at); }
        }
    }
}
#endif
