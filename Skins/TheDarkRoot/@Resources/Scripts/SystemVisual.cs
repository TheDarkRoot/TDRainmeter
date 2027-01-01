// TDRainmeter görsel işler: yumuşak tema geçişi, açılış sahnesi, ekran koruyucu, OpenRGB ile ışık uyumu
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace TDR
{
    class Ust : Form   // odağı ve tıklamayı almayan üst pencere
    {
        readonly bool gecir; public Ust(Rectangle r, bool tikGecir) { gecir = tikGecir; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Bounds = r; TopMost = true; DoubleBuffered = true; BackColor = Color.Black; Text = "TDRainmeter"; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80 | 0x08000000 | 8 | (gecir ? 0x80020 : 0); return p; } }
    }

    // ---------- tema değişirken eski görüntü yeninin üstünde erir ----------
    static class Gecis
    {
        static bool suruyor;
        public static void Yap(Action degisim)
        {
            if (suruyor || Sis.Davranis("Animasyon") == "0" || Sis.TamEkranVar() || !Sis.PencereHazir) { degisim(); return; } suruyor = true;
            try { Sis.PencereIs(() => Baslat()); } catch { } try { degisim(); } finally { try { Sis.PencereIs(() => Erit()); } catch { suruyor = false; } }
        }
        static readonly List<Ust> acik = new List<Ust>();
        static void Baslat()
        {
            foreach (var e in Screen.AllScreens) { var b = new Bitmap(e.Bounds.Width, e.Bounds.Height, PixelFormat.Format32bppRgb); try { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(e.Bounds.Location, Point.Empty, e.Bounds.Size); } catch { b.Dispose(); continue; } var u = new Ust(e.Bounds, true) { Opacity = 1, BackgroundImage = b, BackgroundImageLayout = ImageLayout.None }; u.FormClosed += (x, y) => b.Dispose(); u.Show(); u.Update(); acik.Add(u); }
        }
        static void Erit()
        {
            var bas = DateTime.UtcNow.AddMilliseconds(500); var z = new System.Windows.Forms.Timer { Interval = 25 }; z.Tick += (a, e) => { double t = (DateTime.UtcNow - bas).TotalMilliseconds / 400; if (t < 0) return; if (t >= 1) { z.Stop(); z.Dispose(); foreach (var u in acik) u.Close(); acik.Clear(); suruyor = false; return; } foreach (var u in acik) u.Opacity = (1 - t) * (1 - t); }; z.Start();
        }
    }

    // ---------- "sistem başlatılıyor" ----------
    sealed class Acilis : Ust
    {
        readonly List<string[]> l; readonly DateTime bas = DateTime.UtcNow; readonly System.Windows.Forms.Timer z; const int ADIM = 330;
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        public static bool Gerekli(string klasor)   // Windows her açıldığında bir kez
        {
            string y = Path.Combine(klasor, "acilis.txt"), k = DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64()).ToString("yyyyMMddHH", CultureInfo.InvariantCulture); long once = DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64()).Ticks / TimeSpan.TicksPerMinute, e; bool v = File.Exists(y) && long.TryParse(File.ReadAllText(y).Trim(), out e) && Math.Abs(e - once) <= 3; if (!v) File.WriteAllText(y, once.ToString(CultureInfo.InvariantCulture)); return !v;
        }
        public static void Goster(List<string[]> l) { new Acilis(l).Show(); }
        Acilis(List<string[]> l) : base(Yer(l.Count), true)
        {
            this.l = l; BackColor = Tema.Z; Opacity = 0; Region = Tema.Bicim(Width, Height); z = new System.Windows.Forms.Timer { Interval = 40 }; z.Tick += (a, e) => { double t = (DateTime.UtcNow - bas).TotalMilliseconds, son = l.Count * ADIM + 1500; Opacity = t < 250 ? t / 250 * .95 : t > son ? Math.Max(0, .95 * (1 - (t - son) / 450)) : .95; if (t > son + 460) { z.Stop(); Close(); return; } Invalidate(); }; z.Start(); FormClosed += (a, e) => z.Dispose();
        }
        static Rectangle Yer(int n) { var e = Screen.PrimaryScreen.Bounds; int w = 620, h = 118 + n * 24; return new Rectangle(e.X + (e.Width - w) / 2, e.Y + (e.Height - h) / 2, w, h); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Tema.Cerceve(g, Width, Height); g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit; double t = (DateTime.UtcNow - bas).TotalMilliseconds - 250; int top = l.Count * ADIM; double p = Math.Max(0, Math.Min(1, t / top));
            using (var b = Tema.F(13, true)) using (var f = new Font("Consolas", 11)) using (var c = new SolidBrush(Tema.L)) using (var v = new SolidBrush(Tema.V)) using (var y = new SolidBrush(Tema.Y))
            {
                g.DrawString(D.T("SİSTEM BAŞLATILIYOR"), b, c, 22, 16); string yz = D.En ? (int)(p * 100) + "%" : "%" + (int)(p * 100); g.DrawString(yz, b, y, Width - 24 - g.MeasureString(yz, b).Width, 16);
                for (int i = 0; i < l.Count; i++) { double q = t - i * ADIM; if (q < 0) break; string s = "> " + l[i][0]; int n = Math.Min(s.Length, (int)(q / 9)); g.DrawString(s.Substring(0, n), f, y, 22, 54 + i * 24); if (q > ADIM * .75) { string o = l[i][1]; g.DrawString(o, f, c, Width - 26 - g.MeasureString(o, f).Width, 54 + i * 24); } }
                var k = new Rectangle(24, Height - 40, Width - 48, 8); using (var a = new Pen(Color.FromArgb(120, Tema.V))) g.DrawRectangle(a, k); int adet = (int)((k.Width - 4) / 8 * p); for (int i = 0; i < adet; i++) g.FillRectangle(i % 2 == 0 ? c : v, k.X + 2 + i * 8, k.Y + 2, 6, 5);
            }
        }
    }

    // ---------- ekran koruyucu ----------
    sealed class Koruyucu : Form
    {
        [StructLayout(LayoutKind.Sequential)] struct LI { public uint n, t; } [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LI l); [DllImport("kernel32.dll")] static extern uint GetTickCount();
        public static double Bosta() { var l = new LI { n = 8 }; return GetLastInputInfo(ref l) ? unchecked(GetTickCount() - l.t) / 1000.0 : 0; }
        static readonly List<Koruyucu> acik = new List<Koruyucu>(); public static bool Acik { get { return acik.Count > 0; } }
        readonly bool ana; readonly System.Windows.Forms.Timer z; readonly DateTime bas = DateTime.UtcNow; readonly Image[] r = new Image[3]; Image kurt; readonly PrivateFontCollection pf = new PrivateFontCollection(); readonly float o; float parla; Image kurt2; PointF kay; static Func<string> calan;
        public static void Goster(string kaynak, string renk, Func<string> parca) { if (acik.Count > 0) return; calan = parca; foreach (var e in Screen.AllScreens) { var k = new Koruyucu(e, kaynak, renk); acik.Add(k); k.Show(); } Cursor.Hide(); foreach (var k in acik) if (k.ana) k.Activate(); }
        public static void Kapat() { if (acik.Count == 0) return; foreach (var k in acik.ToArray()) k.Close(); acik.Clear(); Cursor.Show(); }
        Koruyucu(Screen e, string kaynak, string renk)
        {
            ana = e.Primary; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Bounds = e.Bounds; TopMost = true; BackColor = Color.FromArgb(2, 4, 9); DoubleBuffered = true; Text = D.T("TDRainmeter Koruyucu"); KeyPreview = true; o = Math.Max(.6f, e.Bounds.Height / 1440f); Opacity = 0;
            if (ana) { string s = o > 1.6f ? "3" : "2"; Func<string, Image> al = ad => { foreach (var x in new[] { renk, "Blue" }) { string y = Path.Combine(kaynak, "Images", s, ad + " " + x + ".png"); if (File.Exists(y)) try { using (var ham = Image.FromStream(new MemoryStream(File.ReadAllBytes(y)))) return new Bitmap(ham); } catch { } } return null; }; for (int i = 0; i < 3; i++) r[i] = Kucult(al("AI Core Rotor " + (i + 1)), (new[] { 640, 534, 564 })[i] * o); kurt = Kucult(al("AI Core Wolf"), 336 * o); kurt2 = Kucult(al("AI Core Wolf Glow"), 336 * o); try { pf.AddFontFile(Path.Combine(kaynak, "Fonts", "DS-DIGIB.TTF")); } catch { } }
            z = new System.Windows.Forms.Timer { Interval = ana ? 50 : 500 }; z.Tick += (a, q) => { double t = (DateTime.UtcNow - bas).TotalSeconds; if (Opacity < 1) Opacity = Math.Min(1, t / 1.2); if (t > 1 && Bosta() < .6) { Kapat(); return; } if (ana) { kay = new PointF((float)Math.Sin(t / 47) * 90 * o, (float)Math.Cos(t / 61) * 46 * o); parla = (float)Math.Max(0, Math.Sin(Math.PI * (t % 40 - 36) / 4) * (t % 40 >= 36 ? 1 : 0)); Invalidate(Alan()); } }; z.Start();
            KeyDown += (a, q) => Kapat(); MouseDown += (a, q) => Kapat(); FormClosed += (a, q) => { z.Dispose(); foreach (var i in r) if (i != null) i.Dispose(); if (kurt != null) kurt.Dispose(); if (kurt2 != null) kurt2.Dispose(); pf.Dispose(); };
        }
        Font SaatYazi() { try { var f = pf.Families.Length > 0 ? pf.Families[0] : null; if (f != null) return new Font(f, 120 * o, f.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); } catch (ArgumentException) { } return new Font("Segoe UI", 110 * o, FontStyle.Bold, GraphicsUnit.Pixel); }
        static Image Kucult(Image k, float b) { if (k == null) return null; var y = new Bitmap((int)b, (int)b, PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(y)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(k, 0, 0, b, b); } k.Dispose(); return y; }
        Rectangle Alan() { int w = (int)(1000 * o), h = (int)(1130 * o); return new Rectangle((Width - w) / 2, (Height - h) / 2, w, h); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (!ana) return; var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.Bilinear; float x = Width / 2f + kay.X, y = Height / 2f - 130 * o + kay.Y; double t = (DateTime.UtcNow - bas).TotalSeconds; float[] hiz = { 7, -11, 4 };
            for (int i = 0; i < 3; i++) if (r[i] != null) { var d = g.Save(); g.TranslateTransform(x, y); g.RotateTransform((float)(t * hiz[i] % 360)); g.DrawImage(r[i], -r[i].Width / 2f, -r[i].Height / 2f, r[i].Width, r[i].Height); g.Restore(d); } if (kurt != null) g.DrawImage(kurt, x - kurt.Width / 2f, y - kurt.Height / 2f, kurt.Width, kurt.Height);
            if (parla > .02f && kurt2 != null) using (var ia = new ImageAttributes()) { ia.SetColorMatrix(new ColorMatrix { Matrix33 = parla }); var k = new[] { new PointF(x - kurt2.Width / 2f, y - kurt2.Height / 2f), new PointF(x + kurt2.Width / 2f, y - kurt2.Height / 2f), new PointF(x - kurt2.Width / 2f, y + kurt2.Height / 2f) }; g.DrawImage(kurt2, k, new RectangleF(0, 0, kurt2.Width, kurt2.Height), GraphicsUnit.Pixel, ia); }   // yalnız gözleri parlar, başı oynamaz
            var tr = D.K; var orta = new StringFormat { Alignment = StringAlignment.Center }; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; using (var saat = SaatYazi()) using (var gun = new Font("Segoe UI", 30 * o, FontStyle.Regular, GraphicsUnit.Pixel)) using (var kucuk = new Font("Segoe UI", 22 * o, FontStyle.Regular, GraphicsUnit.Pixel)) using (var l = new SolidBrush(Tema.L)) using (var a = new SolidBrush(Tema.Y)) using (var v = new SolidBrush(Tema.V))
            { float s = y + 350 * o; string z = DateTime.Now.ToString("HH:mm"); try { g.DrawString(z, saat, l, x, s, orta); } catch (ArgumentException) { using (var y2 = new Font("Segoe UI", 110 * o, FontStyle.Bold, GraphicsUnit.Pixel)) g.DrawString(z, y2, l, x, s, orta); } g.DrawString(DateTime.Now.ToString(D.En ? "dddd, MMMM d" : "d MMMM dddd", tr), gun, a, x, s + 132 * o, orta); string c = calan == null ? "" : calan(); if (c != "") g.DrawString(c.Length > 70 ? c.Substring(0, 70) + "..." : c, kucuk, v, x, s + 182 * o, orta); }
        }
    }

    // ---------- OpenRGB: klavye, fare ve kasa ışıkları tema renginde (127.0.0.1:6742, OpenRGB'de SDK Server açık olmalı) ----------
    public static class Isik
    {
        static readonly object k = new object();
        static void Yolla(Stream s, uint aygit, uint is_, byte[] v) { using (var m = new MemoryStream()) using (var w = new BinaryWriter(m)) { w.Write(Encoding.ASCII.GetBytes("ORGB")); w.Write(aygit); w.Write(is_); w.Write((uint)v.Length); w.Write(v); w.Flush(); var b = m.ToArray(); s.Write(b, 0, b.Length); } }
        static byte[] Tam(Stream s, int n) { var b = new byte[n]; int i = 0; while (i < n) { int q = s.Read(b, i, n - i); if (q <= 0) throw new IOException(D.T("bağlantı kapandı")); i += q; } return b; }
        static byte[] Bekle(Stream s, uint is_) { while (true) { var h = Tam(s, 16); if (h[0] != 'O' || h[3] != 'B') throw new IOException(D.T("OpenRGB yanıtı değil")); uint t = BitConverter.ToUInt32(h, 8); int n = (int)BitConverter.ToUInt32(h, 12); if (n < 0 || n > 8000000) throw new IOException(D.T("yanıt çok büyük")); var v = Tam(s, n); if (t == is_) return v; } }
        static string Dizi(BinaryReader r) { int n = r.ReadUInt16(); return Encoding.UTF8.GetString(r.ReadBytes(n)).TrimEnd('\0'); }
        public static int LedSay(byte[] v, out string ad)   // protokol sürüm 0 yanıtı
        {
            using (var r = new BinaryReader(new MemoryStream(v))) { r.ReadUInt32(); r.ReadInt32(); ad = Dizi(r); for (int i = 0; i < 4; i++) Dizi(r); int m = r.ReadUInt16(); r.ReadInt32(); for (int i = 0; i < m; i++) { Dizi(r); r.ReadBytes(36); int c = r.ReadUInt16(); r.ReadBytes(4 * c); } int z = r.ReadUInt16(); for (int i = 0; i < z; i++) { Dizi(r); r.ReadBytes(16); int x = r.ReadUInt16(); r.ReadBytes(x); } return r.ReadUInt16(); }
        }
        public static int Boya(Color c, string adres = "127.0.0.1", int kapi = 6742)   // boyanan aygıt sayısı
        {
            using (var t = new TcpClient()) { var i = t.BeginConnect(adres, kapi, null, null); if (!i.AsyncWaitHandle.WaitOne(1500) || !t.Connected) throw new IOException(D.T("OpenRGB sunucusu kapalı")); t.EndConnect(i); t.ReceiveTimeout = t.SendTimeout = 4000; var s = t.GetStream(); Yolla(s, 0, 50, Encoding.ASCII.GetBytes("TDRainmeter\0")); Yolla(s, 0, 0, new byte[0]); int n = (int)BitConverter.ToUInt32(Bekle(s, 0), 0), y = 0;
                for (uint a = 0; a < n; a++) { Yolla(s, a, 1, new byte[0]); string ad; int led = LedSay(Bekle(s, 1), out ad); if (led < 1) continue; using (var m = new MemoryStream()) using (var w = new BinaryWriter(m)) { w.Write((uint)(6 + 4 * led)); w.Write((ushort)led); for (int q = 0; q < led; q++) { w.Write(c.R); w.Write(c.G); w.Write(c.B); w.Write((byte)0); } w.Flush(); Yolla(s, a, 1100, new byte[0]); Yolla(s, a, 1050, m.ToArray()); y++; } } s.Flush(); Thread.Sleep(150); return y; }
        }
        public static Color Isima(Color c) { double h, s, v, r, g, b; TDR.Boya.Hsv(c.R / 255.0, c.G / 255.0, c.B / 255.0, out h, out s, out v); TDR.Boya.Rgb(h, s < .3 ? s * .5 : Math.Min(1, s * 1.15), 1, out r, out g, out b); return Color.FromArgb((int)(r * 255), (int)(g * 255), (int)(b * 255)); }   // ışıkta soluk durmasın diye tam parlak
        public static void Guncelle(bool elle = false)
        {
            if (Sis.Davranis("IsikUyumu") != "1") return; var c = Isima(Tema.V); new Thread(() => { lock (k) try { int n = Boya(c); if (elle) Sis.Soyle(n > 0 ? D.F("{0} AYGIT BOYANDI", n) : D.T("IŞIKLI AYGIT YOK")); } catch (Exception x) { Sis.NotAl(D.T("ışık"), x); if (elle) { Sis.Soyle(D.T("OPENRGB KAPALI")); Sis.Bildir(D.T("Işıklar değişmedi"), D.T("OpenRGB'yi açın, SDK Server sekmesinden sunucuyu başlatın.")); } } }) { IsBackground = true }.Start();
        }
    }
}
