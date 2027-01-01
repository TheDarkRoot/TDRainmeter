// TDRainmeter oynatıcı yardımcısı (MediaBridge.ps1 tarafından yüklenir, .NET Framework 4.8)
//  1. Windows'un ortak medya sistemi: Spotify, Medya Oynatıcı, foobar2000, MPC-HC, tarayıcılar... (başlık, kapak, konum, denetim)
//  2. O sisteme bağlanmayan oynatıcılar (VLC 3, PotPlayer, Winamp...): pencere başlığı, ses oturumu ve medya tuşları
//  3. Film görüntüsü: oynatıcının penceresi Windows'un canlı küçük resmiyle (DWM) panelin video alanına yansıtılır
//  4. Dosya aç: seçilen film ya da müzik Media Foundation ile doğrudan panelde çalar
// Yalnızca bu bilgisayardaki pencerelere ve medya oturumlarına bakar; internete hiçbir şey göndermez.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace TDR
{
    public sealed class Kaynak   // çalan ya da duran bir oynatıcı
    {
        public string Id = "", Ad = "", Surec = "", Baslik = "", Sanatci = "", Album = "", Durum = "STOPPED", Tur = "music", Kapak = "";
        public double Konum, Sure; public bool Sarar; public IntPtr Pencere = IntPtr.Zero;
        public bool Karistir; public string Yinele = "";
    }

    public static class Ad   // yalnız metin işleri: Windows'a bağlı değildir, ayrıca sınanır
    {
        static readonly string[][] B = {
            new[]{"opera","Opera"},new[]{"msedge","Edge"},new[]{"chrome","Chrome"},new[]{"firefox","Firefox"},new[]{"308046b0af4a39cb","Firefox"},new[]{"brave","Brave"},new[]{"vivaldi","Vivaldi"},
            new[]{"spotify","Spotify"},new[]{"zunemusic",D.T("Medya Oynatıcı")},new[]{"microsoft.media.player",D.T("Medya Oynatıcı")},new[]{"zunevideo",D.T("Filmler ve TV")},new[]{"video.ui",D.T("Filmler ve TV")},new[]{"wmplayer","Windows Media Player"},
            new[]{"vlc","VLC"},new[]{"mpc-hc","MPC-HC"},new[]{"mpc-be","MPC-BE"},new[]{"potplayer","PotPlayer"},new[]{"kmplayer","KMPlayer"},new[]{"smplayer","SMPlayer"},new[]{"mpv","mpv"},new[]{"gom","GOM Player"},
            new[]{"foobar2000","foobar2000"},new[]{"aimp","AIMP"},new[]{"winamp","Winamp"},new[]{"musicbee","MusicBee"},new[]{"itunes","iTunes"},new[]{"applemusic","Apple Music"},new[]{"tidal","TIDAL"},new[]{"deezer","Deezer"},new[]{"amazon music","Amazon Music"},
            new[]{"plex","Plex"},new[]{"kodi","Kodi"},new[]{"stremio","Stremio"},new[]{"jellyfin","Jellyfin"},new[]{"netflix","Netflix"},new[]{"disney","Disney+"} };
        public static readonly string[] Tarayici = { "opera", "msedge", "chrome", "firefox", "308046b0af4a39cb", "brave", "vivaldi" };
        static readonly string[] Film = { "vlc", "mpc-hc", "mpc-be", "potplayer", "kmplayer", "smplayer", "mpv", "gom", "zunevideo", "video.ui", "plex", "kodi", "stremio", "jellyfin", "netflix", "disney" };
        public static readonly string[] VideoUz = { ".mkv", ".mp4", ".avi", ".mov", ".wmv", ".m4v", ".webm", ".flv", ".ts", ".m2ts", ".mpg", ".mpeg", ".vob", ".3gp", ".ogv", ".divx" };
        public static readonly string[] MuzikUz = { ".mp3", ".flac", ".m4a", ".wav", ".wma", ".aac", ".ogg", ".opus", ".aiff", ".ape", ".alac", ".mka" };

        public static bool TarayiciMi(string s) { s = (s ?? "").ToLowerInvariant(); return Tarayici.Any(s.Contains); }
        public static bool FilmciMi(string s) { s = (s ?? "").ToLowerInvariant(); return Film.Any(s.Contains); }
        // Oturumun kimliği ile süreç adı aynı programı mı gösteriyor ("Spotify.exe" ~ spotify, "VideoLAN.VLC" ~ vlc)
        public static bool Esles(string kimlik, string surec)
        {
            string k = (kimlik ?? "").ToLowerInvariant(), s = (surec ?? "").ToLowerInvariant(); if (k == "" || s == "") return false;
            if (k.Contains("zunemusic")) return s == "microsoft.media.player" || s == "music.ui"; if (k.Contains("zunevideo")) return s == "video.ui"; if (k == "308046b0af4a39cb") return s == "firefox";
            return k == s || k == s + ".exe" || s.Length >= 3 && s != "explorer" && k.Contains(s);
        }
        public static string Uygulama(string kimlik)
        {
            string k = (kimlik ?? "").ToLowerInvariant();
            foreach (var b in B) if (k.Contains(b[0])) return D.T(b[1]);
            k = kimlik ?? ""; int i = k.IndexOf('!'); if (i > 0) k = k.Substring(0, i);
            i = k.IndexOf('_'); if (i > 0) k = k.Substring(0, i);
            if (k.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) k = k.Substring(0, k.Length - 4);
            i = k.LastIndexOf('.'); if (i >= 0 && i < k.Length - 1) k = k.Substring(i + 1);
            return k.Length > 24 ? k.Substring(0, 24) : k;
        }
        public static string Uzanti(string t)
        {
            var m = Regex.Match((t ?? "").Trim(), @"\.[A-Za-z0-9]{2,5}$"); if (!m.Success) return "";
            string u = m.Value.ToLowerInvariant(); return VideoUz.Contains(u) || MuzikUz.Contains(u) ? u : "";
        }
        // "Film.Adi.2023.1080p.BluRay.x264-GRUP.mkv" -> "Film Adi (2023)", "Dizi.S01E02.720p.mkv" -> "Dizi S01E02"
        public static string FilmAdi(string t)
        {
            t = (t ?? "").Trim(); string u = Uzanti(t); if (u == "") return t;
            string h = t.Substring(0, t.Length - u.Length); if (MuzikUz.Contains(u)) return h.Replace('_', ' ').Trim();
            string s = h; if (!s.Contains(" ")) s = Regex.Replace(s, @"[._]+", " ");
            s = Regex.Replace(s, @"^\[[^\]]*\]\s*", "").Trim();
            var m = Regex.Match(s, @"^(.+?)[\s\-]*\b(S\d{1,2}\s?E\d{1,3})\b", RegexOptions.IgnoreCase); if (m.Success) return m.Groups[1].Value.Trim(' ', '-', '(', '[') + " " + m.Groups[2].Value.ToUpperInvariant().Replace(" ", "");
            m = Regex.Match(s, @"^(.+)[\s(\[]+(19[2-9]\d|20[0-3]\d)(?=[\s)\]]|$)"); if (m.Success) return m.Groups[1].Value.Trim(' ', '-', '(', '[') + " (" + m.Groups[2].Value + ")";
            s = Regex.Replace(s, @"[\s(\[]+(?:480p|576p|720p|1080p|1440p|2160p|4K|BluRay|BDRip|BRRip|WEB-?DL|WEB-?Rip|HDTV|HDRip|DVDRip|x26[45]|h\s?26[45]|HEVC|REMUX)\b.*$", "", RegexOptions.IgnoreCase).Trim();
            return s == "" ? h : s;
        }
        // Pencere başlığından dosya ya da parça adı; oynatıcı boşta ise ""
        public static string Pencereden(string surec, string baslik)
        {
            string s = (surec ?? "").ToLowerInvariant(), t = (baslik ?? "").Trim();
            t = Regex.Replace(t, @"\s*\[foobar2000[^\]]*\]\s*$", "", RegexOptions.IgnoreCase);
            const string son = @"\s+[-–—|]\s+[^-–—|]*(?:VLC|PotPlayer|KMPlayer|SMPlayer|mpv|GOM|AIMP|Winamp|MusicBee|MPC-HC|MPC-BE|Media Player|Medya Oynat|ortam)[^-–—|]*$";
            t = Regex.Replace(t, son, "", RegexOptions.IgnoreCase).Trim();
            if (s.Contains("winamp")) t = Regex.Replace(t, @"^\d+\.\s+", "");
            if (s.Contains("mpv")) t = Regex.Replace(t, @"^(?:mpv\s*-\s*)|(?:\s*-\s*mpv)$", "").Trim();
            if (t == "" || Regex.IsMatch(t, @"^(?:VLC|PotPlayer|Daum PotPlayer|KMPlayer|SMPlayer|mpv|No file|GOM|AIMP|Winamp|MusicBee|foobar2000|MPC-HC|MPC-BE|Media Player Classic|Windows Media Player)[^\\/]*$", RegexOptions.IgnoreCase) && Uzanti(t) == "") return "";
            int i = t.LastIndexOfAny(new[] { '\\', '/' }); if (i >= 0 && Uzanti(t) != "" && i < t.Length - 1) t = t.Substring(i + 1);
            return t;
        }
        public static double Saat(string s) { double t = 0; foreach (var p in s.Split(':')) t = t * 60 + double.Parse(p, CultureInfo.InvariantCulture); return t; }
        // İçine sığdır: kaynağın oranı bozulmadan alanın ortasına
        public static Rectangle Sigdir(Size k, Rectangle a, bool doldur)
        {
            if (k.Width <= 0 || k.Height <= 0) return a;
            double o = doldur ? Math.Max((double)a.Width / k.Width, (double)a.Height / k.Height) : Math.Min((double)a.Width / k.Width, (double)a.Height / k.Height);
            int w = (int)Math.Round(k.Width * o), h = (int)Math.Round(k.Height * o); return new Rectangle(a.X + (a.Width - w) / 2, a.Y + (a.Height - h) / 2, w, h);
        }
        static readonly Regex Rakam = new Regex(@"\d+");
        public static string Dogal(string s) { return Rakam.Replace((s ?? "").ToLowerInvariant(), m => m.Value.PadLeft(10, '0')); }   // bölüm 2, bölüm 10'dan önce
    }

    static class W   // Windows işlevleri
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; public Rectangle R_ { get { return Rectangle.FromLTRB(L, T, R, B); } } public static RECT Of(Rectangle r) { return new RECT { L = r.Left, T = r.Top, R = r.Right, B = r.Bottom }; } }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct YER { public int len, flags, show; public POINT min, max; public RECT normal; }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct KUCUK { public int flags; public RECT hedef, kaynak; public byte opak; [MarshalAs(UnmanagedType.Bool)] public bool gorunur; [MarshalAs(UnmanagedType.Bool)] public bool icAlan; }
        public delegate bool Gez(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumWindows(Gez g, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr p, Gez g, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int n);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
        [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr h, ref YER y);
        [DllImport("user32.dll")] public static extern bool SetWindowPlacement(IntPtr h, ref YER y);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] public static extern IntPtr MetinAl(IntPtr h, uint m, IntPtr w, StringBuilder l, uint f, uint ms, out IntPtr r);
        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);
        [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
        [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr hedef, IntPtr kaynak, out IntPtr no);
        [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr no);
        [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr no, ref KUCUK k);
        [DllImport("shell32.dll")] public static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid g, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore s);
        [DllImport("ole32.dll")] public static extern int PropVariantClear(ref PV p);
        [DllImport("mfplay.dll", CharSet = CharSet.Unicode)] public static extern int MFPCreateMediaPlayer(string url, [MarshalAs(UnmanagedType.Bool)] bool basla, int secenek, IntPtr geri, IntPtr pencere, out IMFPMediaPlayer o);
        [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct PKEY { public Guid g; public int id; }
        [StructLayout(LayoutKind.Explicit, Size = 24)] public struct PV { [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public long h; [FieldOffset(8)] public IntPtr p; }
        public static string Metin(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
        public static string Sinif(IntPtr h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }
        public static string Kimlik(IntPtr h)   // mağaza uygulamalarının penceresindeki uygulama kimliği
        {
            var g = new Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"); IPropertyStore s; if (SHGetPropertyStoreForWindow(h, ref g, out s) != 0 || s == null) return "";
            try { var k = new PKEY { g = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), id = 5 }; PV v; if (s.GetValue(ref k, out v) != 0) return ""; string t = v.vt == 31 && v.p != IntPtr.Zero ? Marshal.PtrToStringUni(v.p) : ""; PropVariantClear(ref v); return t; }
            finally { Marshal.ReleaseComObject(s); }
        }
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out W.PKEY k); [PreserveSig] int GetValue(ref W.PKEY k, out W.PV v); [PreserveSig] int SetValue(ref W.PKEY k, ref W.PV v); [PreserveSig] int Commit(); }

    [ComImport, Guid("A714590A-58AF-430a-85BF-44F5EC838D85"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFPMediaPlayer
    {
        [PreserveSig] int Play(); [PreserveSig] int Pause(); [PreserveSig] int Stop(); [PreserveSig] int FrameStep();
        [PreserveSig] int SetPosition(ref Guid t, ref W.PV v); [PreserveSig] int GetPosition(ref Guid t, out W.PV v); [PreserveSig] int GetDuration(ref Guid t, out W.PV v);
        [PreserveSig] int SetRate(float r); [PreserveSig] int GetRate(out float r); [PreserveSig] int GetSupportedRates(int ileri, out float a, out float b); [PreserveSig] int GetState(out int s);
        [PreserveSig] int CreateMediaItemFromURL([MarshalAs(UnmanagedType.LPWStr)] string u, int es, IntPtr veri, out IntPtr o); [PreserveSig] int CreateMediaItemFromObject(IntPtr n, int es, IntPtr veri, out IntPtr o); [PreserveSig] int SetMediaItem(IntPtr o); [PreserveSig] int ClearMediaItem(); [PreserveSig] int GetMediaItem(out IntPtr o);
        [PreserveSig] int GetVolume(out float v); [PreserveSig] int SetVolume(float v); [PreserveSig] int GetBalance(out float v); [PreserveSig] int SetBalance(float v); [PreserveSig] int GetMute(out int m); [PreserveSig] int SetMute(int m);
        [PreserveSig] int GetNativeVideoSize(out Size v, out Size ar); [PreserveSig] int GetIdealVideoSize(out Size a, out Size b); [PreserveSig] int SetVideoSourceRect(IntPtr r); [PreserveSig] int GetVideoSourceRect(IntPtr r);
        [PreserveSig] int SetAspectRatioMode(int m); [PreserveSig] int GetAspectRatioMode(out int m); [PreserveSig] int GetVideoWindow(out IntPtr h); [PreserveSig] int UpdateVideo(); [PreserveSig] int SetBorderColor(int c); [PreserveSig] int GetBorderColor(out int c);
        [PreserveSig] int InsertEffect(IntPtr e, int o); [PreserveSig] int RemoveEffect(IntPtr e); [PreserveSig] int RemoveAllEffects(); [PreserveSig] int Shutdown();
    }

    // ---------- uygulamaların ses oturumları: oynatıcının kendi ses düzeyi ve çalıp çalmadığı ----------
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class SesAygitlari { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int f, int m, out IntPtr l); [PreserveSig] int GetDefaultAudioEndpoint(int f, int r, out IMMDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice { [PreserveSig] int Activate(ref Guid g, int c, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2 { [PreserveSig] int A(IntPtr g, int f, out IntPtr o); [PreserveSig] int B(IntPtr g, int f, out IntPtr o); [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int s); [PreserveSig] int B(out IntPtr p); [PreserveSig] int C(IntPtr a, IntPtr b); [PreserveSig] int D(out IntPtr p); [PreserveSig] int E(IntPtr a, IntPtr b); [PreserveSig] int F(out Guid g); [PreserveSig] int G(IntPtr a, IntPtr b); [PreserveSig] int H(IntPtr n); [PreserveSig] int I(IntPtr n);
        [PreserveSig] int J(out IntPtr p); [PreserveSig] int K(out IntPtr p); [PreserveSig] int GetProcessId(out uint pid); [PreserveSig] int IsSystemSoundsSession(); [PreserveSig] int SetDuckingPreference(int o);
    }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume { [PreserveSig] int SetMasterVolume(float v, IntPtr c); [PreserveSig] int GetMasterVolume(out float v); [PreserveSig] int SetMute(int m, IntPtr c); [PreserveSig] int GetMute(out int m); }

    sealed class SesOturum { public string Surec; public bool Calan; public object Nesne; public float Duzey; public bool Kapali; }
    static class Ses
    {
        public static List<SesOturum> Liste()
        {
            var l = new List<SesOturum>(); object e = null, m = null; IMMDevice a = null; IAudioSessionEnumerator s = null;
            try
            {
                e = new SesAygitlari(); if (((IMMDeviceEnumerator)e).GetDefaultAudioEndpoint(0, 1, out a) != 0 || a == null) return l;
                var g = typeof(IAudioSessionManager2).GUID; if (a.Activate(ref g, 23, IntPtr.Zero, out m) != 0) return l;
                int n; if (((IAudioSessionManager2)m).GetSessionEnumerator(out s) != 0 || s.GetCount(out n) != 0) return l;
                for (int i = 0; i < n; i++)
                {
                    object o; if (s.GetSession(i, out o) != 0) continue;
                    try
                    {
                        var c = (IAudioSessionControl2)o; uint pid; int d; if (c.IsSystemSoundsSession() == 0 || c.GetProcessId(out pid) < 0 || pid == 0) continue; c.GetState(out d); if (d == 2) continue;
                        float v; int k; var y = (ISimpleAudioVolume)o; y.GetMasterVolume(out v); y.GetMute(out k);
                        l.Add(new SesOturum { Surec = Surec.Ad(pid), Calan = d == 1, Nesne = o, Duzey = v, Kapali = k != 0 });
                    }
                    catch (InvalidCastException) { }
                }
            }
            catch (Exception x) { Medya.Not("ses", x); }
            finally { foreach (var o in new object[] { s, m, a, e }) if (o != null) Marshal.ReleaseComObject(o); }
            return l;
        }
    }
    static class Surec
    {
        static readonly Dictionary<uint, string> d = new Dictionary<uint, string>(); static DateTime an;
        public static string Ad(uint pid)   // küçük harfle, .exe olmadan
        {
            lock (d)
            {
                if ((DateTime.UtcNow - an).TotalSeconds > 20) { d.Clear(); an = DateTime.UtcNow; }   // numaralar yeniden kullanılabilir
                string s; if (d.TryGetValue(pid, out s)) return s;
                try { using (var p = Process.GetProcessById((int)pid)) s = p.ProcessName.ToLowerInvariant(); } catch { s = ""; }
                return d[pid] = s;
            }
        }
    }

    // ---------- 1: Windows'un ortak medya sistemi ----------
    static class Sistem
    {
        static Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager y;
        static readonly Dictionary<string, string> kapakAnahtar = new Dictionary<string, string>(), kapakYol = new Dictionary<string, string>();
        static int no;
        public static T Bekle<T>(Windows.Foundation.IAsyncOperation<T> o, int ms = 2500)
        {
            var s = Stopwatch.StartNew(); while (o.Status == Windows.Foundation.AsyncStatus.Started) { if (s.ElapsedMilliseconds > ms) { o.Cancel(); throw new TimeoutException(); } Thread.Sleep(4); }
            if (o.Status == Windows.Foundation.AsyncStatus.Error) throw o.ErrorCode; return o.GetResults();
        }
        public static List<Kaynak> Oku()
        {
            var l = new List<Kaynak>(); if (y == null) y = Bekle(Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            var gorulen = new HashSet<string>();
            foreach (var o in y.GetSessions())
            {
                try
                {
                    string k = o.SourceAppUserModelId ?? ""; string kk = k.ToLowerInvariant(); if (kk.Contains("rainmeter") || kk.Contains("webview")) continue;   // panelin kendi videosu
                    var b = o.GetPlaybackInfo(); var z = o.GetTimelineProperties(); if (b == null) continue;
                    var p = Bekle(o.TryGetMediaPropertiesAsync()); if (p == null || string.IsNullOrWhiteSpace(p.Title)) continue;
                    string id = "sys:" + k; for (int i = 2; !gorulen.Add(id); i++) id = "sys:" + k + "#" + i;
                    var c = new Kaynak { Id = id, Ad = Ad.Uygulama(k), Surec = kk.EndsWith(".exe") ? Path.GetFileNameWithoutExtension(kk) : kk, Sanatci = p.Artist ?? "", Album = p.AlbumTitle ?? "" };
                    if (c.Sanatci == "") c.Sanatci = p.AlbumArtist ?? "";
                    var d = b.PlaybackStatus; bool calan = d == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing || d == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing;
                    c.Durum = calan ? "PLAYING" : d == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused ? "PAUSED" : "STOPPED";
                    string u = Ad.Uzanti(p.Title); var t = b.PlaybackType;
                    c.Tur = Ad.VideoUz.Contains(u) ? "video" : u != "" ? "music" : t.HasValue && t.Value == Windows.Media.MediaPlaybackType.Video ? "video" : t.HasValue && t.Value == Windows.Media.MediaPlaybackType.Music && !Ad.FilmciMi(k) ? "music" : Ad.FilmciMi(k) ? "video" : "music";
                    c.Baslik = Ad.FilmAdi(p.Title);
                    if (z != null)
                    {
                        c.Sure = Math.Max(0, (z.EndTime - z.StartTime).TotalSeconds); c.Konum = Math.Max(0, (z.Position - z.StartTime).TotalSeconds);
                        if (calan && z.LastUpdatedTime.Year > 2000) c.Konum += Math.Max(0, (DateTimeOffset.UtcNow - z.LastUpdatedTime).TotalSeconds) * (b.PlaybackRate ?? 1);
                        if (c.Sure > 0) c.Konum = Math.Min(c.Konum, c.Sure);
                    }
                    if (b.Controls != null) c.Sarar = b.Controls.IsPlaybackPositionEnabled && c.Sure > 0;
                    c.Karistir = b.IsShuffleActive ?? false; c.Yinele = b.AutoRepeatMode.HasValue ? b.AutoRepeatMode.Value.ToString() : "";
                    c.Kapak = Kapak(id, p.Title + "|" + p.Artist + "|" + p.AlbumTitle, p.Thumbnail);
                    l.Add(c);
                }
                catch (Exception x) { Medya.Not("oturum", x); }
            }
            return l;
        }
        static string Kapak(string id, string anahtar, Windows.Storage.Streams.IRandomAccessStreamReference r)
        {
            string e; if (kapakAnahtar.TryGetValue(id, out e) && e == anahtar && kapakYol[id] != "") return kapakYol[id];
            if (r == null) return "";   // bazı programlar kapağı birkaç saniye sonra verir: yeniden denenir
            byte[] v; using (var s = Bekle(r.OpenReadAsync())) v = Oku(s);
            kapakAnahtar[id] = anahtar; return kapakYol[id] = Yaz(v);
        }
        static byte[] Oku(Windows.Storage.Streams.IRandomAccessStream s)
        {
            if (s.Size == 0 || s.Size > 12000000) return new byte[0]; uint n = (uint)s.Size; var o = new Windows.Storage.Streams.DataReader(s.GetInputStreamAt(0));
            var i = o.LoadAsync(n); var t = Stopwatch.StartNew(); while (i.Status == Windows.Foundation.AsyncStatus.Started) { if (t.ElapsedMilliseconds > 2500) throw new TimeoutException(); Thread.Sleep(4); }
            uint m = i.GetResults(); var b = new byte[m]; o.ReadBytes(b); o.DetachStream(); return b;
        }
        public static string Yaz(byte[] b)
        {
            if (b == null || b.Length < 200) return ""; string u = b[0] == 0x89 ? "png" : b[0] == 0x42 ? "bmp" : "jpg";
            no = (no + 1) % 6; string yol = Path.Combine(Medya.Klasor, "art_" + no + "." + u); File.WriteAllBytes(yol, b); return yol;
        }
        public static bool Komut(string id, string k)
        {
            if (y == null) return false; var gorulen = new HashSet<string>();
            foreach (var o in y.GetSessions())
            {
                string a = "sys:" + (o.SourceAppUserModelId ?? ""), i = a; for (int n = 2; !gorulen.Add(i); n++) i = a + "#" + n; if (i != id) continue;
                if (k == "playpause") return Bekle(o.TryTogglePlayPauseAsync()); if (k == "next") return Bekle(o.TrySkipNextAsync()); if (k == "previous") return Bekle(o.TrySkipPreviousAsync());
                if (k == "shuffle") return Bekle(o.TryChangeShuffleActiveAsync(!(o.GetPlaybackInfo().IsShuffleActive ?? false)));
                if (k == "repeat") { var m = o.GetPlaybackInfo().AutoRepeatMode ?? Windows.Media.MediaPlaybackAutoRepeatMode.None; return Bekle(o.TryChangeAutoRepeatModeAsync(m == Windows.Media.MediaPlaybackAutoRepeatMode.None ? Windows.Media.MediaPlaybackAutoRepeatMode.List : m == Windows.Media.MediaPlaybackAutoRepeatMode.List ? Windows.Media.MediaPlaybackAutoRepeatMode.Track : Windows.Media.MediaPlaybackAutoRepeatMode.None)); }
                if (k.StartsWith("to ")) return Bekle(o.TryChangePlaybackPositionAsync((long)(double.Parse(k.Substring(3), CultureInfo.InvariantCulture) * 1e7) + o.GetTimelineProperties().StartTime.Ticks));
            }
            return false;
        }
        public static void Etiket(string yol, Kaynak c)   // panelde açılan dosyanın adı, sanatçısı ve kapağı
        {
            try
            {
                var f = Bekle(Windows.Storage.StorageFile.GetFileFromPathAsync(yol)); bool film = c.Tur == "video";
                if (!film) { var m = Bekle(f.Properties.GetMusicPropertiesAsync()); if (!string.IsNullOrWhiteSpace(m.Title)) c.Baslik = m.Title; c.Sanatci = string.IsNullOrWhiteSpace(m.Artist) ? m.AlbumArtist ?? "" : m.Artist; c.Album = m.Album ?? ""; }
                using (var s = Bekle(f.GetThumbnailAsync(film ? Windows.Storage.FileProperties.ThumbnailMode.VideosView : Windows.Storage.FileProperties.ThumbnailMode.MusicView, 480), 6000)) if (s != null && s.Type == Windows.Storage.FileProperties.ThumbnailType.Image) c.Kapak = Yaz(Oku(s));
            }
            catch (Exception x) { Medya.Not("etiket", x); }
        }
    }

    // ---------- 2: pencereler ----------
    static class Pencereler
    {
        static readonly string[] Bilinen = { "vlc", "mpc-hc", "mpc-hc64", "mpc-be", "mpc-be64", "potplayer", "potplayer64", "potplayermini", "potplayermini64", "kmplayer", "kmplayer64", "kmplayer 64x", "smplayer", "mpv", "gom", "gom64", "aimp", "winamp", "musicbee", "foobar2000", "wmplayer" };
        public static List<Kaynak> Oku(HashSet<string> sistemde, List<SesOturum> ses)
        {
            var l = new List<Kaynak>(); var var_ = new HashSet<string>();
            W.EnumWindows((h, _) =>
            {
                try
                {
                    if (!W.IsWindowVisible(h)) return true; uint pid; W.GetWindowThreadProcessId(h, out pid); string s = Surec.Ad(pid);
                    if (!Bilinen.Contains(s) || sistemde.Any(q => Ad.Esles(q, s)) || var_.Contains(s) || W.GetWindow(h, 4) != IntPtr.Zero) return true;
                    string t = Ad.Pencereden(s, W.Metin(h)); if (t == "") return true;
                    string u = Ad.Uzanti(t); var c = new Kaynak { Id = "win:" + s, Ad = Ad.Uygulama(s), Surec = s, Pencere = h, Baslik = Ad.FilmAdi(t), Tur = Ad.VideoUz.Contains(u) || u == "" && Ad.FilmciMi(s) ? "video" : "music" };
                    if (c.Tur == "music") { int i = c.Baslik.IndexOf(" - "); if (i > 0) { c.Sanatci = c.Baslik.Substring(0, i).Trim(); c.Baslik = c.Baslik.Substring(i + 3).Trim(); } }
                    var o = ses.Where(q => q.Surec == s).ToList(); c.Durum = o.Any(q => q.Calan) ? "PLAYING" : "PAUSED";
                    if (s.StartsWith("potplayer"))
                    {
                        long d, k, z; if (Sor(h, 0x5006, out d)) { c.Durum = d == 2 ? "PLAYING" : d == 1 ? "PAUSED" : "STOPPED"; if (Sor(h, 0x5004, out k) && Sor(h, 0x5002, out z)) { c.Konum = k / 1000.0; c.Sure = z / 1000.0; c.Sarar = z > 0; } }
                    }
                    else if (s.StartsWith("mpc-")) Durum(h, c);
                    var_.Add(s); l.Add(c);
                }
                catch (Exception x) { Medya.Not("pencere", x); }
                return true;
            }, IntPtr.Zero);
            return l;
        }
        static bool Sor(IntPtr h, int n, out long v) { IntPtr r; bool b = W.SendMessageTimeout(h, 0x400, (IntPtr)n, IntPtr.Zero, 2, 150, out r) != IntPtr.Zero; v = r.ToInt64(); return b; }
        static readonly Regex Sayac = new Regex(@"^\s*-?((?:\d+:)?\d{1,2}:\d{2})(?:\.\d+)?\s*/\s*((?:\d+:)?\d{1,2}:\d{2})");
        static void Durum(IntPtr h, Kaynak c)   // MPC-HC: durum çubuğundaki "00:12:34 / 01:50:00"
        {
            W.EnumChildWindows(h, (a, _) =>
            {
                if (!W.IsWindowVisible(a)) return true; IntPtr r; var s = new StringBuilder(80); if (W.MetinAl(a, 0x0D, (IntPtr)80, s, 2, 60, out r) == IntPtr.Zero) return true;
                var m = Sayac.Match(s.ToString()); if (!m.Success) return true; c.Konum = Ad.Saat(m.Groups[1].Value); c.Sure = Ad.Saat(m.Groups[2].Value); return false;
            }, IntPtr.Zero);
        }
        public static bool Komut(Kaynak c, string k)
        {
            if (!W.IsWindow(c.Pencere)) return false;
            if (c.Surec.StartsWith("potplayer") && k.StartsWith("to ")) { W.PostMessage(c.Pencere, 0x400, (IntPtr)0x5005, (IntPtr)(long)(double.Parse(k.Substring(3), CultureInfo.InvariantCulture) * 1000)); return true; }
            if (c.Surec.StartsWith("mpc-")) { int n = k == "playpause" ? 889 : k == "previous" ? 921 : k == "next" ? 922 : 0; if (n == 0) return false; W.PostMessage(c.Pencere, 0x111, (IntPtr)n, IntPtr.Zero); return true; }
            int t = k == "playpause" ? 14 : k == "next" ? 11 : k == "previous" ? 12 : 0; if (t == 0) return false;
            W.PostMessage(c.Pencere, 0x319, c.Pencere, (IntPtr)(t << 16)); return true;   // klavyedeki medya tuşlarıyla aynı ileti
        }
        public static IntPtr Bul(Kaynak c)   // sistemden gelen oturumun film penceresi: o uygulamanın en büyük görünür penceresi
        {
            if (c.Pencere != IntPtr.Zero && W.IsWindow(c.Pencere)) return c.Pencere;
            IntPtr en = IntPtr.Zero; long alan = 0; string kimlik = c.Id.StartsWith("sys:") ? c.Id.Substring(4) : ""; bool paket = kimlik.Contains("!");
            W.EnumWindows((h, _) =>
            {
                if (!W.IsWindowVisible(h) || W.GetWindow(h, 4) != IntPtr.Zero || W.Metin(h) == "") return true; uint pid; W.GetWindowThreadProcessId(h, out pid);
                if (!Ad.Esles(c.Surec, Surec.Ad(pid)) && !(paket && string.Equals(W.Kimlik(h), kimlik, StringComparison.OrdinalIgnoreCase))) return true;
                W.RECT r; W.GetWindowRect(h, out r); long a = W.IsIconic(h) ? 1 : (long)(r.R - r.L) * (r.B - r.T); if (a > alan) { alan = a; en = h; } return true;
            }, IntPtr.Zero);
            return en;
        }
        public static Rectangle VideoAlani(IntPtr h, out Size ic)   // penceredeki asıl görüntü bölümü (menü ve düğmeler dışarıda), iç alana göre
        {
            W.RECT r; W.GetClientRect(h, out r); ic = new Size(r.R, r.B); var tam = new Rectangle(0, 0, r.R, r.B); var o = new W.POINT(); W.ClientToScreen(h, ref o); Rectangle en = Rectangle.Empty; long alan = 0;
            W.EnumChildWindows(h, (a, _) =>
            {
                if (!W.IsWindowVisible(a)) return true; W.RECT c; W.GetWindowRect(a, out c); var q = Rectangle.Intersect(tam, new Rectangle(c.L - o.X, c.T - o.Y, c.R - c.L, c.B - c.T)); long s = (long)q.Width * q.Height;
                bool video = Regex.IsMatch(W.Sinif(a), "video|VLC|D3D|EVR|MPC", RegexOptions.IgnoreCase); if (video) s = s * 5 / 4;
                if (q.Width > 80 && q.Height > 60 && s >= alan) { alan = s; en = q; } return true;   // eşitse içtekini alır
            }, IntPtr.Zero);
            return en != Rectangle.Empty && (long)en.Width * en.Height * 10 >= (long)tam.Width * tam.Height * 4 ? en : tam;
        }
    }

    // ---------- 3 ve 4: panelin video alanındaki pencere ----------
    sealed class Perde : Form
    {
        readonly bool tik; public Perde(bool tiklanir) { tik = tiklanir; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.Black; Text = D.T("TDRainmeter Ekran"); Bounds = new Rectangle(-4000, -4000, 16, 16); }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80 | 0x08000000; if (!tik) p.ExStyle |= 0x80000 | 0x20; return p; } }   // araç penceresi, odak almaz; ayna tıklamayı panele geçirir
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (!tik) W.SetLayeredWindowAttributes(Handle, 0, 255, 2); }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x21 && tik) { m.Result = (IntPtr)3; return; } base.WndProc(ref m); }   // tıklayınca öne geçmez
    }

    public static partial class Medya
    {
        public static string Klasor = ""; static readonly object kilit = new object(); static List<Kaynak> liste = new List<Kaynak>(); static List<SesOturum> ses = new List<SesOturum>();
        static readonly Queue<string[]> isler = new Queue<string[]>(); static volatile bool bitti; static string secili = ""; static readonly Dictionary<string, string> hatalar = new Dictionary<string, string>(); public static bool Deneme; static Thread okur, pencere; static Form arac;
        static volatile string gorunum = /*k*/"yok"; public static string Gorunum { get { return gorunum; } } public static string Hata { get { lock (hatalar) return string.Join("; ", hatalar.Select(q => q.Key + ": " + q.Value)); } }
        internal static void Not(string yer, Exception x) { lock (hatalar) hatalar[D.T(yer)] = x.GetType().Name + " " + x.Message.Replace('\r', ' ').Replace('\n', ' '); }

        public static void Baslat(string klasor)
        {
            if (Ayarlar != "") D.Oku(Ayarlar);
            Klasor = klasor; Gizli.Kurtar();
            okur = new Thread(OkuDongu) { IsBackground = true, Name = "TDR oku" }; okur.SetApartmentState(ApartmentState.MTA); okur.Start();
            pencere = new Thread(PencereDongu) { IsBackground = true, Name = "TDR pencere" }; pencere.SetApartmentState(ApartmentState.STA); pencere.Start();
        }
        public static Kaynak[] Liste() { lock (kilit) return liste.ToArray(); }
        public static void Sec(string id) { secili = id ?? ""; }
        public static int SesDuzeyi(string surec)   // -1: bilinmiyor, 0-100; kapalıysa 0
        {
            if (surec == "dosya") return Oynatici.Duzey; lock (kilit) { var l = ses.Where(q => Ad.Esles(Asil(surec), q.Surec)).ToList(); if (l.Count == 0) return -1; var o = l.FirstOrDefault(q => q.Calan) ?? l[0]; return o.Kapali ? 0 : (int)Math.Round(o.Duzey * 100); }
        }
        static string Asil(string s) { return s == "tarayici" ? TarayiciSureci() : s; }
        public static string TarayiciSureci() { lock (kilit) { var o = ses.Where(q => Ad.TarayiciMi(q.Surec)).OrderByDescending(q => q.Calan).FirstOrDefault(); return o == null ? "" : o.Surec; } }
        public static void Komut(string id, string surec, string k) { lock (isler) isler.Enqueue(new[] { id ?? "", surec ?? "", k ?? "" }); }
        public static void Bitir()
        {
            bitti = true; Gizli.Goster(); try { if (arac != null && arac.IsHandleCreated) arac.Invoke((Action)(() => { Oynatici.Kapat(true); Application.ExitThread(); })); } catch { }
        }

        // Windows'un medya sistemi yoksa (çok eski ya da eksik kurulumlar) yalnız bu işlevler başarısız olur, gerisi çalışır
        [MethodImpl(MethodImplOptions.NoInlining)] static List<Kaynak> SistemOku() { return Sistem.Oku(); }
        [MethodImpl(MethodImplOptions.NoInlining)] static bool SistemKomut(string id, string k) { return Sistem.Komut(id, k); }
        [MethodImpl(MethodImplOptions.NoInlining)] static void SistemEtiket(string y, Kaynak k) { Sistem.Etiket(y, k); }

        static void OkuDongu()
        {
            var son = DateTime.MinValue;
            while (!bitti)
            {
                string[] i = null; lock (isler) if (isler.Count > 0) i = isler.Dequeue();
                if (i != null) { try { Uygula(i[0], i[1], i[2]); } catch (Exception x) { Not("komut", x); } son = DateTime.UtcNow.AddMilliseconds(-450); continue; }
                if ((DateTime.UtcNow - son).TotalMilliseconds > 700)
                {
                    son = DateTime.UtcNow; var l = new List<Kaynak>(); var s = Ses.Liste();
                    try { l.AddRange(SistemOku()); } catch (Exception x) { Not("sistem", x); }
                    try { l.AddRange(Pencereler.Oku(new HashSet<string>(l.Select(q => q.Surec)), s)); } catch (Exception x) { Not("pencereler", x); }
                    var d = Oynatici.Kaynak(); if (d != null) l.Insert(0, d);
                    lock (kilit) { foreach (var o in ses) Marshal.ReleaseComObject(o.Nesne); liste = l; ses = s; }
                }
                Thread.Sleep(40);
            }
        }
        static void Uygula(string id, string surec, string k)
        {
            if (k.StartsWith("vol "))
            {
                int d = int.Parse(k.Substring(4), CultureInfo.InvariantCulture); if (id == "dosya") { arac.BeginInvoke((Action)(() => Oynatici.SesDegis(d))); return; }
                lock (kilit) { string s = Asil(surec); foreach (var o in ses.Where(q => Ad.Esles(s, q.Surec))) { var y = (ISimpleAudioVolume)o.Nesne; if (d == 0) { y.SetMute(o.Kapali ? 0 : 1, IntPtr.Zero); o.Kapali = !o.Kapali; } else { o.Duzey = Math.Max(0, Math.Min(1, (float)Math.Round(o.Duzey * 100 + d) / 100)); y.SetMasterVolume(o.Duzey, IntPtr.Zero); if (o.Kapali) { y.SetMute(0, IntPtr.Zero); o.Kapali = false; } } } }
                return;
            }
            if (Ek(k)) return; if (k == "open" || k.StartsWith("file ") || k == "close" || k == "full" || id == "dosya") { arac.BeginInvoke((Action)(() => { try { Oynatici.Komut(k); } catch (Exception x) { Not("dosya", x); } })); return; }
            Kaynak c; lock (kilit) c = liste.FirstOrDefault(q => q.Id == id); if (c == null) return;
            if (k == "hide") { arac.BeginInvoke((Action)(() => Gizli.Degis(Pencereler.Bul(c)))); return; }
            if (id.StartsWith("sys:")) { if (!SistemKomut(id, k)) Not("komut", new Exception(D.F("{0} desteklenmiyor", k))); } else if (id.StartsWith("win:")) Pencereler.Komut(c, k);
        }

        // ---- pencere iş parçacığı
        static Perde ayna; static IntPtr kucuk, kaynakP; static Kaynak bakilan; static Rectangle alan; static bool doldur, goster; static DateTime panelAn; static IntPtr kabuk;
        static void PencereDongu()
        {
            try
            {
                try { W.SetThreadDpiAwarenessContext((IntPtr)(-2)); } catch (EntryPointNotFoundException) { }
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException, true); Application.ThreadException += (q, x) => Not(D.T("çizim"), x.Exception);   // hata penceresi hiç açılmaz
                arac = new Form { ShowInTaskbar = false }; var _ = arac.Handle; ayna = new Perde(false); _ = ayna.Handle;
                var z = new System.Windows.Forms.Timer { Interval = 120 }; z.Tick += (a, b) => { try { Tur(); } catch (Exception x) { Not(D.T("görüntü"), x); } }; z.Start();
                Application.Run();
            }
            catch (Exception x) { Not("pencere", x); }
        }
        static IntPtr Kabuk()   // Rainmeter'daki panel penceresi: başlığı ini dosyasının yoludur
        {
            if (kabuk != IntPtr.Zero && W.IsWindow(kabuk)) return kabuk; kabuk = IntPtr.Zero;
            W.EnumWindows((h, _) => { if (W.Sinif(h) == "RainmeterMeterWindow" && W.Metin(h).EndsWith("YouTube Player.ini", StringComparison.OrdinalIgnoreCase)) { kabuk = h; return false; } return true; }, IntPtr.Zero); return kabuk;
        }
        static void PanelOku()   // panel.txt: video alanının paneldeki yeri (piksel), görünsün mü, doldur mu
        {
            string y = Path.Combine(Klasor, "panel.txt"); if (!File.Exists(y)) return; var an = File.GetLastWriteTimeUtc(y); if (an == panelAn) return;
            var p = File.ReadAllText(y).Trim().Split(' '); if (p.Length < 6) return; panelAn = an; var n = p.Select(q => (int)Math.Round(double.Parse(q, CultureInfo.InvariantCulture))).ToArray(); alan = new Rectangle(n[0], n[1], n[2], n[3]); goster = n[4] == 1; doldur = n[5] == 1;
        }
        internal static bool Yerlestir(Form f, Rectangle ic)   // panelin hemen üstüne, öteki pencerelerin altına
        {
            var k = Kabuk(); W.RECT r; if (k == IntPtr.Zero || !W.IsWindowVisible(k) || !W.GetWindowRect(k, out r)) { if (f.Visible) f.Hide(); return false; }
            bool kUst = (W.GetWindowLong(k, -20) & 8) != 0, fUst = (W.GetWindowLong(f.Handle, -20) & 8) != 0; if (fUst && !kUst) W.SetWindowPos(f.Handle, (IntPtr)(-2), 0, 0, 0, 0, 0x13);   // film modu bitti
            var ust = W.GetWindow(k, 3); bool yerinde = ust == f.Handle; if (!f.Visible) { W.ShowWindow(f.Handle, 4); f.Visible = true; yerinde = false; ust = W.GetWindow(k, 3); }
            if (kUst) { if (ust == IntPtr.Zero) ust = (IntPtr)(-1); } else if (ust != IntPtr.Zero && (W.GetWindowLong(ust, -20) & 8) != 0) ust = IntPtr.Zero;   // hep üstte duran bir pencerenin arkasına konursa o da üstte kalırdı
            var h = new Rectangle(r.L + ic.X, r.T + ic.Y, ic.Width, ic.Height); W.RECT m; W.GetWindowRect(f.Handle, out m);
            if (!yerinde || m.R_ != h) W.SetWindowPos(f.Handle, yerinde || ust == IntPtr.Zero ? IntPtr.Zero : ust, h.X, h.Y, h.Width, h.Height, (uint)(0x10 | 0x200 | (yerinde ? 4 : 0))); return true;
        }
        static void AynaBirak() { if (kucuk != IntPtr.Zero) { W.DwmUnregisterThumbnail(kucuk); kucuk = IntPtr.Zero; } kaynakP = IntPtr.Zero; if (ayna.Visible) ayna.Hide(); }
        static void Tur()
        {
            PanelOku(); Gizli.Bak(); Oynatici.Tur(alan, goster, doldur, secili == "dosya");
            if (secili == "dosya") { AynaBirak(); gorunum = Oynatici.Film ? "dosya" : D.T("yok"); return; }
            Kaynak c; lock (kilit) c = liste.FirstOrDefault(q => q.Id == secili);
            if (c == null || c.Tur != "video" || c.Durum == "STOPPED" || Ad.TarayiciMi(c.Surec)) { AynaBirak(); gorunum = /*k*/"yok"; bakilan = null; return; }
            IntPtr p = kaynakP; if (p == IntPtr.Zero || !W.IsWindow(p) || bakilan == null || bakilan.Id != c.Id) p = Pencereler.Bul(c); bakilan = c;
            if (p == IntPtr.Zero) { AynaBirak(); gorunum = /*k*/"yok"; return; }
            if (W.IsIconic(p)) { AynaBirak(); gorunum = "kucuk"; return; }
            if (kucuk == IntPtr.Zero || kaynakP != p) { AynaBirak(); int d = W.DwmRegisterThumbnail(ayna.Handle, p, out kucuk); if (d != 0) { kucuk = IntPtr.Zero; Not("ayna", new Exception(d.ToString("X8"))); if (!Deneme) { gorunum = /*k*/"yok"; return; } } kaynakP = p; }
            gorunum = "ayna"; if (!goster || alan.Width < 20) { if (ayna.Visible) ayna.Hide(); return; }
            if (!Yerlestir(ayna, alan)) return; Size ic; var v = Pencereler.VideoAlani(p, out ic);
            if (doldur && v.Width > 0) { double o = (double)alan.Width / alan.Height; var y = v; if ((double)v.Width / v.Height > o) { y.Width = (int)(v.Height * o); y.X += (v.Width - y.Width) / 2; } else { y.Height = (int)(v.Width / o); y.Y += (v.Height - y.Height) / 2; } v = y; }
            var q2 = new W.KUCUK { flags = 1 | 2 | 4 | 8 | 16, hedef = W.RECT.Of(Ad.Sigdir(v.Size, new Rectangle(0, 0, alan.Width, alan.Height), false)), kaynak = W.RECT.Of(v), opak = 255, gorunur = true, icAlan = true };
            int u = W.DwmUpdateThumbnailProperties(kucuk, ref q2); if (u != 0 && !Deneme) { Not("ayna", new Exception(D.T("güncelleme ") + u.ToString("X8"))); AynaBirak(); }
        }

        // ---- oynatıcının penceresini ekranın kenarına çek (film yalnız panelde görünür), istenince geri getir
        static class Gizli
        {
            static IntPtr p; static W.YER eski; static bool bosta; static DateTime an; static string Dosya { get { return Path.Combine(Klasor, "gizli.txt"); } }
            public static void Degis(IntPtr h) { if (p != IntPtr.Zero) { Goster(); return; } if (h == IntPtr.Zero || !W.IsWindow(h)) return; Al(h); }
            static void Al(IntPtr h)
            {
                eski = new W.YER { len = Marshal.SizeOf(typeof(W.YER)) }; if (!W.GetWindowPlacement(h, ref eski)) return;
                uint pid; W.GetWindowThreadProcessId(h, out pid); File.WriteAllText(Dosya, string.Join(" ", new[] { h.ToInt64(), pid, eski.show, eski.normal.L, eski.normal.T, eski.normal.R, eski.normal.B }.Select(q => q.ToString(CultureInfo.InvariantCulture))));
                if (eski.show != 1) W.ShowWindow(h, 4); var e = SystemInformation.VirtualScreen; W.RECT r; W.GetWindowRect(h, out r);
                W.SetWindowPos(h, (IntPtr)1, e.Right - 2, Math.Max(e.Top, r.T), 0, 0, 0x10 | 0x1);   // iki piksellik kenarı ekranda kalır, yoksa Windows çizmeyi bırakabilir
                p = h; bosta = false; an = DateTime.UtcNow; W.SetForegroundWindow(W.GetShellWindow());
            }
            public static void Goster()
            {
                if (p == IntPtr.Zero) return; var h = p; p = IntPtr.Zero; if (W.IsWindow(h)) { eski.len = Marshal.SizeOf(typeof(W.YER)); if (eski.show == 2) eski.show = 1; W.SetWindowPlacement(h, ref eski); } try { File.Delete(Dosya); } catch { }
            }
            public static void Bak()   // görev çubuğundan tıklanırsa pencere kendiliğinden geri gelir
            {
                if (p == IntPtr.Zero) return; if (!W.IsWindow(p)) { p = IntPtr.Zero; try { File.Delete(Dosya); } catch { } return; }
                if ((DateTime.UtcNow - an).TotalMilliseconds < 1500) return; bool on = W.GetForegroundWindow() == p; if (!on) bosta = true; else if (bosta) Goster();
            }
            public static void Kurtar()   // köprü kapanmışsa ekran dışında kalan pencereyi geri getirir
            {
                try
                {
                    if (!File.Exists(Dosya)) return; var n = File.ReadAllText(Dosya).Split(' ').Select(q => long.Parse(q, CultureInfo.InvariantCulture)).ToArray(); var h = (IntPtr)n[0]; uint pid; W.GetWindowThreadProcessId(h, out pid);
                    if (W.IsWindow(h) && pid == n[1]) { eski = new W.YER { show = (int)n[2], normal = new W.RECT { L = (int)n[3], T = (int)n[4], R = (int)n[5], B = (int)n[6] } }; p = h; Goster(); } else File.Delete(Dosya);
                }
                catch (Exception x) { Not("gizli", x); }
            }
        }

        // ---- panelde açılan dosya
        static class Oynatici
        {
            static IMFPMediaPlayer o; static Perde f; static List<string> dizi = new List<string>(); static int sira; static Kaynak k; static bool caldi, tamEkran; static DateTime acilis; static double don; static int hatali, durus; static readonly Dictionary<string, double> yer = new Dictionary<string, double>(); static bool okundu;
            public static int Duzey = 100; public static bool Film { get { return k != null && k.Tur == "video" && o != null; } }
            static Guid Z = Guid.Empty;
            static bool radyo; static List<string> istasyon; static List<Metin.Alt> alt = new List<Metin.Alt>(); static Altyazi altF; public static string Adres { get { return dizi.Count > sira ? dizi[sira] : ""; } }
            public static Kaynak Kaynak() { var a = k; if (a == null) return null; return new Kaynak { Id = "dosya", Ad = radyo ? "RADYO" : "TDRainmeter", Surec = "dosya", Baslik = a.Baslik, Sanatci = a.Sanatci, Album = a.Album, Durum = a.Durum, Tur = a.Tur, Kapak = a.Kapak, Konum = a.Konum, Sure = a.Sure, Sarar = a.Sure > 0 }; }
            static string YerDosya { get { return Path.Combine(Klasor, "devam.txt"); } }
            static void YerOku() { if (okundu) return; okundu = true; try { foreach (var s in File.ReadAllLines(YerDosya)) { int i = s.IndexOf('|'); double v; if (i > 0 && double.TryParse(s.Substring(0, i), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) yer[s.Substring(i + 1)] = v; } } catch { } }
            static void YerYaz()
            {
                if (radyo || k == null || dizi.Count == 0) return; string y = dizi[sira]; yer.Remove(y); if (k.Sure > 600 && k.Konum > 60 && k.Konum < k.Sure * .95) yer[y] = k.Konum;   // uzun kayıtlar kaldığı yerden
                try { File.WriteAllLines(YerDosya, yer.Reverse().Take(40).Reverse().Select(q => q.Value.ToString("0", CultureInfo.InvariantCulture) + "|" + q.Key)); } catch { }
            }
            static bool Medya_(string y) { string u = Path.GetExtension(y).ToLowerInvariant(); return Ad.VideoUz.Contains(u) || Ad.MuzikUz.Contains(u); }
            public static void Komut(string s)
            {
                if (s == "open") { Sor(); return; }
                if (s.StartsWith("file ")) { Listele(new[] { s.Substring(5) }); return; }
                if (s == "close") { Kapat(true); return; }
                if (s == "full") { if (Film) { tamEkran = !tamEkran; TamEkran(); } return; }
                if (k == null) return;
                if (s == "next") { Gec(1); return; } if (s == "previous") { if (!radyo && k.Konum > 5 && o != null) Git(0); else Gec(-1); return; } if (o == null) return;
                if (s == "playpause") { if (k.Durum == "PLAYING") o.Pause(); else o.Play(); } else if (s.StartsWith("to ")) Git(double.Parse(s.Substring(3), CultureInfo.InvariantCulture));
            }
            public static void Radyo(List<string> l, string secilen)
            {
                Kapat(true); var p = secilen.Split('|'); istasyon = l; radyo = true; dizi = new List<string> { p[4] }; sira = 0; hatali = 0; k = new Kaynak { Id = "dosya", Tur = "music", Baslik = p[1], Sanatci = D.T("CANLI YAYIN"), Durum = "PLAYING" }; caldi = false; durus = 0; acilis = DateTime.UtcNow; don = 0;
                int h = W.MFPCreateMediaPlayer(p[4], true, 0, IntPtr.Zero, IntPtr.Zero, out o); if (h != 0) { o = null; Acilmadi(h.ToString("X8")); return; } o.SetVolume(Duzey / 100f); var bu = k; string adres = p[4], ist = p[1];
                new Thread(() => { while (k == bu && radyo) { string t = null; try { t = Yayin.Parca(adres); } catch (Exception x) { Not(D.T("yayın adı"), x); } if (k != bu) return; if (t == null) return; if (t != "") { bu.Baslik = t; bu.Sanatci = ist; } else { bu.Baslik = ist; bu.Sanatci = D.T("CANLI YAYIN"); } for (int i = 0; i < 50 && k == bu; i++) Thread.Sleep(500); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
            }
            static void AltYukle(string y)   // filmle aynı adlı .srt; önce Türkçe olan
            {
                alt = new List<Metin.Alt>(); try { string b = Path.GetFileNameWithoutExtension(y); var l = Directory.GetFiles(Path.GetDirectoryName(y), "*.srt").Where(q => Path.GetFileName(q).StartsWith(b, StringComparison.OrdinalIgnoreCase)).OrderBy(q => System.Text.RegularExpressions.Regex.IsMatch(q, @"[._-](tr|tur|turkish)\.srt$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? 0 : 1).ThenBy(q => q.Length).ToArray(); if (l.Length > 0) alt = Metin.Srt(Metin.Coz(File.ReadAllBytes(l[0]))); } catch (Exception x) { Not(D.T("altyazı"), x); }
            }
            static void AltTur()
            {
                bool g = altAcik && Film && alt.Count > 0 && f != null && f.Visible; if (!g) { if (altF != null && altF.Visible) altF.Hide(); return; } if (altF == null) { altF = new Altyazi(); var _ = altF.Handle; }
                double s = k.Konum; var a = alt.FirstOrDefault(q => s >= q.Bas && s < q.Son); altF.Yaz(a == null ? "" : a.Yazi); W.RECT r; W.GetWindowRect(f.Handle, out r); int h = Math.Max(30, (r.B - r.T) * 2 / 5); if (!altF.Visible) { W.ShowWindow(altF.Handle, 4); altF.Visible = true; }
                bool u = (W.GetWindowLong(f.Handle, -20) & 8) != 0; IntPtr ust = W.GetWindow(f.Handle, 3); if (ust == altF.Handle && altF.Bounds == new Rectangle(r.L, r.B - h, r.R - r.L, h)) return; if (ust == altF.Handle) ust = W.GetWindow(altF.Handle, 3); if (!u && ust != IntPtr.Zero && (W.GetWindowLong(ust, -20) & 8) != 0) ust = IntPtr.Zero; if (!u) W.SetWindowPos(altF.Handle, (IntPtr)(-2), 0, 0, 0, 0, 0x13); W.SetWindowPos(altF.Handle, u && ust == IntPtr.Zero ? (IntPtr)(-1) : ust, r.L, r.B - h, r.R - r.L, h, 0x10 | 0x200);
            }
            static void Sor()
            {
                using (var d = new OpenFileDialog { Title = D.T("TDRainmeter: film ya da müzik seçin"), Multiselect = true, Filter = D.T("Film ve müzik|") + string.Join(";", Ad.VideoUz.Concat(Ad.MuzikUz).Select(q => "*" + q)) + D.T("|Filmler|") + string.Join(";", Ad.VideoUz.Select(q => "*" + q)) + D.T("|Müzik|") + string.Join(";", Ad.MuzikUz.Select(q => "*" + q)) + D.T("|Bütün dosyalar|*.*") })
                {
                    using (var ust = new Form { TopMost = true, ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None, Size = new Size(1, 1), StartPosition = FormStartPosition.CenterScreen, Opacity = 0 }) { ust.Show(); ust.Activate(); if (d.ShowDialog(ust) != DialogResult.OK) return; }
                    Listele(d.FileNames);
                }
            }
            static void Listele(string[] y)
            {
                YerYaz(); if (y.Length == 1)   // tek dosya: klasördeki aynı türden ötekiler sıraya girer
                {
                    string u = Path.GetExtension(y[0]).ToLowerInvariant(); var tur = Ad.VideoUz.Contains(u) ? Ad.VideoUz : Ad.MuzikUz; dizi = Directory.GetFiles(Path.GetDirectoryName(y[0])).Where(q => tur.Contains(Path.GetExtension(q).ToLowerInvariant())).OrderBy(q => Ad.Dogal(Path.GetFileName(q)), StringComparer.Ordinal).ToList();
                    sira = dizi.FindIndex(q => string.Equals(q, y[0], StringComparison.OrdinalIgnoreCase)); if (sira < 0) { dizi = new List<string> { y[0] }; sira = 0; }
                }
                else { dizi = y.OrderBy(q => Ad.Dogal(Path.GetFileName(q)), StringComparer.Ordinal).ToList(); sira = 0; }
                hatali = 0; Ac();
            }
            static void Gec(int n) { if (radyo) { int i = istasyon.FindIndex(q => q.EndsWith("|" + dizi[0])); if (istasyon.Count > 0) Radyo(istasyon, istasyon[((i + n) % istasyon.Count + istasyon.Count) % istasyon.Count]); return; } YerYaz(); if (dizi.Count == 0) return; int y = sira + n; if (y < 0 || y >= dizi.Count) { Kapat(true); return; } sira = y; Ac(); }
            static void Ac()
            {
                Kapat(false); radyo = false; YerOku(); string y = dizi[sira]; AltYukle(y); string u = Path.GetExtension(y).ToLowerInvariant(); bool film = Ad.VideoUz.Contains(u);
                var yeni = new Kaynak { Id = "dosya", Tur = film ? "video" : "music", Baslik = Ad.FilmAdi(Path.GetFileName(y)), Durum = "PLAYING" }; k = yeni; if (f == null) { f = new Perde(true); f.MouseClick += Tik; f.MouseWheel += (a, b) => SesDegis(b.Delta > 0 ? 5 : -5); f.MouseDoubleClick += (a, b) => { cift = DateTime.UtcNow; tamEkran = !tamEkran; TamEkran(); }; f.KeyDown += (a, b) => { if (b.KeyCode == Keys.Escape) { tamEkran = false; TamEkran(); } else if (b.KeyCode == Keys.Space) Komut("playpause"); }; f.Paint += (a, b) => { if (o != null) o.UpdateVideo(); }; f.Resize += (a, b) => { if (o != null) o.UpdateVideo(); }; }
                new Thread(() => { try { SistemEtiket(y, yeni); } catch (Exception x) { Not("etiket", x); } }) { IsBackground = true }.Start();
                caldi = false; durus = 0; acilis = DateTime.UtcNow; double v; don = yer.TryGetValue(y, out v) ? v : 0; int h = W.MFPCreateMediaPlayer(y, true, 0, IntPtr.Zero, film ? f.Handle : IntPtr.Zero, out o);
                if (h != 0) { o = null; Acilmadi(h.ToString("X8")); return; } o.SetVolume(Duzey / 100f);
            }
            static void Acilmadi(string kod) { Not("dosya", new Exception((radyo ? "radyo" : Path.GetFileName(dizi[sira])) + " " + D.T("açılamadı") + " " + kod)); if (k != null) { k.Sanatci = radyo ? D.T("YAYIN AÇILAMADI") : D.T("WINDOWS BU BİÇİMİ AÇAMADI"); k.Durum = "PAUSED"; } if (!radyo && ++hatali < 3 && dizi.Count > sira + 1 && k != null && k.Tur == "music") Gec(1); }
            static DateTime cift; static void Tik(object a, MouseEventArgs b) { if (b.Button != MouseButtons.Left) return; var t = new System.Windows.Forms.Timer { Interval = 300 }; t.Tick += (q, w) => { t.Dispose(); if ((DateTime.UtcNow - cift).TotalMilliseconds > 600) Komut("playpause"); }; t.Start(); }   // çift tıklama tam ekran yapar, tek tıklama duraklatır
            static void TamEkran() { if (f == null) return; if (tamEkran) { var e = Screen.FromHandle(f.Handle).Bounds; W.SetWindowPos(f.Handle, (IntPtr)(-1), e.X, e.Y, e.Width, e.Height, 0x40); f.Activate(); W.SetForegroundWindow(f.Handle); } else W.SetWindowPos(f.Handle, (IntPtr)(-2), 0, 0, 0, 0, 0x13); }
            static void Git(double s) { var v = new W.PV { vt = 20, h = (long)(Math.Max(0, s) * 1e7) }; if (o.SetPosition(ref Z, ref v) != 0) { v.vt = 21; int h = o.SetPosition(ref Z, ref v); if (h != 0) { Not("konum", new Exception(h.ToString("X8"))); return; } } if (k != null) k.Konum = s; }
            public static void SesDegis(int d) { Duzey = d == 0 ? (Duzey > 0 ? 0 : 60) : Math.Max(0, Math.Min(100, Duzey + d)); if (o != null) o.SetVolume(Duzey / 100f); }
            public static void Kapat(bool tam) { if (o != null) { if (tam) YerYaz(); try { o.Shutdown(); } catch { } try { Marshal.ReleaseComObject(o); } catch { } o = null; } if (tam) { k = null; radyo = false; alt = new List<Metin.Alt>(); AltTur(); dizi = new List<string>(); tamEkran = false; if (f != null) f.Hide(); } }
            public static void Tur(Rectangle alan, bool goster, bool doldur, bool secili_)
            {
                if (k == null) return; if (o != null)
                {
                    int s; if (o.GetState(out s) == 0)
                    {
                        if (s != 1) durus = 0;
                        W.PV v; if (o.GetPosition(ref Z, out v) == 0) k.Konum = v.h / 1e7; if (o.GetDuration(ref Z, out v) == 0) k.Sure = v.h / 1e7;
                        if (s == 2) { if (!caldi) { caldi = true; hatali = 0; o.SetAspectRatioMode(1); if (don > 0) { Git(don); don = 0; } } k.Durum = "PLAYING"; }
                        else if (s == 3) k.Durum = "PAUSED"; else if (s == 1 && caldi) { if (++durus > (radyo ? 40 : 4)) { if (radyo) { k.Durum = "PAUSED"; k.Sanatci = D.T("YAYIN KESİLDİ"); return; } yer.Remove(dizi[sira]); k.Konum = 0; Gec(1); return; } } else if (!caldi && (DateTime.UtcNow - acilis).TotalSeconds > (radyo ? 20 : 12)) { Kapat(false); Acilmadi(D.T("süre")); }
                    }
                }
                if (k.Tur == "video" || altF != null) AltTur(); if (f == null) return; if (!Film) { if (f.Visible) f.Hide(); return; } if (tamEkran) return;
                if (!secili_ || !goster || alan.Width < 20) { if (f.Visible) f.Hide(); return; } Yerlestir(f, alan);
            }
        }
    }
}
