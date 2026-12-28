using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

internal static class QrTrace
{
    internal const bool On = false;   // debug ke liye true karo
    [DllImport("user32.dll")] static extern uint GetGuiResources(IntPtr h, uint flag);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();

    static readonly object _lk = new object();
    static string _dir;

    static string Dir
    {
        get
        {
            if (_dir == null)
            {
                _dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Express", "qrtrace");
                Directory.CreateDirectory(_dir);
            }
            return _dir;
        }
    }

    public static string FilePath
    {
        get { return Path.Combine(Dir, "trace_" + DateTime.Now.ToString("yyyyMMdd") + ".log"); }
    }

    public static void L(string stage, string detail)
    {
        if (!On) return;
        try
        {
            lock (_lk)
                File.AppendAllText(FilePath, string.Format(
                    "{0:HH:mm:ss.fff} [{1}] THR={2} GDI={3} USER={4} | {5}{6}",
                    DateTime.Now, stage, Thread.CurrentThread.ManagedThreadId,
                    GetGuiResources(GetCurrentProcess(), 0),
                    GetGuiResources(GetCurrentProcess(), 1),
                    detail, Environment.NewLine));
        }
        catch
        {
            try { File.AppendAllText(FilePath, DateTime.Now.ToString("HH:mm:ss.fff") + " [" + stage + "] RAW " + detail + Environment.NewLine); } catch { }
        }
    }

    public static void Font(string stage, Font f)
    {
        if (!On) return;
        if (f == null) { L(stage, "FONT=NULL"); return; }
        try { L(stage, "FONT=" + f.Name + " size=" + f.Size + " unit=" + f.Unit + " h=" + f.Height); }
        catch (Exception ex) { L(stage, "FONT=INVALID " + ex.GetType().Name); }
    }

    public static void Http(string stage, string url, string payload, string resp)
    {
        if (!On) return;
        L(stage, "URL=" + url + " | PAYLOAD=" + Cut(payload, 400) + " | RESP=" + Cut(resp, 400));
    }

    static string Cut(string s, int n)
    {
        if (s == null) return "<null>";
        return s.Length <= n ? s : s.Substring(0, n) + "...(" + s.Length + ")";
    }
}


