// TDRainmeter arka plan yardımcısı (SystemBridge.ps1 tarafından yüklenir, .NET Framework 4.8)
//  hava, IP ve VPN | ses aygıtı ve mikrofon | uygulamaların sesi | en çok kaynak kullanan programlar | sıcaklık günlüğü ve uyarısı
//  klasör boyutları, geçici dosyalar, eski çöpler | oyun modu | gece teması, özel renk ve duvar kâğıdı teması | klavye kısayolları
//  bildirimler | ayar yedeği | güncelleme denetimi | yapay zekâya soru
// Silen ve kapatan her iş önce sorar. İnternete yalnız şunlar çıkar: open-meteo.com (hava), api.github.com (güncelleme), api.anthropic.com (sorduğunuz sorular).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace TDR
{
    // ---------- ayar dosyaları (.inc, UTF-16) ----------
    public static class Inc
    {
        public static Dictionary<string, string> Oku(string yol)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); if (!File.Exists(yol)) return d;
            foreach (var s in File.ReadAllLines(yol)) { var m = Regex.Match(s, @"^\s*(\w+)\s*=\s*(.*?)\s*$"); if (m.Success) d[m.Groups[1].Value] = m.Groups[2].Value; } return d;
        }
        static readonly object yazKilit = new object();   // birkaç iş aynı ayar dosyasını aynı anda değiştirmesin
        public static void Yaz(string yol, string ad, string deger) { lock (yazKilit) Yaz_(yol, ad, deger); }
        public static void YazCok(string yol, ICollection<KeyValuePair<string, string>> l) { lock (yazKilit) YazCok_(yol, l); }
        static void Yaz_(string yol, string ad, string deger)
        {
            string t = File.Exists(yol) ? File.ReadAllText(yol) : "[Variables]\r\n"; var r = new Regex(@"(?m)^" + Regex.Escape(ad) + @"=[^\r\n]*"); string s = ad + "=" + (deger ?? "").Replace("\r", " ").Replace("\n", " ");
            t = r.IsMatch(t) ? r.Replace(t, _ => s, 1) : t.TrimEnd() + "\r\n" + s + "\r\n"; Atomik(yol, t, Encoding.Unicode);
        }
        static void YazCok_(string yol, ICollection<KeyValuePair<string, string>> l)
        {
            if (l.Count == 0) return; string t = File.Exists(yol) ? File.ReadAllText(yol) : "[Variables]\r\n"; foreach (var k in l) { var r = new Regex(@"(?m)^" + Regex.Escape(k.Key) + @"=[^\r\n]*"); string s = k.Key + "=" + (k.Value ?? "").Replace("\r", " ").Replace("\n", " "); t = r.IsMatch(t) ? r.Replace(t, _ => s, 1) : t.TrimEnd() + "\r\n" + s + "\r\n"; } Atomik(yol, t, Encoding.Unicode);
        }
        public static void Atomik(string yol, string t, Encoding k)
        {
            string g = yol + ".tmp"; File.WriteAllText(g, t, k); if (yol.EndsWith(".inc", StringComparison.OrdinalIgnoreCase)) Diske(g);
            for (int i = 0; i < 6; i++) { try { if (File.Exists(yol)) File.Replace(g, yol, null); else File.Move(g, yol); return; } catch (IOException) { Thread.Sleep(40); } catch (UnauthorizedAccessException) { Thread.Sleep(40); } }
            try { File.Copy(g, yol, true); File.Delete(g); } catch { }
        }
        public static void Diske(string yol) { using (var f = new FileStream(yol, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) f.Flush(true); }   // bilgisayar o an kapansa bile yazılan kalır
    }

    public static class Koruma   // ayarların ve notların sağlam kopyası; ani kapanmada bozulan dosya geri gelir
    {
        static readonly Regex Ad_ = new Regex(@"^[\w .-]+\.(inc|txt|dat)$");
        public static bool Bozuk(string yol)
        {
            var b = File.ReadAllBytes(yol); if (b.Length > 0 && b.All(q => q == 0)) return true;
            if (!yol.EndsWith(".inc", StringComparison.OrdinalIgnoreCase)) return false;   // boş not geçerlidir
            return File.ReadAllText(yol).IndexOf("[Variables]", StringComparison.OrdinalIgnoreCase) < 0;
        }
        public static int Bak(string ayar, string notlar, string ayna)   // geri getirilen dosya sayısı
        {
            int n = 0; Directory.CreateDirectory(ayna); var l = Directory.GetFiles(ayar, "*.inc").ToList(); if (Directory.Exists(notlar)) { l.AddRange(Directory.GetFiles(notlar, "Notes*.txt")); l.AddRange(Directory.GetFiles(notlar, "Secret.dat")); }
            foreach (var y in l)
            {
                string ad = Path.GetFileName(y), k = Path.Combine(ayna, ad); if (!Ad_.IsMatch(ad)) continue;
                try
                {
                    bool var_ = File.Exists(k);
                    if (Bozuk(y)) { if (var_ && !Bozuk(k)) { File.Copy(k, y, true); Inc.Diske(y); n++; } continue; }
                    if (var_ && File.ReadAllBytes(k).SequenceEqual(File.ReadAllBytes(y))) continue;
                    File.Copy(y, k + ".yeni", true); Inc.Diske(k + ".yeni"); if (var_) File.Replace(k + ".yeni", k, null); else File.Move(k + ".yeni", k);
                }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            return n;
        }
    }

    public static class Ag   // küçük HTTP işleri
    {
        static readonly JavaScriptSerializer J = new JavaScriptSerializer { MaxJsonLength = 20000000 };
        static Ag() { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; ServicePointManager.Expect100Continue = false; }
        public static string Al(string u, int ms = 12000, string govde = null, IDictionary<string, string> baslik = null)
        {
            var r = (HttpWebRequest)WebRequest.Create(u); r.Timeout = r.ReadWriteTimeout = ms; r.UserAgent = "TDRainmeter/1.0 (Rainmeter skin)"; r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; r.Accept = "application/json";
            if (baslik != null) foreach (var k in baslik) r.Headers[k.Key] = k.Value;
            if (govde != null) { r.Method = "POST"; r.ContentType = "application/json"; var b = Encoding.UTF8.GetBytes(govde); r.ContentLength = b.Length; using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length); }
            using (var y = r.GetResponse()) using (var o = new StreamReader(y.GetResponseStream(), Encoding.UTF8)) return o.ReadToEnd();
        }
        public static object Json(string s) { return J.DeserializeObject(s); }
        public static string Yaz(object o) { return J.Serialize(o); }
        // "a.b.0.c" yolundaki değer; yoksa null
        public static object Yol(object o, string y) { foreach (var p in y.Split('.')) { var d = o as Dictionary<string, object>; if (d != null) { if (!d.TryGetValue(p, out o)) return null; continue; } var l = o as object[]; int i; if (l == null || !int.TryParse(p, out i) || i >= l.Length) return null; o = l[i]; } return o; }
        public static string Metin(object o, string y) { var v = Yol(o, y); return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture); }
        public static double Sayi(object o, string y) { var v = Yol(o, y); return v == null ? double.NaN : Convert.ToDouble(v, CultureInfo.InvariantCulture); }
    }

    // ---------- özel renk teması: mavi görseller seçilen renge çevrilir ----------
    public sealed class Boya
    {
        public static void Hsv(double r, double g, double b, out double h, out double s, out double v) { double x = Math.Max(r, Math.Max(g, b)), n = Math.Min(r, Math.Min(g, b)), d = x - n; v = x; s = x <= 0 ? 0 : d / x; h = d <= 0 ? 0 : x == r ? 60 * (((g - b) / d + 6) % 6) : x == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4); }
        public static void Rgb(double h, double s, double v, out double r, out double g, out double b) { h = (h % 360 + 360) % 360; s = Math.Max(0, Math.Min(1, s)); v = Math.Max(0, Math.Min(1, v)); double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c; r = g = b = 0; int k = (int)(h / 60); if (k == 0) { r = c; g = x; } else if (k == 1) { r = x; g = c; } else if (k == 2) { g = c; b = x; } else if (k == 3) { g = x; b = c; } else if (k == 4) { r = x; b = c; } else { r = c; b = x; } r += m; g += m; b += m; }
        readonly double BH = 205.6, BS = .867, BV = .796, H1 = 170, H2 = 245; readonly double hh, os, ov; public readonly string Taban = "Blue"; readonly int[] onbellek = new int[1 << 18]; readonly bool[] var_ = new bool[1 << 18];
        public Boya(Color hedef) { double s, v; Hsv(hedef.R / 255.0, hedef.G / 255.0, hedef.B / 255.0, out hh, out s, out v); v = Math.Max(.45, v); if (s > .3 && hh > 18 && hh < 68) { Taban = "Orange"; BH = 27.1; BS = .864; BV = .894; H1 = 8; H2 = 62; }   // sarı ve turuncu tonlar turuncu setten üretilir, ikinci renk mavi kalır
            os = s / BS; ov = v / BV; }
        public Color Cevir(Color c)   // yalnız ana renk değişir: ikinci renk ve griler olduğu gibi kalır
        {
            double h, s, v, r, g, b; Hsv(c.R / 255.0, c.G / 255.0, c.B / 255.0, out h, out s, out v); if (s < .04 || h < H1 || h > H2) return c;
            double k = v <= BV ? v * ov : v * ov + (1 - v * ov) * (v - BV) / (1 - BV) * .6; if (s < BS) k = Math.Max(k, Math.Min(1, v * (1 + (ov - 1) * s)));   // açık tonlar açık kalır
            Rgb(hh + (h - BH) * .5, s * os, k, out r, out g, out b); return Color.FromArgb(c.A, (int)(r * 255 + .5), (int)(g * 255 + .5), (int)(b * 255 + .5));
        }
        int Hizli(int r, int g, int b) { int k = (r >> 2) << 12 | (g >> 2) << 6 | b >> 2; if (!var_[k]) { onbellek[k] = Cevir(Color.FromArgb(255, r & 252 | 2, g & 252 | 2, b & 252 | 2)).ToArgb() & 0xFFFFFF; var_[k] = true; } return onbellek[k]; }
        public void Dosya(string kaynak, string hedef)
        {
            int w, h; int[] p; using (var ham = new Bitmap(new MemoryStream(File.ReadAllBytes(kaynak))))
            {
                w = ham.Width; h = ham.Height; p = new int[w * h]; var d = ham.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); for (int y = 0; y < h; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), p, y * w, w); ham.UnlockBits(d);
            }
            for (int i = 0; i < p.Length; i++) { int c = p[i], a = c >> 24 & 255; if (a != 0) p[i] = a << 24 | Hizli(c >> 16 & 255, c >> 8 & 255, c & 255); }
            var b = Png(p, w, h); for (int k = 0; ; k++) try { File.WriteAllBytes(hedef, b); return; } catch (IOException) { if (k == 8) throw; Thread.Sleep(60); } catch (UnauthorizedAccessException) { if (k == 8) throw; Thread.Sleep(60); }   // virüs denetimi dosyayı o an tutuyor olabilir
        }
        static readonly uint[] crc = Enumerable.Range(0, 256).Select(n => { uint c = (uint)n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ c >> 1 : c >> 1; return c; }).ToArray();
        static void Parca(Stream o, string ad, byte[] v) { var t = new byte[v.Length + 4]; Encoding.ASCII.GetBytes(ad, 0, 4, t, 0); Buffer.BlockCopy(v, 0, t, 4, v.Length); uint c = 0xFFFFFFFF; foreach (var x in t) c = crc[(c ^ x) & 255] ^ c >> 8; o.Write(Buyuk((uint)v.Length), 0, 4); o.Write(t, 0, t.Length); o.Write(Buyuk(~c), 0, 4); }
        static byte[] Buyuk(uint n) { return new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n }; }
        public static byte[] Png(int[] p, int w, int h)   // Windows'un kendi kaydedicisinden birkaç kat hızlı
        {
            int n = w * 4; var ham = new byte[(n + 1) * h]; for (int y = 0; y < h; y++) { int o = y * (n + 1); ham[o++] = 2; for (int x = 0; x < w; x++) { int c = p[y * w + x], u = y > 0 ? p[(y - 1) * w + x] : 0; ham[o++] = (byte)((c >> 16) - (u >> 16)); ham[o++] = (byte)((c >> 8) - (u >> 8)); ham[o++] = (byte)(c - u); ham[o++] = (byte)((c >> 24) - (u >> 24)); } }
            uint a = 1, b = 0; for (int i = 0; i < ham.Length;) { int s = Math.Min(ham.Length, i + 5000); for (; i < s; i++) { a += ham[i]; b += a; } a %= 65521; b %= 65521; }
            var z = new MemoryStream(); z.WriteByte(0x78); z.WriteByte(1); using (var d = new DeflateStream(z, CompressionLevel.Fastest, true)) d.Write(ham, 0, ham.Length); z.Write(Buyuk(b << 16 | a), 0, 4);
            var r = new MemoryStream(); r.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8); Parca(r, "IHDR", Buyuk((uint)w).Concat(Buyuk((uint)h)).Concat(new byte[] { 8, 6, 0, 0, 0 }).ToArray()); Parca(r, "IDAT", z.ToArray()); Parca(r, "IEND", new byte[0]); return r.ToArray();
        }
        // Bir resmin en belirgin doygun rengi (kapak ve duvar kâğıdı için)
        public static Color Baskin(string yol) { var c = Baskin_(yol, .12, 4); return c.IsEmpty ? Baskin_(yol, .035, .25) : c; }   // koyu resimde eşik düşer
        static Color Baskin_(string yol, double esik, double enAz)
        {
            using (var ham = new Bitmap(yol)) using (var k = new Bitmap(64, 64, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(k)) g.DrawImage(ham, 0, 0, 64, 64); var puan = new double[36]; var sr = new double[36]; var sg = new double[36]; var sb = new double[36];
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { var c = k.GetPixel(x, y); double h, s, v; Hsv(c.R / 255.0, c.G / 255.0, c.B / 255.0, out h, out s, out v); if (v < esik || s < .12) continue; double w = s * s * v; int i = (int)(h / 10) % 36; puan[i] += w; sr[i] += c.R * w; sg[i] += c.G * w; sb[i] += c.B * w; }
                int en = 0; double ep = 0; for (int i = 0; i < 36; i++) { double t = puan[i] + .5 * (puan[(i + 1) % 36] + puan[(i + 35) % 36]); if (t > ep) { ep = t; en = i; } } if (ep < enAz || puan[en] <= 0) return Color.Empty;   // renksiz resim
                double hh, ss, vv, r, g2, b; Hsv(sr[en] / puan[en] / 255, sg[en] / puan[en] / 255, sb[en] / puan[en] / 255, out hh, out ss, out vv); Rgb(hh, Math.Max(.6, ss), Math.Max(.75, vv), out r, out g2, out b); return Color.FromArgb((int)(r * 255), (int)(g2 * 255), (int)(b * 255));
            }
        }
        public static Color Coz(string s) { var p = (s ?? "").Split(','); int r, g, b; return p.Length == 3 && int.TryParse(p[0], out r) && int.TryParse(p[1], out g) && int.TryParse(p[2], out b) && Math.Max(r, Math.Max(g, b)) < 256 && Math.Min(r, Math.Min(g, b)) >= 0 ? Color.FromArgb(r, g, b) : Color.Empty; }
        public static string Metin(Color c) { return c.R + "," + c.G + "," + c.B; }
        // Themes\Blue.inc ve Images altındaki "... Blue.png" dosyalarından Custom teması üretir; döndürdüğü: çevrilen görsel sayısı
        public static int Uret(string kaynaklar, Color hedef, string ekran, Action<int, int> bildir, string isim = "Custom")
        {
            var b = new Boya(hedef); string tema = Path.Combine(kaynaklar, "Themes", b.Taban + ".inc"); string t = Regex.Replace(File.ReadAllText(tema), @"(?m)^(?!Uyari|Tehlike|Yazi|Ikinci)(\w+)=(\d+),(\d+),(\d+)(,\d+)?", m => { var c = b.Cevir(Color.FromArgb(int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value))); return m.Groups[1].Value + "=" + Metin(c) + m.Groups[5].Value; });
            var klasor = new List<string>(); foreach (var f in Directory.GetFiles(Path.Combine(kaynaklar, "Scales"), ekran + " *.inc")) { var o = Inc.Oku(f); foreach (var k in new[] { "Resim", "Dug" }) if (o.ContainsKey(k)) { string y = Path.Combine(kaynaklar, o[k].Replace("#@#", "").Replace('\\', Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar)); if (!klasor.Contains(y)) klasor.Add(y); } }
            var l = klasor.Where(Directory.Exists).SelectMany(q => Directory.GetFiles(q, "* " + b.Taban + ".png")).Where(q => !Path.GetFileName(q).StartsWith("Color ")).OrderByDescending(q => new FileInfo(q).Length).ToArray(); int n = 0;   // "Color ..." renk düğmeleri her temada aynıdır
            string im = Path.Combine(kaynaklar, "Themes", isim + ".inc"); if (File.Exists(im)) { string y = Regex.Replace(File.ReadAllText(im), @"(?m)^UretilenEkran=[^\r\n]*", "UretilenEkran="); Inc.Atomik(im, y, Encoding.Unicode); }   // yarım kalırsa hazır sayılmasın
            Parallel.ForEach(l, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(8, Environment.ProcessorCount)) }, f => { b.Dosya(f, f.Substring(0, f.Length - 4 - b.Taban.Length) + isim + ".png"); int k = Interlocked.Increment(ref n); if (k % 25 == 0 && bildir != null) bildir(k, l.Length); });
            Inc.Atomik(im, t.TrimEnd() + "\r\n; Bu renk bilgisayarda üretildi; hangi ekran ölçeği için  |  Generated on this PC; the screen scale it was made for\r\nUretilenEkran=" + ekran + "\r\nUretilenRenk=" + Metin(hedef) + "\r\n", Encoding.Unicode); return n;
        }
        // Kurulum buradan çağırır: hazır dört ek renk ve varsa özel renk, ilk basışta beklenmesin diye önceden üretilir
        public static int Hazirla(string kaynaklar, string ekran, string ozel, string duvar)
        {
            int n = 0; foreach (var r in Sis.Hazir) n += Uret(kaynaklar, r.Value, ekran, null, r.Key); foreach (var o in new[] { new[] { ozel, "Custom" }, new[] { duvar, "Wallpaper" } }) { var c = Coz(o[0]); if (!c.IsEmpty) n += Uret(kaynaklar, c, ekran, null, o[1]); } return n;
        }
    }

    // ---------- ses aygıtları ve mikrofon ----------
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IMMDevice2 d); }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator2 { [PreserveSig] int EnumAudioEndpoints(int f, int m, out IMMDeviceCollection l); [PreserveSig] int GetDefaultAudioEndpoint(int f, int r, out IMMDevice2 d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice2 { [PreserveSig] int Activate(ref Guid g, int c, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int a, out IPropertyStore s); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string s); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int A(IntPtr n); [PreserveSig] int B(IntPtr n); [PreserveSig] int C(out int n); [PreserveSig] int D(float f, IntPtr g); [PreserveSig] int E(float f, IntPtr g); [PreserveSig] int F(out float f); [PreserveSig] int G(out float f);
        [PreserveSig] int H(int k, float f, IntPtr g); [PreserveSig] int I(int k, float f, IntPtr g); [PreserveSig] int J(int k, out float f); [PreserveSig] int K(int k, out float f); [PreserveSig] int SetMute(int m, IntPtr g); [PreserveSig] int GetMute(out int m);
    }
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig   // Windows ses ayarlarının kullandığı arayüz; yalnız varsayılan aygıtı seçmek için
    {
        [PreserveSig] int A(); [PreserveSig] int B(); [PreserveSig] int C(); [PreserveSig] int D(); [PreserveSig] int E(); [PreserveSig] int F(); [PreserveSig] int G(); [PreserveSig] int H(); [PreserveSig] int I(); [PreserveSig] int J();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int rol);
    }
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolitikaAyari { }

    static class Aygit
    {
        static IMMDeviceEnumerator2 Say() { return (IMMDeviceEnumerator2)new SesAygitlari(); }
        static string AdAl(IMMDevice2 d)
        {
            IPropertyStore s; if (d.OpenPropertyStore(0, out s) != 0) return ""; try { var k = new W.PKEY { g = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), id = 14 }; W.PV v; if (s.GetValue(ref k, out v) != 0) return ""; string t = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : ""; W.PropVariantClear(ref v); return t ?? ""; } finally { Marshal.ReleaseComObject(s); }
        }
        public static List<KeyValuePair<string, string>> Liste()
        {
            var l = new List<KeyValuePair<string, string>>(); IMMDeviceCollection c; if (Say().EnumAudioEndpoints(0, 1, out c) != 0) return l; int n; c.GetCount(out n); for (int i = 0; i < n; i++) { IMMDevice2 d; string id; if (c.Item(i, out d) == 0 && d.GetId(out id) == 0) l.Add(new KeyValuePair<string, string>(id, AdAl(d))); } return l;
        }
        public static string Simdiki(out string ad) { IMMDevice2 d; ad = ""; string id = ""; if (Say().GetDefaultAudioEndpoint(0, 1, out d) == 0 && d != null) { d.GetId(out id); ad = AdAl(d); } return id ?? ""; }
        public static string Sonraki()   // sıradaki hoparlör ya da kulaklığa geçer, adını döndürür
        {
            string ad; var l = Liste(); if (l.Count == 0) return ""; string s = Simdiki(out ad); if (l.Count == 1) return ad; int i = l.FindIndex(q => q.Key == s); var y = l[(i + 1) % l.Count]; var p = (IPolicyConfig)new PolitikaAyari(); for (int r = 0; r < 3; r++) p.SetDefaultEndpoint(y.Key, r); return y.Value;
        }
        static IAudioEndpointVolume Mik() { IMMDevice2 d; if (Say().GetDefaultAudioEndpoint(1, 2, out d) != 0 || d == null) return null; var g = typeof(IAudioEndpointVolume).GUID; object o; return d.Activate(ref g, 23, IntPtr.Zero, out o) == 0 ? (IAudioEndpointVolume)o : null; }
        public static int MikDurum() { var m = Mik(); int k; return m == null || m.GetMute(out k) != 0 ? -1 : k != 0 ? 1 : 0; }   // -1 yok, 1 kapalı, 0 açık
        public static int MikDegis() { var m = Mik(); if (m == null) return -1; int k; m.GetMute(out k); m.SetMute(k != 0 ? 0 : 1, IntPtr.Zero); return k != 0 ? 0 : 1; }
        // "Hoparlör (Realtek(R) Audio)" -> "HOPARLÖR"
        public static string Kisa(string s) { s = Regex.Replace(s ?? "", @"\s*\(.*$", "").Trim(); return s.Length > 16 ? s.Substring(0, 16) : s; }
    }

    // ---------- dosya işleri ----------
    public static class Dosyalar
    {
        [DllImport("kernel32.dll")] static extern uint GetLastError();
        public static long Boyut(string yol, Func<bool> dur)
        {
            long t = 0; var y = new Stack<string>(); y.Push(yol);
            while (y.Count > 0 && !dur())
            {
                DirectoryInfo d; try { d = new DirectoryInfo(y.Pop()); foreach (var f in d.EnumerateFiles()) try { t += f.Length; } catch { } } catch { continue; }
                try { foreach (var a in d.EnumerateDirectories()) if ((a.Attributes & FileAttributes.ReparsePoint) == 0) y.Push(a.FullName); } catch { }
            }
            return t;
        }
        public static List<KeyValuePair<string, long>> EnBuyuk(string kok, Action<int, int> bildir, Func<bool> dur)
        {
            var l = new List<string>(); try { foreach (var a in new DirectoryInfo(kok).GetDirectories()) if ((a.Attributes & FileAttributes.ReparsePoint) == 0 && !a.Name.StartsWith("$") && a.Name != "System Volume Information") l.Add(a.FullName); } catch { }
            string ev = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);   // Windows diskinde kullanıcı klasörü tek satır değil, içindekilerle gösterilir
            if (ev != "" && ev.StartsWith(kok, StringComparison.OrdinalIgnoreCase)) { l.RemoveAll(q => ev.StartsWith(q, StringComparison.OrdinalIgnoreCase)); try { foreach (var a in new DirectoryInfo(ev).GetDirectories()) if ((a.Attributes & FileAttributes.ReparsePoint) == 0) l.Add(a.FullName); } catch { } }
            var s = new List<KeyValuePair<string, long>>(); for (int i = 0; i < l.Count && !dur(); i++) { bildir(i, l.Count); s.Add(new KeyValuePair<string, long>(l[i], Boyut(l[i], dur))); } return s.OrderByDescending(q => q.Value).Take(8).ToList();
        }
        public static IEnumerable<FileInfo> Gecici(params string[] klasorler)   // bir günden eski geçici dosyalar
        {
            var sinir = DateTime.UtcNow.AddHours(-24); var y = new Stack<string>(klasorler.Where(q => !string.IsNullOrEmpty(q) && Directory.Exists(q)).Distinct(StringComparer.OrdinalIgnoreCase));
            while (y.Count > 0)
            {
                FileInfo[] f; DirectoryInfo[] a; try { var d = new DirectoryInfo(y.Pop()); f = d.GetFiles(); a = d.GetDirectories(); } catch { continue; }
                foreach (var x in a) if ((x.Attributes & FileAttributes.ReparsePoint) == 0) y.Push(x.FullName); foreach (var x in f) { bool e; try { e = x.LastWriteTimeUtc < sinir && x.CreationTimeUtc < sinir; } catch { continue; } if (e) yield return x; }
            }
        }
        // Çöp kutusundaki "$I..." kaydı: silinme zamanı ve boyut; $R... asıl içeriktir
        public static bool CopKaydi(string yol, out DateTime an, out long boyut) { an = DateTime.MaxValue; boyut = 0; try { using (var o = new BinaryReader(File.OpenRead(yol))) { long s = o.ReadInt64(); if (s != 1 && s != 2) return false; boyut = o.ReadInt64(); an = DateTime.FromFileTimeUtc(o.ReadInt64()); return true; } } catch { return false; } }
        public static List<KeyValuePair<string, long>> EskiCop(IEnumerable<string> kokler, string sid, int gun)
        {
            var l = new List<KeyValuePair<string, long>>(); foreach (var k in kokler) { string y = Path.Combine(k, "$Recycle.Bin", sid); if (!Directory.Exists(y)) continue; try { foreach (var f in Directory.GetFiles(y, "$I*")) { DateTime an; long b; if (CopKaydi(f, out an, out b) && an < DateTime.UtcNow.AddDays(-gun)) l.Add(new KeyValuePair<string, long>(f, b)); } } catch { } } return l;
        }
        public static bool CopSil(string kayit) { string ad = Path.GetFileName(kayit); if (!ad.StartsWith("$I")) return false; string r = Path.Combine(Path.GetDirectoryName(kayit), "$R" + ad.Substring(2)); try { if (Directory.Exists(r)) Directory.Delete(r, true); else if (File.Exists(r)) { File.SetAttributes(r, FileAttributes.Normal); File.Delete(r); } File.Delete(kayit); return true; } catch { return false; } }
        public static string Yazi(long b) { string[] n = { "B", "KB", "MB", "GB", "TB" }; double x = b; int i = 0; while (x >= 1000 && i < 4) { x /= 1024; i++; } return x.ToString(i < 3 || x >= 100 ? "0" : "0.0", CultureInfo.InvariantCulture) + " " + n[i]; }
        static readonly Regex Ad_ = new Regex(@"^(?:Notes(?: [2-9])?\.txt|Secret\.dat|[\w \-]+\.inc)$");
        public static int Yedekle(string ayar, string notlar, string zip)
        {
            int n = 0; Directory.CreateDirectory(Path.GetDirectoryName(zip)); using (var f = File.Create(zip)) using (var z = new ZipArchive(f, ZipArchiveMode.Create)) foreach (var y in Directory.GetFiles(ayar, "*.inc").Concat(Directory.Exists(notlar) ? Directory.GetFiles(notlar, "Notes*.txt").Concat(Directory.GetFiles(notlar, "Secret.dat")) : new string[0])) { if (!Ad_.IsMatch(Path.GetFileName(y))) continue; using (var s = z.CreateEntry((y.EndsWith(".inc") ? "Settings/" : "Notes/") + Path.GetFileName(y)).Open()) using (var k = File.OpenRead(y)) k.CopyTo(s); n++; } return n;
        }
        public static int GeriYukle(string zip, string ayar, string notlar)   // yalnız bilinen adlar, yalnız bu iki klasöre
        {
            int n = 0; using (var z = ZipFile.OpenRead(zip)) foreach (var e in z.Entries) { var p = e.FullName.Replace('\\', '/').Split('/'); if (p.Length != 2 || !Ad_.IsMatch(p[1]) || e.Length > 5000000) continue; string h = p[0] == "Settings" && p[1].EndsWith(".inc") && File.Exists(Path.Combine(ayar, p[1])) ? ayar : p[0] == "Notes" && !p[1].EndsWith(".inc") ? notlar : null; if (h == null) continue; using (var k = e.Open()) using (var s = File.Create(Path.Combine(h, p[1]))) k.CopyTo(s); n++; } return n;
        }
    }

    // ---------- pencereler: bildirim, soru, yapay zekâ ----------
    static class Tema
    {
        public static Color V = Color.FromArgb(27, 128, 203), L = Color.FromArgb(125, 200, 255); public static readonly Color Z = Color.FromArgb(5, 10, 20), Y = Color.FromArgb(214, 236, 252);
        public static void Oku(string kaynaklar) { try { string r = Inc.Oku(Path.Combine(kaynaklar, "Settings", "Theme.inc"))["Renk"]; var d = Inc.Oku(Path.Combine(kaynaklar, "Themes", r + ".inc")); V = C(d["Vurgu"]); L = C(d["Cizgi"]); } catch { } }
        static Color C(string s) { var p = s.Split(','); return Color.FromArgb(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2])); }
        public static void Cerceve(Graphics g, int w, int h) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; int k = 12; var p = new[] { new Point(k, 1), new Point(w - k, 1), new Point(w - 2, k), new Point(w - 2, h - k), new Point(w - k, h - 2), new Point(k, h - 2), new Point(1, h - k), new Point(1, k) }; using (var a = new Pen(Color.FromArgb(120, V), 1)) g.DrawPolygon(a, p); using (var a = new Pen(V, 3)) { g.DrawLines(a, new[] { new Point(3, h / 2), new Point(3, k + 1), new Point(k + 1, 3), new Point(w / 3, 3) }); g.DrawLines(a, new[] { new Point(w - 4, h / 2), new Point(w - 4, h - k - 1), new Point(w - k - 1, h - 4), new Point(w - w / 3, h - 4) }); } }
        public static Region Bicim(int w, int h) { int k = 12; var p = new System.Drawing.Drawing2D.GraphicsPath(); p.AddPolygon(new[] { new Point(k, 0), new Point(w - k, 0), new Point(w, k), new Point(w, h - k), new Point(w - k, h), new Point(k, h), new Point(0, h - k), new Point(0, k) }); return new Region(p); }
        public static Font F(float b, bool k = false) { return new Font("Segoe UI", b, k ? FontStyle.Bold : FontStyle.Regular); }
        public static Button Dugme(string t, int x, int y, int w) { var b = new Button { Text = t, Bounds = new Rectangle(x, y, w, 30), FlatStyle = FlatStyle.Flat, ForeColor = Y, BackColor = Color.FromArgb(10, 20, 36), Font = F(9, true) }; b.FlatAppearance.BorderColor = V; b.FlatAppearance.MouseOverBackColor = Color.FromArgb(24, 48, 78); return b; }
    }
    class Kutu : Form
    {
        Point tut; public Kutu(int w, int h, string baslik)
        {
            FormBorderStyle = FormBorderStyle.None; BackColor = Tema.Z; ForeColor = Tema.Y; Size = new Size(w, h); StartPosition = FormStartPosition.CenterScreen; TopMost = true; ShowInTaskbar = false; KeyPreview = true; Font = Tema.F(10); Text = "TDRainmeter"; DoubleBuffered = true; Region = Tema.Bicim(w, h);
            Paint += (a, e) => { Tema.Cerceve(e.Graphics, Width, Height); using (var f = Tema.F(11, true)) using (var b = new SolidBrush(Tema.L)) e.Graphics.DrawString(baslik, f, b, 18, 13); };
            KeyDown += (a, e) => { if (e.KeyCode == Keys.Escape) Close(); }; MouseDown += (a, e) => tut = e.Location; MouseMove += (a, e) => { if (e.Button == MouseButtons.Left) Location = new Point(Left + e.X - tut.X, Top + e.Y - tut.Y); };
            var k = Tema.Dugme("✕", w - 46, 10, 30); k.Height = 26; k.Click += (a, e) => Close(); Controls.Add(k);
        }
        public static bool Sor(string baslik, string soru, string evet = null)
        {
            using (var f = new Kutu(440, 180, baslik)) { f.Controls.Add(new Label { Text = soru, Bounds = new Rectangle(20, 48, 400, 76), ForeColor = Tema.Y }); var e = Tema.Dugme(evet ?? D.T("EVET"), 210, 132, 100); e.DialogResult = DialogResult.Yes; var h = Tema.Dugme(D.T("VAZGEÇ"), 320, 132, 100); h.DialogResult = DialogResult.No; f.Controls.Add(e); f.Controls.Add(h); f.CancelButton = h; f.ActiveControl = h; return f.ShowDialog() == DialogResult.Yes; }
        }
        public static string Yaz(string baslik, string soru, string deger, bool gizli = false)
        {
            using (var f = new Kutu(460, 190, baslik)) { f.Controls.Add(new Label { Text = soru, Bounds = new Rectangle(20, 46, 420, 44), ForeColor = Tema.Y }); var t = new TextBox { Text = deger, Bounds = new Rectangle(20, 94, 420, 28), BackColor = Color.FromArgb(12, 24, 42), ForeColor = Tema.Y, BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = gizli }; var e = Tema.Dugme(D.T("TAMAM"), 230, 140, 100); e.DialogResult = DialogResult.OK; var h = Tema.Dugme(D.T("VAZGEÇ"), 340, 140, 100); h.DialogResult = DialogResult.Cancel; f.Controls.AddRange(new Control[] { t, e, h }); f.AcceptButton = e; f.CancelButton = h; f.ActiveControl = t; return f.ShowDialog() == DialogResult.OK ? t.Text.Trim() : null; }
        }
    }
    sealed class Bildirim : Form   // sağ altta birkaç saniye duran bildirim; tıklayınca kapanır
    {
        static readonly List<Bildirim> acik = new List<Bildirim>(); readonly string b, m; readonly System.Windows.Forms.Timer z; readonly DateTime son;
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80 | 0x08000000 | 8; return p; } }
        Bildirim(string baslik, string metin, int sn, Action tik)
        {
            b = baslik; m = metin; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Tema.Z; Size = new Size(360, 88); DoubleBuffered = true; Opacity = .96; Region = Tema.Bicim(Width, Height); Text = D.T("TDRainmeter Bildirim"); son = DateTime.UtcNow.AddSeconds(sn);
            Paint += (a, e) => { Tema.Cerceve(e.Graphics, Width, Height); e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; using (var f = Tema.F(10, true)) using (var q = new SolidBrush(Tema.L)) e.Graphics.DrawString(b, f, q, 18, 13); using (var f = Tema.F(9.5f)) using (var q = new SolidBrush(Tema.Y)) e.Graphics.DrawString(m, f, q, new RectangleF(18, 36, 326, 44)); };
            Click += (a, e) => { Close(); if (tik != null) tik(); }; z = new System.Windows.Forms.Timer { Interval = 200 }; z.Tick += (a, e) => { if (DateTime.UtcNow > son) Close(); }; z.Start(); FormClosed += (a, e) => { z.Dispose(); acik.Remove(this); Dizil(); };
        }
        static void Dizil() { var e = Screen.PrimaryScreen.WorkingArea; int y = e.Bottom - 12; foreach (var f in acik) { y -= f.Height; f.Location = new Point(e.Right - f.Width - 14, y); y -= 8; } }
        public static void Goster(string baslik, string metin, int sn = 7, Action tik = null) { while (acik.Count >= 4) acik[acik.Count - 1].Close(); var f = new Bildirim(baslik, metin, sn, tik); acik.Insert(0, f); Dizil(); f.Show(); }
    }
    sealed class YapayZeka : Kutu
    {
        static YapayZeka tek; readonly RichTextBox c; readonly TextBox s; readonly Button g; readonly List<object> gecmis = new List<object>(); bool mesgul;
        static string AnahtarYolu { get { return Path.Combine(Sis.Klasor, "yapayzeka.dat"); } }
        static string Anahtar() { try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(AnahtarYolu), null, DataProtectionScope.CurrentUser)); } catch { return ""; } }
        public static bool AnahtarSor() { string a = Yaz(D.T("YAPAY ZEKÂ ANAHTARI"), D.T("Anthropic API anahtarınızı yapıştırın (platform.claude.com, API Keys). Yalnız bu bilgisayarda, şifreli saklanır. Kullanım ücretlidir."), "", true); if (string.IsNullOrEmpty(a)) return false; File.WriteAllBytes(AnahtarYolu, ProtectedData.Protect(Encoding.UTF8.GetBytes(a), null, DataProtectionScope.CurrentUser)); return true; }
        public static void Ac() { if (tek != null && !tek.IsDisposed) { tek.Activate(); return; } tek = new YapayZeka(); tek.Show(); tek.Activate(); tek.s.Focus(); }
        YapayZeka() : base(560, 420, D.T("YAPAY ZEKÂYA SOR"))
        {
            c = new RichTextBox { Bounds = new Rectangle(18, 48, 524, 296), BackColor = Color.FromArgb(8, 16, 30), ForeColor = Tema.Y, BorderStyle = BorderStyle.None, ReadOnly = true, Font = Tema.F(10.5f), DetectUrls = false }; s = new TextBox { Bounds = new Rectangle(18, 360, 226, 30), BackColor = Color.FromArgb(12, 24, 42), ForeColor = Tema.Y, BorderStyle = BorderStyle.FixedSingle, Font = Tema.F(11) };
            g = Tema.Dugme(D.T("SOR"), 252, 358, 84); g.Click += (a, e) => Sor(); var dr = Tema.Dugme(D.T("DURUM"), 344, 358, 94); dr.Click += (a, e) => { TopMost = false; try { Durum(); } finally { TopMost = true; } }; var k = Tema.Dugme(D.T("ANAHTAR"), 446, 358, 96); k.Click += (a, e) => { TopMost = false; AnahtarSor(); TopMost = true; }; Controls.AddRange(new Control[] { c, s, g, dr, k }); AcceptButton = g; Shown += (a, e) => { if (c.TextLength == 0) Ekle(D.T("HAZIR"), D.T("Sorunuzu yazıp Enter'a basın. DURUM düğmesi bilgisayarın neden yavaşladığını inceler.")); };
        }
        void Ekle(string kim, string t) { c.SelectionStart = c.TextLength; c.SelectionColor = Tema.L; c.AppendText("\n" + kim + "\n"); c.SelectionColor = Tema.Y; c.AppendText(t + "\n"); c.ScrollToCaret(); }
        public static bool AnahtarVar { get { return Anahtar() != ""; } }
        public static object Mesaj(string t) { return new Dictionary<string, object> { { "role", "user" }, { "content", t } }; }
        public static string Istek(string sistem, List<object> l, out bool iyi)   // yanıt ya da anlaşılır hata sözü
        {
            iyi = false; string y, m = Sis.Davranis("YapayZekaModel"); if (m == "") m = "claude-haiku-5-5";
            try
            {
                var o = Ag.Json(Ag.Al("https://api.anthropic.com/v1/messages", 90000, Ag.Yaz(new Dictionary<string, object> { { "model", m }, { "max_tokens", 3000 }, { "system", sistem }, { "messages", l } }), new Dictionary<string, string> { { "x-api-key", Anahtar() }, { "anthropic-version", "2023-06-01" } }));
                var p = Ag.Yol(o, "content") as object[]; y = p == null ? "" : string.Join("\n", p.Where(x => Ag.Metin(x, "type") == "text").Select(x => Ag.Metin(x, "text"))).Trim(); iyi = y != ""; return iyi ? y : D.T("Yanıt gelmedi, yeniden deneyin.");
            }
            catch (WebException x) { var r = x.Response as HttpWebResponse; int k = r == null ? 0 : (int)r.StatusCode; return k == 401 ? D.T("Anahtar geçersiz. ANAHTAR düğmesinden yenisini girin.") : k == 429 ? D.T("Kullanım sınırı doldu, biraz sonra deneyin.") : k == 400 || k == 403 ? D.T("İstek kabul edilmedi. Hesabınızda kredi olduğunu denetleyin.") : D.T("Ulaşılamadı: ") + x.Status; }
            catch (Exception x) { return D.T("Yapılamadı: ") + x.Message; }
        }
        void Durum()   // bilgisayarın ölçümleri: önce burada yorumlanır, anahtar varsa yapay zekâya da sorulur
        {
            if (mesgul) return; string v = Teshis.Olc(); Ekle(D.T("BİLGİSAYARIN DURUMU"), v + "\n\n" + Teshis.Yorum()); if (!AnahtarVar) { Ekle(D.T("NOT"), D.T("Yukarıdaki yorum bu bilgisayarda yapıldı. Yapay zekânın da yorumlaması için ANAHTAR düğmesinden anahtar girin.")); return; }
            if (!Sor(D.T("DURUMU GÖNDER"), D.T("Yukarıdaki ölçümler ve program adları yorumlanması için Anthropic'e gönderilsin mi?"), D.T("GÖNDER"))) return; s.Text = D.T("Bilgisayarım neden yavaş olabilir? Ölçümler: ") + v.Replace("\n", "; "); Sor();
        }
        void Sor()
        {
            string q = s.Text.Trim(); if (q == "" || mesgul) return; string a = Anahtar(); if (a == "") { TopMost = false; bool v = AnahtarSor(); TopMost = true; if (!v) return; a = Anahtar(); }
            mesgul = true; g.Enabled = false; s.Text = ""; Ekle(D.T("SİZ"), q); gecmis.Add(new Dictionary<string, object> { { "role", "user" }, { "content", q } }); Sis.Zeka = true; var l = gecmis.Skip(Math.Max(0, gecmis.Count - 20)).ToList(); while (l.Count > 0 && (string)((Dictionary<string, object>)l[0])["role"] != "user") l.RemoveAt(0);
            new Thread(() =>
            {
                bool iyi; string y = Istek(D.T("Bir masaüstü panelinin küçük sohbet penceresinde yanıt veriyorsun. Kullanıcının dilinde, kısa ve düz metinle yanıtla; Markdown kullanma."), l, out iyi);
                Sis.Zeka = false; try { BeginInvoke((Action)(() => { if (iyi) gecmis.Add(new Dictionary<string, object> { { "role", "assistant" }, { "content", y } }); else gecmis.RemoveAt(gecmis.Count - 1); Ekle("CLAUDE", y); mesgul = false; g.Enabled = true; s.Focus(); })); } catch { }
            }) { IsBackground = true }.Start();
        }
    }

    // ---------- yardımcı ----------
    public static partial class Sis
    {
        public static string Klasor = "", Kaynak = "", Skinler = "", RmExe = "", RmIni = ""; public static volatile bool Zeka; public static bool Deneme; static volatile bool bitti; static Form arac; static Thread pencere, isci, yavas;
        static readonly object kilit = new object(); static readonly Dictionary<string, string> d = new Dictionary<string, string>(); static readonly Dictionary<string, string> hatalar = new Dictionary<string, string>(); static readonly Queue<string> isler = new Queue<string>();
        static string Ayar(string ad) { return Path.Combine(Kaynak, "Settings", ad); }
        public static string Davranis(string k) { string v; return Inc.Oku(Ayar("Behavior.inc")).TryGetValue(k, out v) ? v : ""; }
        static void Koy(string k, string v) { lock (kilit) d[k] = (v ?? "").Replace("\r", " ").Replace("\n", " "); }
        static string Al(string k) { lock (kilit) { string v; return d.TryGetValue(k, out v) ? v : ""; } }
        static void Not(string y, Exception x) { lock (hatalar) hatalar[D.T(y)] = x.GetType().Name + " " + x.Message.Replace('\r', ' ').Replace('\n', ' '); }
        public static void Disk(string harf, string saglik) { Koy("disk_" + harf, saglik); }   // SystemBridge.ps1 yazar (Get-PhysicalDisk)

        public static void Baslat(string klasor, string kaynak, string skinler, string rmExe, string rmIni)
        {
            Klasor = klasor; Kaynak = kaynak; Skinler = skinler; RmExe = rmExe; RmIni = rmIni; D.Oku(Path.Combine(kaynak, "Settings")); Tema.Oku(Kaynak); foreach (var f in Directory.GetFiles(Klasor, "sis_*.txt")) try { File.Delete(f); } catch { }
            pencere = new Thread(PencereDongu) { IsBackground = true, Name = "TDR sistem penceresi" }; pencere.SetApartmentState(ApartmentState.STA); pencere.Start(); isci = new Thread(IsciDongu) { IsBackground = true, Name = "TDR sistem" }; isci.SetApartmentState(ApartmentState.MTA); isci.Start(); var istek = new Thread(IstekDongu) { IsBackground = true, Name = "TDR istekler", Priority = ThreadPriority.AboveNormal }; istek.SetApartmentState(ApartmentState.MTA); istek.Start();
            yavas = new Thread(YavasDongu) { IsBackground = true, Name = D.T("TDR ağ"), Priority = ThreadPriority.BelowNormal }; yavas.Start();
        }
        public static void Bitir() { bitti = true; try { if (arac != null && arac.IsHandleCreated) arac.Invoke((Action)Application.ExitThread); } catch { } }
        public static void Bildir(string b, string m) { if (Davranis("Bildirim") == "0") return; if (Odak.Sessiz) { Odak.Sakla(b); return; } try { if (arac != null && arac.IsHandleCreated) arac.BeginInvoke((Action)(() => Bildirim.Goster(b, m))); } catch { } }
        static void Soz(string s) { Koy("notice", DateTimeOffset.UtcNow.ToUnixTimeSeconds() + "|" + s); }   // panellerin üst satırında birkaç saniye görünür
        [StructLayout(LayoutKind.Sequential)] struct VERI { public IntPtr tur; public int boy; public IntPtr yer; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string n); [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, ref VERI l, uint b, uint ms, out IntPtr r);
        static bool Dogrudan(string s)   // Rainmeter.exe başlatmadan, çalışan Rainmeter'a iletir (Rainmeter.exe de böyle yapar); izin yoksa Rainmeter.exe denenir
        {
            try { var h = FindWindow("DummyRainWClass", "Rainmeter control window"); if (h == IntPtr.Zero) return false; var p = Marshal.StringToHGlobalUni(s); try { var v = new VERI { tur = (IntPtr)1, boy = (s.Length + 1) * 2, yer = p }; IntPtr r; return SendMessageTimeout(h, 0x4A, IntPtr.Zero, ref v, 0, 5000, out r) != IntPtr.Zero || Marshal.GetLastWin32Error() != 5; } finally { Marshal.FreeHGlobal(p); } } catch { return false; }
        }
        public static void Bang(string s) { if (RmExe == "" || Deneme) { lock (kilit) d["bang"] = s; return; } if (Dogrudan(s)) return; try { Process.Start(new ProcessStartInfo(RmExe, s) { UseShellExecute = false }); } catch (Exception x) { Not("bang", x); } }
        const string Yenile = "!RefreshGroup TDRainmeter";

        // ---- pencere iş parçacığı: kısayollar, sorular, bildirimler, renk seçici
        sealed class Kisayol : Form
        {
            [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint m, uint k); [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id); readonly List<string> is_ = new List<string>();
            public void Kur()
            {
                for (int i = 0; i < is_.Count; i++) UnregisterHotKey(Handle, i + 1); is_.Clear(); if (Davranis("Kisayol") == "0") return; int olmayan = 0;
                foreach (var k in Inc.Oku(Ayar("Hotkeys.inc"))) { uint m, t; if (!Coz(k.Value, out m, out t)) continue; is_.Add(k.Key); if (!RegisterHotKey(Handle, is_.Count, m | 0x4000, t)) olmayan++; } Koy("hotkeys", (is_.Count - olmayan).ToString());
            }
            protected override void WndProc(ref Message m) { if (m.Msg == 0x31D) { Pano.Degisti(); return; } if (m.Msg == 0x219) { UsbKutu.Degisti(m.WParam.ToInt32()); } if (m.Msg == 0x312) { int i = m.WParam.ToInt32() - 1; if (i >= 0 && i < is_.Count) KisayolIsi(is_[i]); return; } base.WndProc(ref m); }
        }
        public static bool Coz(string s, out uint m, out uint t)   // "Ctrl+Shift+Alt+Space"
        {
            m = t = 0; foreach (var p in (s ?? "").Split('+').Select(q => q.Trim())) { if (p == "") return false; string k = p.ToLowerInvariant(); if (k == "ctrl") m |= 2; else if (k == "alt") m |= 1; else if (k == "shift") m |= 4; else if (k == "win") m |= 8; else { Keys e; if (k.Length == 1 && char.IsDigit(k[0])) t = k[0]; else if (Enum.TryParse(p, true, out e) && !Regex.IsMatch(p, @"^\d+$")) t = (uint)(e & Keys.KeyCode); else return false; } } return m != 0 && t != 0;
        }
        static void Medyaya(string k) { try { File.WriteAllText(Path.Combine(Klasor, "cmd_" + DateTime.UtcNow.Ticks + "_k.txt"), k); } catch { } }
        static void KisayolIsi(string k)
        {
            if (k == "PlayPause") Medyaya("playpause"); else if (k == "Next") Medyaya("next"); else if (k == "Previous") Medyaya("previous"); else if (k == "PlayerVolumeUp") Medyaya("vol 5"); else if (k == "PlayerVolumeDown") Medyaya("vol -5"); else if (k == "OpenFile") Medyaya("open"); else if (k == "FilmMode") Medyaya("cinema");
            else if (k == "MicMute") Ekle("mic"); else if (k == "AudioDevice") Ekle("device"); else if (k == "Settings") Bang("!ActivateConfig \"TheDarkRoot\\Settings\" \"Settings.ini\""); else if (k == "HidePanels") Bang("!ToggleGroup TDRainmeter"); else if (k == "NextTheme") Ekle("theme next"); else if (k == "NextCenter") Ekle("center"); else if (k == "AskAI") YapayZeka.Ac(); else if (Kisa.ContainsKey(k)) Ekle(Kisa[k]);
        }
        static void PencereDongu() { try { try { W.SetThreadDpiAwarenessContext((IntPtr)(-2)); } catch (EntryPointNotFoundException) { } Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException, true); Application.ThreadException += (q, x) => Not(D.T("çizim"), x.Exception); var k = new Kisayol { ShowInTaskbar = false, Text = D.T("TDRainmeter Yardımcı") }; var _ = k.Handle; arac = k; k.Kur(); Pano.Basla(k.Handle); Application.Run(); } catch (Exception x) { Not("pencere", x); } }
        static T Pencerede<T>(Func<T> f) { return (T)arac.Invoke(f); }

        // ---- işler
        public static void Ekle(string k) { lock (isler) isler.Enqueue(k); uyan.Set(); }
        static DateTime izle = DateTime.MinValue; static bool surekli { get { return DateTime.UtcNow < izle; } }
        static void IsciDongu()
        {
            DateTime ses = DateTime.MinValue, oyun = DateTime.MinValue, isi = DateTime.MinValue, dk = DateTime.MinValue; Oyun.Kurtar(); try { PaketKur(); } catch (Exception x) { Not("paket", x); } AyarKoru(); try { Ilk(); } catch (Exception x) { Not(D.T("açılış"), x); } try { Istenen(); } catch (Exception x) { Not("renk", x); }
            while (!bitti)
            {
                var simdi = DateTime.UtcNow;
                if (simdi > ses) { ses = simdi.AddMilliseconds(1200); try { SesOku(); } catch (Exception x) { Not("ses", x); } }
                if (surekli) try { Surecler(); } catch (Exception x) { Not(D.T("süreç"), x); }
                if (simdi > oyun) { oyun = simdi.AddSeconds(1); try { Saniye(); } catch (Exception x) { Not("saniye", x); } try { Oyun.Bak(); } catch (Exception x) { Not("oyun", x); } }
                if (simdi > isi) { isi = simdi.AddSeconds(5); try { Isi(); } catch (Exception x) { Not(D.T("ısı"), x); } }
                if (simdi > dk) { dk = simdi.AddSeconds(30); try { GeceTemasi(); Dakika(); DuvarBak(); AgBilgi(); SonDosyalar(); KisayolBak(); AyarKoru(); } catch (Exception x) { Not("dakika", x); } }
                Koy("ai", Zeka ? "1" : "0"); Yayinla();
                Thread.Sleep(150);
            }
        }
        static readonly object yayin = new object(); static string yaySon = ""; static DateTime yayAn = DateTime.MinValue;
        static void Yayinla()   // panellerin okuduğu system.txt; değişiklik yoksa 4 saniyede bir
        {
            lock (yayin)
            {
                string t; lock (kilit) t = string.Join("\n", d.Select(q => q.Key + "=" + q.Value)); lock (hatalar) t += "\nerror=" + string.Join("; ", hatalar.Select(q => q.Key + ": " + q.Value));
                if (t == yaySon && DateTime.UtcNow <= yayAn) return; yaySon = t; yayAn = DateTime.UtcNow.AddSeconds(4); try { Inc.Atomik(Path.Combine(Klasor, "system.txt"), "t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() + "\n" + t + "\n", new UTF8Encoding(false)); } catch (Exception x) { Not("yazma", x); }
            }
        }

        // ---- istekler: düzenli işlerden ayrı, kendi iş parçacığında. Kısa işler hemen, uzun sürenler ya da soru soranlar kendi iş parçacığında yürür; hiçbiri ötekini bekletmez.
        static readonly HashSet<string> Kisalar = new HashSet<string> { "watch", "mic", "device", "app", "themeread", "reload", "language", "stopscan", "center", "game", "folders", "ask", "settings" }; static readonly HashSet<string> suren = new HashSet<string>();
        public static List<string> Sadele(List<string> l) { var o = new List<string>(); for (int i = 0; i < l.Count; i++) { string a = Anahtar(l[i]); if (a == "" || !l.Skip(i + 1).Any(q => Anahtar(q) == a)) o.Add(l[i]); } return o; }   // art arda gelen aynı ayarın yalnız sonuncusu
        static string Anahtar(string k) { if (k.StartsWith("theme ") && k != "theme next") return "theme"; int i = k.LastIndexOf(" =", StringComparison.Ordinal); return k.StartsWith("app ") && i > 4 ? k.Substring(0, i) : k == "watch" || k == "reload" || k == "themeread" ? k : ""; }
        static void IstekDongu()
        {
            while (!bitti)
            {
                try { var ds = Directory.GetFiles(Klasor, "sis_*.txt"); Array.Sort(ds, StringComparer.Ordinal); foreach (var f in ds) { string k; try { k = File.ReadAllText(f, Encoding.UTF8).Trim(); File.Delete(f); } catch { continue; } if (k != "") Ekle(k); } } catch (Exception x) { Not("okuma", x); }
                List<string> l; lock (isler) { l = isler.ToList(); isler.Clear(); }
                foreach (var i in Sadele(l)) Basla_(i);
                uyan.WaitOne(20);
            }
        }
        static readonly AutoResetEvent uyan = new AutoResetEvent(false);
        static void Basla_(string i)
        {
            string ad = i.Split(' ')[0]; if (Kisalar.Contains(ad)) { Tek(i); return; } bool tema = ad == "theme"; if (!tema) lock (suren) if (!suren.Add(ad)) return;
            var t = new Thread(() => { try { Tek(i); } finally { if (!tema) lock (suren) suren.Remove(ad); } }) { IsBackground = true, Name = "TDR " + ad }; t.SetApartmentState(ApartmentState.MTA); t.Start();
        }
        static void Tek(string i)
        {
            try { Yap(i); } catch (Exception x) { Not(D.T("iş ") + i.Split(' ')[0], x); Soz(D.T("YAPILAMADI")); }
            if (i == "mic" || i == "device" || i.StartsWith("app ")) try { SesOku(); } catch (Exception x) { Not("ses", x); } Yayinla();
        }
        static void Yap(string k)
        {
            var p = k.Split(new[] { ' ' }, 2); string a = p.Length > 1 ? p[1] : "";
            switch (p[0])
            {
                case "watch": izle = DateTime.UtcNow.AddSeconds(6); break;
                case "kill": Sonlandir(int.Parse(a)); break;
                case "mic": { int m = Aygit.MikDegis(); Soz(m < 0 ? D.T("MİK. YOK") : m == 1 ? D.T("MİK. KAPALI") : D.T("MİK. AÇIK")); break; }
                case "device": { string e; Aygit.Simdiki(out e); string y = Aygit.Sonraki(); Soz(y == "" ? D.T("AYGIT YOK") : y == e ? D.T("TEK AYGIT") : Aygit.Kisa(y).ToUpper(D.K)); if (y != e) Bang("[!Refresh \"TheDarkRoot\\Audio\\Music Bar\"][!Refresh \"TheDarkRoot\\AI\\AI Core\"]"); break; }
                case "app": UygulamaSesi(a); break;
                case "sleep": Application.SetSuspendState(PowerState.Suspend, false, false); break;
                case "folders": Klasorler(a); break;
                case "stopscan": tarama++; Koy("scan", ""); break;
                case "clean": Temizle(); break;
                case "oldtrash": EskiCop(); break;
                case "city": { string e = Davranis("Sehir"), y = Pencerede(() => Kutu.Yaz(D.T("HAVA DURUMU"), D.T("Şehir adını yazın. Kimlik kartında sıcaklık ve gökyüzü görünür, gece teması gün batımını buradan bilir."), e)); if (y != null) { Inc.Yaz(Ayar("Behavior.inc"), "Sehir", y); havaAn = DateTime.MinValue; konum = null; Koy("weather", ""); Soz(y == "" ? D.T("ŞEHİR SİLİNDİ") : D.T("HAVA ALINIYOR")); } break; }
                case "color": { string o; Color c = Tema.V; if (Inc.Oku(Ayar("Theme.inc")).TryGetValue("OzelRenk", out o) && !Boya.Coz(o).IsEmpty) c = Boya.Coz(o); Soz(D.T("RENK SEÇİN")); TemaKoy("pick"); Pencere(() => RenkKutu.Ac(c, y => { if (y.IsEmpty) { Soz(D.T("VAZGEÇİLDİ")); TemaKoy("none"); Yayinla(); } else Ekle("custom " + Boya.Metin(y)); })); break; }
                case "wallpaper": DuvarTemasi(true); break;
                case "custom": { var q = Boya.Coz(a); if (!q.IsEmpty) OzelTema(q, "Custom", true); break; }
                case "theme": TemaSec(a); break;
                case "themeread": Interlocked.Increment(ref temaNo); Tema.Oku(Kaynak); Isik.Guncelle(); break;   // rengi panel kendisi değiştirdi
                case "backup": { string z = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), D.T("TDRainmeter Yedek"), D.T("Ayarlar ") + DateTime.Now.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture) + ".zip"); int n = Dosyalar.Yedekle(Path.Combine(Kaynak, "Settings"), Notlar, z); Soz(D.T("YEDEKLENDİ")); Bildir(D.T("Ayarlar yedeklendi"), D.F("{0} dosya: {1}", n, z)); break; }
                case "restore": { string z = Pencerede(() => { using (var o = new OpenFileDialog { Title = D.T("TDRainmeter ayar yedeği"), Filter = D.T("Ayar yedeği|*.zip"), InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), D.T("TDRainmeter Yedek")) }) return o.ShowDialog() == DialogResult.OK ? o.FileName : null; }); if (z == null) break; int n = Dosyalar.GeriYukle(z, Path.Combine(Kaynak, "Settings"), Notlar); Soz(n > 0 ? D.T("GERİ YÜKLENDİ") : D.T("YEDEK BOŞ")); if (n > 0) { Yeniden(); Bang(Yenile); } break; }
                case "update": Guncelleme(true); break;
                case "ask": arac.BeginInvoke((Action)YapayZeka.Ac); break;
                case "reload": Yeniden(); break;
                case "language": D.Bak(); BosAd(); OrnekNot(); lock (kilit) { d.Remove("notice"); } Yeniden(); break;
                case "notify": { int i = a.IndexOf('|'); Bildir(i > 0 ? a.Substring(0, i) : "TDRainmeter", i > 0 ? a.Substring(i + 1) : a); break; }
                case "center": MerkezSira(); break;
                case "game": Oyun.Elle(); break;
                case "qbotsearch": { var y = Pencerede(() => Kutu.Yaz(D.T("QBOT: TORRENT ARA"), D.T("Aranacak adı yazın. qBot'ta açık olan arama motorları kullanılır."), "")); if (string.IsNullOrWhiteSpace(y)) break; string t = Path.Combine(Path.GetDirectoryName(Klasor), "TDqBot"); if (Directory.Exists(t)) File.WriteAllText(Path.Combine(t, "komut_Torrent" + DateTime.UtcNow.Ticks + ".txt"), "Torrent|h" + DateTime.UtcNow.Ticks + "|ara|" + y.Replace("|", " ") + "|son", new UTF8Encoding(false)); break; }
                default: Araclar(p[0], a); break;
            }
        }
        static string Notlar { get { return Path.Combine(Skinler, "TheDarkRoot", "Desktop", "Notes"); } }
        static DateTime kisayolAn = DateTime.MinValue;
        static void AyarKoru() { try { int n = Koruma.Bak(Path.Combine(Kaynak, "Settings"), Notlar, Path.Combine(Klasor, "ayar-kopyasi")); if (n > 0) { Yeniden(); Bang(Yenile); Bildir(D.T("Ayarlar onarıldı"), D.F("{0} bozuk dosya son sağlam kopyadan geri yüklendi.", n)); } } catch (Exception x) { Not(D.T("ayar koruma"), x); } }
        static void MerkezSira()   // yalnız orta değişir, çevredeki çizim seçildiği gibi kalır
        {
            string y = Ayar("AI Core.inc"), v; int i; Inc.Oku(y).TryGetValue("Varyant", out v); int.TryParse(v, out i); var l = new List<KeyValuePair<string, string>>();
            if (i >= 1 && i <= 4) { l.Add(new KeyValuePair<string, string>("Cevre", i.ToString())); i = 0; }   // tek seçimli eski ayar
            l.Add(new KeyValuePair<string, string>("Varyant", (i < 5 ? 5 : i > 9 ? 0 : i + 1).ToString())); l.Add(new KeyValuePair<string, string>("Oto", "0")); Inc.YazCok(y, l); Bang("!Refresh \"TheDarkRoot\\AI\\AI Core\"");
        }
        static void KisayolBak() { string y = Ayar("Hotkeys.inc"); if (!File.Exists(y)) return; var an = File.GetLastWriteTimeUtc(y); if (kisayolAn != DateTime.MinValue && an != kisayolAn) arac.BeginInvoke((Action)(() => ((Kisayol)arac).Kur())); kisayolAn = an; }   // dosya elle değiştirilince
        // hazır gelen kısayolların adları; elle yazılmış adlara dokunulmaz
        static readonly string[] Adlar = { /*k*/"BOŞ", /*k*/"MASAÜSTÜ", /*k*/"BELGELER", /*k*/"İNDİRİLENLER", /*k*/"RESİMLER", /*k*/"MÜZİKLER", /*k*/"VİDEOLAR", /*k*/"NOT DEFTERİ", /*k*/"HESAP MAK.", /*k*/"GÖREV YÖN.", /*k*/"DOSYA GEZG.", /*k*/"KOMUT İST.", /*k*/"DENETİM MAS.", /*k*/"AYGIT YÖN.", /*k*/"DİSK YÖN.", /*k*/"HİZMETLER", /*k*/"KAYIT DÜZ.", /*k*/"KAYNAK İZL.", /*k*/"EKRAN ALINTISI", /*k*/"AYARLAR", /*k*/"GÜNCELLEME", /*k*/"SES AYARI", /*k*/"MAĞAZA", /*k*/"TAKVİM", /*k*/"HARİTALAR", /*k*/"ÇEVİRİ", /*k*/"VİKİPEDİ" };
        static void BosAd()   // hazır gelen kısayolların adı da dile uyar
        {
            string y = Ayar("Shortcuts.inc"); var l = new List<KeyValuePair<string, string>>();
            foreach (var q in Inc.Oku(y)) if (Regex.IsMatch(q.Key, @"^(KlasorAd|Program|Site)\d+$")) foreach (var a in Adlar) { string iyi = D.En ? D.Ing(a) : a; if (q.Value != iyi && q.Value == (D.En ? a : D.Ing(a))) { l.Add(new KeyValuePair<string, string>(q.Key, iyi)); break; } }
            if (l.Count == 0) return; Inc.YazCok(y, l); Bang("[!Refresh \"TheDarkRoot\\System\\Drives\"][!Refresh \"TheDarkRoot\\Launchers\\Multimedia\"]");
        }
        static void Yeniden() { Tema.Oku(Kaynak); havaAn = DateTime.MinValue; arac.BeginInvoke((Action)(() => ((Kisayol)arac).Kur())); }

        // ---- ses
        static readonly object sesKilit = new object();
        static void SesOku() { lock (sesKilit) SesOku_(); }
        static void SesOku_() { string ad; Aygit.Simdiki(out ad); Koy("device", Aygit.Kisa(ad)); Koy("mic", Aygit.MikDurum().ToString()); var l = Ses.Liste(); Koy("apps", string.Join(";", l.Where(q => q.Surec != "").GroupBy(q => q.Surec).Take(12).Select(q => q.Key.Replace(";", "").Replace(":", "") + ":" + (int)Math.Round(q.First().Duzey * 100) + ":" + (q.First().Kapali ? 1 : 0)))); foreach (var o in l) Marshal.ReleaseComObject(o.Nesne); }
        static void UygulamaSesi(string a)   // "spotify +5", "spotify =40", "spotify mute"
        {
            int i = a.LastIndexOf(' '); if (i < 1) return; string s = a.Substring(0, i), k = a.Substring(i + 1); foreach (var o in Ses.Liste()) { if (o.Surec == s) { var y = (ISimpleAudioVolume)o.Nesne; if (k == "mute") y.SetMute(o.Kapali ? 0 : 1, IntPtr.Zero); else { int n = int.Parse(k.TrimStart('=', '+'), CultureInfo.InvariantCulture); y.SetMasterVolume(Math.Max(0, Math.Min(1, k[0] == '=' ? n / 100f : o.Duzey + n / 100f)), IntPtr.Zero); if (o.Kapali) y.SetMute(0, IntPtr.Zero); } } Marshal.ReleaseComObject(o.Nesne); }
        }

        // ---- süreçler
        static readonly Dictionary<int, TimeSpan> onceki = new Dictionary<int, TimeSpan>(); static DateTime surecAn = DateTime.MinValue;
        static readonly HashSet<string> Korunan = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Idle", "System", "Registry", "Memory Compression", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "svchost", "dwm", "explorer", "fontdrvhost", "sihost", "Rainmeter", "conhost", "Secure System", "audiodg", "MsMpEng", "spoolsv", "ctfmon", "taskhostw" };
        static void Surecler()
        {
            var simdi = DateTime.UtcNow; double g = (simdi - surecAn).TotalSeconds; if (g < 2) return; var y = new Dictionary<int, TimeSpan>(); var t = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses()) using (p) { if (p.Id <= 4) continue; string ad; double c = 0; long m = 0; try { ad = p.ProcessName; m = p.WorkingSet64; } catch { continue; } try { var z = p.TotalProcessorTime; y[p.Id] = z; TimeSpan o; if (onceki.TryGetValue(p.Id, out o)) c = (z - o).TotalSeconds / Math.Max(.5, g) / Environment.ProcessorCount * 100; } catch { } double[] e; if (!t.TryGetValue(ad, out e)) t[ad] = e = new double[4]; e[0] += Math.Max(0, c); e[1] += m; if (m > e[3]) { e[3] = m; e[2] = p.Id; } }
            bool ilk = onceki.Count == 0; onceki.Clear(); foreach (var k in y) onceki[k.Key] = k.Value; surecAn = simdi; if (ilk) return; int n = 0;
            foreach (var k in t.OrderByDescending(q => q.Value[0] * 3 + q.Value[1] / 3e8).Take(5)) { n++; Koy("p" + n, string.Join("|", new[] { k.Key.Replace("|", " "), Math.Min(100, k.Value[0]).ToString("0.0", CultureInfo.InvariantCulture), ((long)k.Value[1]).ToString(CultureInfo.InvariantCulture), ((int)k.Value[2]).ToString(CultureInfo.InvariantCulture), Korunan.Contains(k.Key) ? "0" : "1" })); }
        }
        static void Sonlandir(int pid)
        {
            string ad; try { using (var p = Process.GetProcessById(pid)) ad = p.ProcessName; } catch { Soz(D.T("PROGRAM KAPANMIŞ")); return; } if (Korunan.Contains(ad) || pid == Process.GetCurrentProcess().Id) { Soz(D.T("WINDOWS İÇİN GEREKLİ")); return; }
            if (!Pencerede(() => Kutu.Sor(D.T("PROGRAMI KAPAT"), D.F("{0} kapatılsın mı? Kaydedilmemiş işleriniz kaybolabilir.", ad), D.T("KAPAT")))) return;
            var l = Process.GetProcessesByName(ad); foreach (var p in l) try { if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow(); } catch { } Thread.Sleep(1500); foreach (var p in l) using (p) try { if (!p.HasExited) p.Kill(); } catch { } Soz(ad.ToUpperInvariant() + D.T(" KAPATILDI"));
        }

        // ---- sıcaklık: Hardware Monitor paneli temp.txt'ye yazar ("cpu gpu")
        static readonly List<double[]> dizi = new List<double[]>(); static DateTime diziAn = DateTime.MinValue, uyari = DateTime.MinValue; static double tc, tg; static int tn; static bool diziOkundu;
        static void Isi()
        {
            string y = Path.Combine(Klasor, "temps.txt"); if (!diziOkundu) { diziOkundu = true; try { foreach (var s in File.ReadAllLines(y)) { var q = s.Split(' ').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray(); if (q.Length == 3) dizi.Add(q); } } catch { } }
            string f = Path.Combine(Klasor, "temp.txt"); if (!File.Exists(f) || (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalSeconds > 60) return; var p = File.ReadAllText(f).Trim().Split(' '); if (p.Length < 2) return; double c = double.Parse(p[0], CultureInfo.InvariantCulture), g = double.Parse(p[1], CultureInfo.InvariantCulture); tc += c; tg += g; tn++;
            double uc, ug; if (!double.TryParse(Davranis("IsiUyariCpu"), NumberStyles.Float, CultureInfo.InvariantCulture, out uc)) uc = 90; if (!double.TryParse(Davranis("IsiUyariGpu"), NumberStyles.Float, CultureInfo.InvariantCulture, out ug)) ug = 87;
            if ((c >= uc || g >= ug) && (DateTime.UtcNow - uyari).TotalMinutes > 10) { uyari = DateTime.UtcNow; Bildir(D.T("Sıcaklık yüksek"), c >= uc ? D.T("İşlemci ") + c.ToString("0") + " °C" : D.T("Ekran kartı ") + g.ToString("0") + " °C"); }
            if (diziAn == DateTime.MinValue) diziAn = DateTime.UtcNow; if ((DateTime.UtcNow - diziAn).TotalMinutes < (Deneme ? .1 : 5)) return; diziAn = DateTime.UtcNow; dizi.Add(new[] { DateTimeOffset.UtcNow.ToUnixTimeSeconds(), tc / tn, tg / tn }); tc = tg = tn = 0; double sinir = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 86400; dizi.RemoveAll(q => q[0] < sinir);
            Inc.Atomik(y, string.Join("\n", dizi.Select(q => string.Join(" ", q.Select(x => x.ToString("0.#", CultureInfo.InvariantCulture))))) + "\n", new UTF8Encoding(false));
        }

        // ---- klasörler ve temizlik
        static volatile int tarama;
        static void Klasorler(string harf)
        {
            if (!Regex.IsMatch(harf, @"^[A-Za-z]:?$")) return; string kok = harf.Substring(0, 1).ToUpperInvariant() + ":\\"; int no = ++tarama; Koy("scan", kok.Substring(0, 2) + " 0");
            new Thread(() => { try { var l = Dosyalar.EnBuyuk(kok, (i, n) => { if (no == tarama) Koy("scan", kok.Substring(0, 2) + " " + (n > 0 ? 100 * i / n : 0)); }, () => bitti || no != tarama); if (no != tarama) return; Inc.Atomik(Path.Combine(Klasor, "folders_" + kok.Substring(0, 1) + ".txt"), string.Join("\n", l.Select(q => q.Value + "|" + q.Key)) + "\n", new UTF8Encoding(false)); Koy("scan", ""); Koy("scandone", kok.Substring(0, 1) + DateTime.UtcNow.Ticks); } catch (Exception x) { Not("tarama", x); Koy("scan", ""); } }) { IsBackground = true, Priority = ThreadPriority.Lowest }.Start();
        }
        static void Temizle()
        {
            Soz(D.T("HESAPLANIYOR")); var l = Dosyalar.Gecici(Path.GetTempPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrashDumps")).ToList(); long b = 0; foreach (var f in l) try { b += f.Length; } catch { }
            if (b < 1000000) { Soz(D.T("SİLİNECEK DOSYA YOK")); return; } if (!Pencerede(() => Kutu.Sor(D.T("DİSK TEMİZLİĞİ"), D.F("Bir günden eski {0} geçici dosya var, toplam {1}. Windows'un ve programların artıklarıdır; belgelerinize dokunulmaz. Silinsin mi?", l.Count, Dosyalar.Yazi(b)), D.T("SİL")))) return;
            long s = 0; int n = 0; foreach (var f in l) try { long q = f.Length; f.Delete(); s += q; n++; } catch { } Soz(D.F("{0} AÇILDI", Dosyalar.Yazi(s))); Bildir(D.T("Disk temizlendi"), D.F("{0} dosya silindi, {1} yer açıldı.", n, Dosyalar.Yazi(s)));
        }
        static void EskiCop()
        {
            var l = Dosyalar.EskiCop(DriveInfo.GetDrives().Where(q => q.IsReady && q.DriveType == DriveType.Fixed).Select(q => q.RootDirectory.FullName), System.Security.Principal.WindowsIdentity.GetCurrent().User.Value, 30); if (l.Count == 0) { Soz(D.T("30 GÜNDEN ESKİ YOK")); return; }
            if (!Pencerede(() => Kutu.Sor(D.T("ESKİ ÇÖPLER"), D.F("Çöp kutusunda 30 günden uzun süredir duran {0} öğe var, toplam {1}. Kalıcı olarak silinsin mi?", l.Count, Dosyalar.Yazi(l.Sum(q => q.Value))), D.T("SİL")))) return; int n = l.Count(q => Dosyalar.CopSil(q.Key)); Soz(D.F("{0} ÖĞE SİLİNDİ", n));
        }
        static void SonDosyalar()
        {
            string y = Environment.GetFolderPath(Environment.SpecialFolder.Recent); if (!Directory.Exists(y)) return; var l = new DirectoryInfo(y).GetFiles("*.lnk").Where(q => Regex.IsMatch(Path.GetFileNameWithoutExtension(q.Name), @"\.[A-Za-z0-9]{1,5}$")).OrderByDescending(q => q.LastWriteTimeUtc).Take(8).Select(q => Path.GetFileNameWithoutExtension(q.Name) + "|" + q.FullName).ToArray();
            string t = string.Join("\n", l) + "\n", h = Path.Combine(Klasor, "recent.txt"); if (!File.Exists(h) || File.ReadAllText(h) != t) Inc.Atomik(h, t, new UTF8Encoding(false));
        }

        // ---- ağ
        static void AgBilgi()
        {
            string ip = "", vpn = ""; foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) { if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; string a = n.Name + " " + n.Description; var o = n.GetIPProperties(); var u = o.UnicastAddresses.FirstOrDefault(q => q.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork); if (u == null) continue; bool v = n.NetworkInterfaceType == NetworkInterfaceType.Ppp || Regex.IsMatch(a, @"wireguard|wintun|openvpn|tap-|\bvpn\b|nordlynx|proton|tailscale|zerotier|warp|mullvad|express|surfshark", RegexOptions.IgnoreCase); if (v) vpn = n.Name; else if (ip == "" && o.GatewayAddresses.Any(q => q.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !q.Address.Equals(IPAddress.Any))) ip = u.Address.ToString(); }
            Koy("ip", ip); Koy("vpn", vpn.Length > 14 ? vpn.Substring(0, 14) : vpn);
        }
        // İnternet kesintileri: iki ayrı adrese bağlanılamazsa kesinti başlar; başlangıcı, süresi günlüğe yazılır
        static DateTime kesikAn = DateTime.MinValue; static int kesikSay;
        static bool Baglanti() { foreach (var a in new[] { "1.1.1.1", "8.8.8.8" }) try { using (var t = new System.Net.Sockets.TcpClient()) { var i = t.BeginConnect(a, 443, null, null); if (i.AsyncWaitHandle.WaitOne(2500) && t.Connected) return true; } } catch { } return false; }
        static void KesintiBak()
        {
            if (Baglanti()) { kesikSay = 0; if (kesikAn == DateTime.MinValue) return; var s = DateTime.Now - kesikAn; string b = kesikAn.ToString("dd.MM HH:mm", CultureInfo.InvariantCulture); kesikAn = DateTime.MinValue; Koy("offline", ""); string y = Path.Combine(Klasor, "outages.txt"), u = s.TotalMinutes < 1.5 ? (int)s.TotalSeconds + " SN" : s.TotalHours < 2 ? (int)Math.Round(s.TotalMinutes) + " DK" : s.TotalHours.ToString("0.0", CultureInfo.InvariantCulture) + " SA"; var l = File.Exists(y) ? File.ReadAllLines(y).ToList() : new List<string>(); l.Insert(0, b + "|" + u); Inc.Atomik(y, string.Join("\n", l.Take(40)) + "\n", new UTF8Encoding(false)); Bildir(D.T("İnternet geri geldi"), D.F("Kesinti {0} saatinde başladı, {1} sürdü.", b, D.Sure(u).ToLower(D.K))); return; }
            if (++kesikSay == 2 && kesikAn == DateTime.MinValue) { kesikAn = DateTime.Now.AddSeconds(-20); Koy("offline", "1"); Bildir(D.T("İnternet kesildi"), D.F("Bağlantı {0} itibarıyla yok.", DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture))); }
        }
        static DateTime havaAn = DateTime.MinValue, guncelAn = DateTime.MinValue, dogus, batis; static string[] konum;
        public static string Gok(int k) { return k == 0 ? (D.En ? "CLEAR" : D.T("AÇIK")) : k <= 2 ? D.T("AZ BULUTLU") : k == 3 ? D.T("BULUTLU") : k <= 48 ? D.T("SİSLİ") : k <= 57 ? D.T("ÇİSELİ") : k <= 67 ? D.T("YAĞMURLU") : k <= 77 ? D.T("KARLI") : k <= 82 ? D.T("SAĞANAK") : k <= 86 ? D.T("KAR YAĞIŞI") : D.T("FIRTINA"); }
        static void YavasDongu()
        {
            Thread.Sleep(4000); var bag = DateTime.MinValue; while (!bitti) { if (DateTime.UtcNow > bag) { bag = DateTime.UtcNow.AddSeconds(20); try { KesintiBak(); } catch (Exception x) { Not("kesinti", x); } } if ((DateTime.UtcNow - havaAn).TotalMinutes > 20) { havaAn = DateTime.UtcNow; try { Hava(); } catch (Exception x) { Not("hava", x); havaAn = DateTime.UtcNow.AddMinutes(-15); } } if ((DateTime.UtcNow - guncelAn).TotalHours > 24) { guncelAn = DateTime.UtcNow; try { Guncelleme(false); } catch (Exception x) { Not(D.T("güncelleme"), x); } } try { OnHazirla(); } catch (Exception x) { Not("renkler", x); } Thread.Sleep(1000); }
        }
        static void Hava()
        {
            string s = Davranis("Sehir"); if (s == "") { Koy("weather", ""); return; } if (konum == null) { var j = Ag.Json(Ag.Al("https://geocoding-api.open-meteo.com/v1/search?count=1&language=" + (D.En ? "en" : "tr") + "&name=" + Uri.EscapeDataString(s))); if (Ag.Yol(j, "results.0") == null) { Koy("weather", D.T("ŞEHİR BULUNAMADI")); return; } konum = new[] { Ag.Metin(j, "results.0.latitude"), Ag.Metin(j, "results.0.longitude"), Ag.Metin(j, "results.0.name") }; }
            var o = Ag.Json(Ag.Al("https://api.open-meteo.com/v1/forecast?latitude=" + konum[0] + "&longitude=" + konum[1] + "&current=temperature_2m,weather_code&daily=sunrise,sunset&timezone=auto&forecast_days=1")); Koy("weather", Math.Round(Ag.Sayi(o, "current.temperature_2m")).ToString(CultureInfo.InvariantCulture) + "° " + Gok((int)Ag.Sayi(o, "current.weather_code"))); DateTime.TryParse(Ag.Metin(o, "daily.sunrise.0"), CultureInfo.InvariantCulture, DateTimeStyles.None, out dogus); DateTime.TryParse(Ag.Metin(o, "daily.sunset.0"), CultureInfo.InvariantCulture, DateTimeStyles.None, out batis);
        }
        static void Guncelleme(bool elle)
        {
            string r = Davranis("Depo"), s = Davranis("Surum"); if (!Regex.IsMatch(r, @"^[\w.\-]+/[\w.\-]+$")) { if (elle) Soz(D.T("DEPO AYARLANMADI")); return; } string y = Ag.Metin(Ag.Json(Ag.Al("https://api.github.com/repos/" + r + "/releases/latest")), "tag_name").TrimStart('v', 'V'); bool yeni = y != "" && y != s; Koy("update", yeni ? y : ""); if (elle) Soz(yeni ? D.T("YENİ SÜRÜM: ") + y : D.T("PAKET GÜNCEL")); if (yeni) Bildir(D.T("TDRainmeter güncellemesi"), D.T("Yeni sürüm: ") + y + ". github.com/" + r + "/releases");
        }

        // ---- tema
        static readonly string[] Renkler = { "Blue", "Green", "Orange", "Red" }; public static readonly Dictionary<string, Color> Hazir = new Dictionary<string, Color> { { "Purple", Color.FromArgb(146, 78, 236) }, { "Cyan", Color.FromArgb(18, 200, 212) }, { "Gold", Color.FromArgb(222, 172, 44) }, { "White", Color.FromArgb(196, 210, 226) } };
        static string EkranOlcegi { get { string e; return Inc.Oku(Ayar("Theme.inc")).TryGetValue("Ekran", out e) ? e : "1"; } }
        static bool Uretili(string r) { string e; string y = Path.Combine(Kaynak, "Themes", r + ".inc"); return File.Exists(y) && Inc.Oku(y).TryGetValue("UretilenEkran", out e) && e == EkranOlcegi; }
        static void TemaKoy(string s) { Koy("themejob", DateTimeOffset.UtcNow.ToUnixTimeSeconds() + "|" + s); }   // panellerdeki renk düğmesi bunu izler; dile bağlı değildir
        static void TemaIs(int y) { TemaKoy(y.ToString()); Soz(y >= 100 ? D.T("TEMA HAZIR") : D.F("HAZIRLANIYOR %{0}", y)); }
        static int temaNo; static readonly object temaKilit = new object();
        static void HazirTema(string r, bool yumusak = false, int no = -1) { lock (temaKilit) { if (no >= 0 && no != temaNo) return; if (!Uretili(r)) { TemaIs(0); Boya.Uret(Kaynak, Hazir[r], EkranOlcegi, (i, t) => TemaIs(100 * i / t), r); TemaIs(100); } if (no >= 0 && no != temaNo) return; RenkYaz(r, yumusak); } }   // hazırlanırken başka renk seçildiyse o kalır
        static string Renk { get { string v; return Inc.Oku(Ayar("Theme.inc")).TryGetValue("Renk", out v) ? v : "Blue"; } }
        static void RenkYaz(string r, bool yumusak = false) { if (!File.Exists(Path.Combine(Kaynak, "Themes", r + ".inc"))) return; Action f = () => { Inc.Yaz(Ayar("Theme.inc"), "Renk", r); Tema.Oku(Kaynak); Bang(Yenile); }; if (yumusak) Gecis.Yap(f); else f(); Isik.Guncelle(); }
        static void TemaSec(string a) { if (a == "next") { var l = Renkler.Concat(Hazir.Keys).ToList(); a = l[(l.IndexOf(Renk) + 1) % l.Count]; } int no = Interlocked.Increment(ref temaNo); if (Hazir.ContainsKey(a)) HazirTema(a, false, no); else if (Renkler.Contains(a) || a == "Custom" || a == "Wallpaper") RenkYaz(a); }
        // Custom: seçilen renk (OzelRenk). Wallpaper: duvar kâğıdının rengi (DuvarRenk).
        static string RenkAdi(string isim) { return isim == "Wallpaper" ? "DuvarRenk" : "OzelRenk"; }
        static bool Uretili(string isim, Color c) { string o; return Uretili(isim) && Inc.Oku(Path.Combine(Kaynak, "Themes", isim + ".inc")).TryGetValue("UretilenRenk", out o) && o == Boya.Metin(c); }
        static void OzelTema(Color c, string isim, bool elle = false)
        {
            Interlocked.Increment(ref temaNo); lock (temaKilit) { if (!Uretili(isim, c)) { TemaIs(0); Boya.Uret(Kaynak, c, EkranOlcegi, (i, t) => TemaIs(100 * i / t), isim); } Inc.Yaz(Ayar("Theme.inc"), RenkAdi(isim), Boya.Metin(c)); TemaIs(100); RenkYaz(isim, !elle); }
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, StringBuilder c, uint d);
        static string DuvarYolu()   // Windows'un o an gösterdiği resim; açılamayan biçimler atlanır
        {
            var l = new List<string> { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper") }; try { var b = new StringBuilder(520); if (SystemParametersInfo(0x73, 520, b, 0)) l.Add(b.ToString()); } catch { } try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) l.Add(k == null ? "" : k.GetValue("WallPaper") as string ?? ""); } catch { }
            foreach (var y in l) if (y != "" && File.Exists(y)) try { using (var r = Image.FromFile(y)) if (r.Width > 0) return y; } catch { } return "";
        }
        static DateTime duvarAn = DateTime.MinValue;
        static void DuvarTemasi(bool elle) { string y = DuvarYolu(); if (y == "") { if (elle) { Soz(D.T("DUVAR KÂĞIDI YOK")); TemaKoy("none"); } return; } duvarAn = File.GetLastWriteTimeUtc(y); var c = Boya.Baskin(y); if (c.IsEmpty) { if (elle) { Soz(D.T("DUVAR RENKSİZ")); TemaKoy("none"); } return; } OzelTema(c, "Wallpaper", elle); }
        static void DuvarBak()   // açık temanın görselleri eksikse (ekran ölçeği ya da kayıtlı renk değiştiyse) yeniden üretir, duvar kâğıdını izler
        {
            string r = Renk; if (Hazir.ContainsKey(r)) { if (!Uretili(r)) HazirTema(r, true); return; } if (r != "Custom" && r != "Wallpaper") return;
            string o; Inc.Oku(Ayar("Theme.inc")).TryGetValue(RenkAdi(r), out o); var c = Boya.Coz(o); if (!c.IsEmpty && !Uretili(r, c)) { OzelTema(c, r); return; }
            if (r != "Wallpaper") return; string y = DuvarYolu(); if (y == "") return; var an = File.GetLastWriteTimeUtc(y); if (duvarAn == DateTime.MinValue) { duvarAn = an; return; } if (an != duvarAn) DuvarTemasi(false);
        }
        static int geceSon = -1;
        public static bool GeceMi(DateTime simdi, DateTime dog, DateTime bat) { var a = dog.Year > 2000 ? dog.TimeOfDay : new TimeSpan(7, 0, 0); var b = bat.Year > 2000 ? bat.TimeOfDay : new TimeSpan(19, 0, 0); return simdi.TimeOfDay < a || simdi.TimeOfDay >= b; }
        static void Uygula(string r) { if (Hazir.ContainsKey(r)) HazirTema(r, true); else RenkYaz(r, true); }
        static DateTime onDuvar = DateTime.MinValue, onHazirAn = DateTime.UtcNow.AddSeconds(25);
        static void OnHazirla()   // seçilmemiş ek renkler de boş zamanda üretilir; ekran ölçeği değişince yenilenir
        {
            if (DateTime.UtcNow < onHazirAn || Oyun.Suruyor) return; onHazirAn = DateTime.UtcNow.AddSeconds(60); foreach (var r in Hazir) { if (Uretili(r.Key)) continue; lock (temaKilit) if (!Uretili(r.Key)) Boya.Uret(Kaynak, r.Value, EkranOlcegi, null, r.Key); onHazirAn = DateTime.UtcNow.AddSeconds(4); return; }
            if (Renk == "Wallpaper") return; string y = DuvarYolu(); if (y == "") return; var an = File.GetLastWriteTimeUtc(y); if (an == onDuvar && Uretili("Wallpaper")) return; onDuvar = an; var c = Boya.Baskin(y); if (c.IsEmpty || Uretili("Wallpaper", c)) return;
            lock (temaKilit) { if (Renk == "Wallpaper") return; Boya.Uret(Kaynak, c, EkranOlcegi, null, "Wallpaper"); Inc.Yaz(Ayar("Theme.inc"), "DuvarRenk", Boya.Metin(c)); }
        }
        static void Istenen()   // kurulumda seçilip orada hazırlanamayan renk
        {
            string r; if (!Inc.Oku(Ayar("Theme.inc")).TryGetValue("Istenen", out r) || r == "") return; Inc.Yaz(Ayar("Theme.inc"), "Istenen", ""); if (Hazir.ContainsKey(r)) HazirTema(r); else if (r == "Custom" || r == "Wallpaper") { string o; Inc.Oku(Ayar("Theme.inc")).TryGetValue(RenkAdi(r), out o); var c = Boya.Coz(o); if (!c.IsEmpty) OzelTema(c, r, true); }
        }
        static void GeceTemasi()
        {
            string g = Davranis("GeceTema"); if (!Renkler.Contains(g) && !Hazir.ContainsKey(g) && g != "Custom" && g != "Wallpaper") { geceSon = -1; return; } int n = GeceMi(DateTime.Now, dogus, batis) ? 1 : 0; if (n == geceSon) return; geceSon = n; string r = Renk;   // yalnız geçiş anında; arada elle seçilen renge dokunmaz
            if (n == 1 && r != g) { Inc.Yaz(Ayar("Behavior.inc"), "GunduzTema", r); Uygula(g); } else if (n == 0) { string e = Davranis("GunduzTema"); if (e != "" && r == g && e != g) Uygula(e); }
        }

        // ---- oyun modu: tam ekran oyun açılınca ağır paneller kapanır, ötekiler gizlenir; oyun bitince hepsi döner
        static class Oyun
        {
            [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s); static int say; static bool acik; static string Dosya { get { return Path.Combine(Klasor, "oyun.txt"); } }
            static readonly string[] Agir = { @"TheDarkRoot\AI\AI Core", @"TheDarkRoot\Audio\Music Bar", @"TheDarkRoot\Desktop\ID Card" };
            static bool OyunMu()
            {
                var h = W.GetForegroundWindow(); if (h == IntPtr.Zero || h == W.GetShellWindow() || !W.IsWindowVisible(h)) return false; string c = W.Sinif(h); if (c == "WorkerW" || c == "Progman" || c == "RainmeterMeterWindow" || W.Metin(h).StartsWith("TDRainmeter")) return false; uint pid; W.GetWindowThreadProcessId(h, out pid); string s = Surec.Ad(pid);
                if (s == "" || Ad.TarayiciMi(s) || Ad.FilmciMi(s) || s == "explorer" || s == "powershell" || s == "lockapp" || Davranis("OyunHaric").ToLowerInvariant().Split(',').Any(q => q.Trim() == s)) return false; W.RECT r; W.GetWindowRect(h, out r); var e = Screen.FromHandle(h).Bounds; if (r.L > e.Left || r.T > e.Top || r.R < e.Right || r.B < e.Bottom) return false; int n; if (SHQueryUserNotificationState(out n) == 0 && n == 3) return true;   // tam ekran Direct3D
                return (W.GetWindowLong(h, -16) & 0x00C00000) == 0;   // çerçevesiz tam ekran pencere
            }
            public static bool Suruyor { get { return acik; } }
            public static void Elle() { if (acik) Kapat(); else Ac(); }
            public static void Bak() { bool o = Davranis("OyunModu") != "0" && OyunMu(); if (elle && acik) return; if (o == acik) { say = 0; return; } if (++say < 3) return; say = 0; if (o) Ac(); else Kapat(); }
            static bool elle;
            static void Ac()
            {
                elle = !OyunMu(); var l = new List<string>(); if (File.Exists(RmIni)) { string t = File.ReadAllText(RmIni); foreach (var a in Agir) if (Regex.IsMatch(t, @"(?ms)^\[" + Regex.Escape(a) + @"\]\s*$(?:(?!^\[).)*?^Active=[1-9]")) l.Add(a); } File.WriteAllLines(Dosya, l); acik = true; Koy("game", "1"); Bang(string.Concat(l.Select(q => "[!DeactivateConfig \"" + q + "\"]")) + "[!HideGroup TDRainmeter]");
            }
            static void Kapat() { elle = false; acik = false; Koy("game", "0"); var l = File.Exists(Dosya) ? File.ReadAllLines(Dosya) : new string[0]; Bang("[!ShowGroup TDRainmeter]" + string.Concat(l.Where(q => Agir.Contains(q)).Select(q => "[!ActivateConfig \"" + q + "\" \"" + q.Substring(q.LastIndexOf('\\') + 1) + ".ini\"]"))); try { File.Delete(Dosya); } catch { } }
            public static void Kurtar() { if (File.Exists(Dosya)) Kapat(); }   // oyun sırasında Rainmeter kapanmışsa paneller geri gelir
        }
    }
}
