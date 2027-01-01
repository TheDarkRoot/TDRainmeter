// TDRainmeter araç pencereleri: sorun raporu, onarma, adlı düzenler, kısayol ekleme (sürükle bırak)
//  açılış programları, USB, ağ kullanımı, kopya dosyalar, disk tahmini, klasör yedeği, haftalık rapor
// Hiçbir araç sormadan silmez. Kopya dosyalar çöp kutusuna gider, açılış programları silinmez yalnız kapatılır.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TDR
{
    // ---------- ortak: tema renginde liste penceresi ----------
    class ListeKutu : Kutu
    {
        public readonly ListView L; protected readonly Label Alt; int dx; readonly List<Label> bas = new List<Label>(); [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string a, string b);
        protected void Baslar()   // sütun adları: Windows'un beyaz başlık çubuğu yerine; sütunlar kaydırma çubuğuna yer bırakır
        {
            foreach (var l in bas) Controls.Remove(l); bas.Clear(); int x = L.Left + 2, top = 0; foreach (ColumnHeader c in L.Columns) top += c.Width; int fazla = L.Width - 20 - top; if (L.Columns.Count > 0 && fazla != 0) L.Columns[L.Columns.Count - 1].Width += fazla; foreach (ColumnHeader c in L.Columns) { var l = new Label { Text = c.Text, Bounds = new Rectangle(x + (L.CheckBoxes && x == L.Left + 2 ? 20 : 0), L.Top - 20, Math.Max(10, c.Width - 4), 18), ForeColor = Tema.L, Font = Tema.F(8.5f, true), AutoEllipsis = true }; bas.Add(l); Controls.Add(l); l.BringToFront(); x += c.Width; }
        }
        public ListeKutu(string baslik, int w, int h, params object[] sutun) : base(w, h, baslik)   // ad, genişlik, ad, genişlik...
        {
            L = new ListView { Bounds = new Rectangle(18, 68, w - 36, h - 148), View = View.Details, FullRowSelect = true, BackColor = Color.FromArgb(8, 16, 30), ForeColor = Tema.Y, BorderStyle = BorderStyle.None, OwnerDraw = true, HideSelection = false, Font = Tema.F(9.5f), MultiSelect = false, HeaderStyle = ColumnHeaderStyle.None };
            for (int i = 0; i + 1 < sutun.Length; i += 2) L.Columns.Add((string)sutun[i], (int)sutun[i + 1]);
            L.LocationChanged += (a, e) => Baslar(); L.SizeChanged += (a, e) => Baslar(); L.HandleCreated += (a, e) => { try { SetWindowTheme(L.Handle, "DarkMode_Explorer", null); } catch (EntryPointNotFoundException) { } };
            L.DrawItem += (a, e) => { }; L.DrawSubItem += (a, e) =>
            {
                bool s = e.Item.Selected; using (var b = new SolidBrush(s ? Color.FromArgb(24, 52, 86) : e.ItemIndex % 2 == 0 ? Color.FromArgb(8, 16, 30) : Color.FromArgb(11, 21, 38))) e.Graphics.FillRectangle(b, e.Bounds);
                var r = Rectangle.Inflate(e.Bounds, -4, 0); if (L.CheckBoxes && e.ColumnIndex == 0) { var k = new Rectangle(e.Bounds.X + 5, e.Bounds.Y + (e.Bounds.Height - 13) / 2, 13, 13); using (var p = new Pen(Tema.V)) e.Graphics.DrawRectangle(p, k); if (e.Item.Checked) using (var b = new SolidBrush(Tema.L)) e.Graphics.FillRectangle(b, Rectangle.Inflate(k, -3, -3)); r = new Rectangle(e.Bounds.X + 24, e.Bounds.Y, e.Bounds.Width - 26, e.Bounds.Height); }
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, L.Font, r, s ? Color.White : e.Item.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            var bos = new ImageList { ImageSize = new Size(1, 24) }; L.SmallImageList = bos; Disposed += (a, e) => bos.Dispose();   // satır yüksekliği
            Alt = new Label { Bounds = new Rectangle(18, h - 74, w - 36, 20), ForeColor = Tema.L, Font = Tema.F(9) }; Controls.Add(L); Controls.Add(Alt); dx = w - 18; Baslar();
        }
        public Button Dug(string t, int w, Action f) { dx -= w; var b = Tema.Dugme(t, dx, Height - 46, w); dx -= 8; b.Click += (a, e) => { try { f(); } catch (Exception x) { Alt.Text = D.T("Yapılamadı: ") + x.Message; } }; Controls.Add(b); return b; }
        public ListViewItem Satir(object etiket, params string[] s) { var i = new ListViewItem(s) { Tag = etiket, ForeColor = Tema.Y }; L.Items.Add(i); return i; }
        public object Secili { get { return L.SelectedItems.Count > 0 ? L.SelectedItems[0].Tag : null; } }
        public string Not { get { return Alt.Text; } set { Alt.Text = value; } }
        protected void Arkada(Action is_, Action bitince) { new Thread(() => { string h = null; try { is_(); } catch (Exception x) { h = x.Message; } try { if (!IsDisposed) BeginInvoke((Action)(() => { if (h != null) Alt.Text = D.T("Yapılamadı: ") + h; bitince(); })); } catch { } }) { IsBackground = true }.Start(); }
        protected void Yaz_(string s) { try { if (!IsDisposed && IsHandleCreated) BeginInvoke((Action)(() => Alt.Text = s)); } catch { } }
    }

    // ---------- paketin sağlamlığı: Manifest.txt (boyut|sha1|yol) ve Repair.zip ----------
    public static class Onarim
    {
        public static string Ozet(string yol) { using (var h = SHA1.Create()) using (var f = File.OpenRead(yol)) return string.Concat(h.ComputeHash(f).Take(8).Select(q => q.ToString("x2"))); }
        static readonly Regex Degisken = new Regex(@"(^@Resources/Settings/|/Notes/Notes[^/]*\.txt$|\.ini$)", RegexOptions.IgnoreCase);   // seçimlerin yazıldığı dosyalar: özetine değil sağlamlığına bakılır
        static bool Olu(string yol) { var b = File.ReadAllBytes(yol); return b.Length == 0 || b.All(q => q == 0); }
        public static List<string> Bozuklar(string kok)   // kok: ...\Skins\TheDarkRoot; eksik ya da içi bozulmuş dosyalar
        {
            var o = new List<string>(); string m = Path.Combine(kok, "@Resources", "Manifest.txt"); if (!File.Exists(m)) { o.Add("@Resources/Manifest.txt"); return o; }
            foreach (var s in File.ReadAllLines(m)) { var p = s.Split('|'); if (p.Length != 3) continue; string y = Path.Combine(kok, p[2].Replace('/', Path.DirectorySeparatorChar)); try { if (p[2].StartsWith("qBot/") && !Directory.Exists(Path.Combine(kok, "qBot"))) continue; if (!File.Exists(y)) o.Add(p[2]); else if (Degisken.IsMatch(p[2])) { if (Olu(y)) o.Add(p[2]); } else if (new FileInfo(y).Length != long.Parse(p[0]) || Ozet(y) != p[1]) o.Add(p[2]); } catch (IOException) { o.Add(p[2]); } catch (UnauthorizedAccessException) { o.Add(p[2]); } } return o;
        }
        // sec: "" bozuk olan her şey; "System/Drives" gibi bir panel: onun dosyaları koşulsuz yenilenir. Ayarlara ve notlara dokunmaz.
        public static int Onar(string kok, string sec, out List<string> kalan)
        {
            var bozuk = new HashSet<string>(Bozuklar(kok), StringComparer.OrdinalIgnoreCase); int n = 0; string z = Path.Combine(kok, "@Resources", "Repair.zip"); string betik = sec == "" ? "" : "@Resources/Scripts/" + sec.Substring(sec.LastIndexOf('/') + 1) + ".lua"; string qb = sec.StartsWith("qBot/") ? "@Resources/Scripts/qBot.lua" : "";
            if (File.Exists(z)) using (var a = ZipFile.OpenRead(z)) foreach (var e in a.Entries)
                    {
                        string ad = e.FullName.Replace('\\', '/'); if (ad.EndsWith("/") || ad.Contains("..") || Path.IsPathRooted(ad)) continue; bool panel = sec != "" && (ad.StartsWith(sec + "/", StringComparison.OrdinalIgnoreCase) && !ad.EndsWith(".txt") || ad.Equals(betik, StringComparison.OrdinalIgnoreCase) || ad == qb); if (!panel && !bozuk.Contains(ad)) continue;
                        string h = Path.Combine(kok, ad.Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(h)); string g = h + ".onar"; using (var k = e.Open()) using (var y = File.Create(g)) { k.CopyTo(y); y.Flush(true); } if (File.Exists(h)) File.Delete(h); File.Move(g, h); bozuk.Remove(ad); n++;
                    }
            kalan = bozuk.ToList(); return n;
        }
    }

    // ---------- sorun raporu: şifre, anahtar, adres ve kişisel yol içermez ----------
    public static class Rapor
    {
        public static string Gizle(string t)
        {
            string ev = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); if (ev.Length > 3) t = Regex.Replace(t, Regex.Escape(ev), "%USERPROFILE%", RegexOptions.IgnoreCase); if (Environment.UserName.Length > 2) t = Regex.Replace(t, @"(?<![\w])" + Regex.Escape(Environment.UserName) + @"(?![\w])", D.T("KULLANICI"), RegexOptions.IgnoreCase); if (Environment.MachineName.Length > 2) t = Regex.Replace(t, @"(?<![\w])" + Regex.Escape(Environment.MachineName) + @"(?![\w])", D.T("BILGISAYAR"), RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"(?im)^(\s*(?:TmdbAnahtar|Sehir|QbotYol|QbotPaylasim|Depo)\s*=).+$", D.T("$1(gizlendi)")); t = Regex.Replace(t, @"sk-[\w-]{8,}", D.T("(anahtar)")); t = Regex.Replace(t, @"(?i)(https?://)[^\s""'|\]]+", D.T("$1(adres)")); t = Regex.Replace(t, @"\\\\[\w.$-]+\\[^\s""'|]+", @"\\***"); return Regex.Replace(t, @"\b\d{1,3}(?:\.\d{1,3}){3}\b", m => m.Value == "127.0.0.1" ? m.Value : "x.x.x.x");
        }
        static string Son(string yol, int satir) { try { using (var f = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var o = new StreamReader(f, true)) { var l = o.ReadToEnd().Split('\n'); return string.Join("\n", l.Skip(Math.Max(0, l.Length - satir))); } } catch (Exception x) { return D.T("(okunamadı: ") + x.Message + ")"; } }
        public static string Uret(string zip, string kok, string klasor, string rmIni, string rmExe, IEnumerable<string> ek)
        {
            var b = new StringBuilder(); Action<string, string> y = (a, v) => b.Append(a).Append(": ").Append(v).Append("\r\n"); b.Append(D.T("TDRainmeter sorun raporu\r\n")); y(D.T("Zaman"), DateTime.Now.ToString("yyyy-MM-dd HH:mm")); y("Windows", Environment.OSVersion.VersionString + (Environment.Is64BitOperatingSystem ? " 64 bit" : " 32 bit")); y(".NET", Environment.Version.ToString());
            try { y("Rainmeter", rmExe != "" && File.Exists(rmExe) ? FileVersionInfo.GetVersionInfo(rmExe).FileVersion : D.T("bulunamadı")); } catch { } foreach (var s in Screen.AllScreens) y(D.T("Ekranlar"), s.Bounds + (s.Primary ? D.T(" ana") : "") + D.T(", iş alanı ") + s.WorkingArea); foreach (var s in ek) b.Append(s).Append("\r\n");
            var bozuk = Onarim.Bozuklar(kok); y(D.T("Bozuk ya da eksik dosya"), bozuk.Count.ToString()); foreach (var s in bozuk.Take(60)) b.Append("  ").Append(s).Append("\r\n"); string ay = Path.Combine(kok, "@Resources", "Settings"); foreach (var f in Directory.GetFiles(ay, "*.inc")) y(D.T("Ayar ") + Path.GetFileName(f), new FileInfo(f).Length + D.T(" bayt, ") + (Koruma.Bozuk(f) ? D.T("BOZUK") : D.T("sağlam")));
            Directory.CreateDirectory(Path.GetDirectoryName(zip)); if (File.Exists(zip)) File.Delete(zip); using (var f = File.Create(zip)) using (var z = new ZipArchive(f, ZipArchiveMode.Create))
            {
                Action<string, string> koy = (ad, t) => { using (var w = new StreamWriter(z.CreateEntry(ad).Open(), new UTF8Encoding(true))) w.Write(Gizle(t)); }; koy("ozet.txt", b.ToString());
                foreach (var ad in new[] { "Theme", "Layout", "Sizes", "Behavior", "Hotkeys", "Player", "AI Core", "Music Bar" }) { string yol = Path.Combine(ay, ad + ".inc"); if (File.Exists(yol)) koy("ayar/" + ad + ".txt", Son(yol, 400)); }   // kısayollar ve qBot düğmeleri kişiseldir, alınmaz
                foreach (var ad in new[] { "system.txt", "panel.txt" }) { string yol = Path.Combine(klasor, ad); if (File.Exists(yol)) koy("durum/" + ad, Regex.Replace(Son(yol, 200), @"(?m)^(p\d|clip|vpn)=.*$", D.T("$1=(gizlendi)"))); } string my = Path.Combine(klasor, "media.txt"); if (File.Exists(my)) koy("durum/media.txt", Regex.Replace(Son(my, 100), @"(?im)^((?:title|artist|album|cover|url|sources?)\w*)=.*$", D.T("$1=(gizlendi)")));
                string g = Path.Combine(Path.GetDirectoryName(rmIni) ?? "", "Rainmeter.log"); if (File.Exists(g)) koy("Rainmeter.log.txt", string.Join("\n", Son(g, 3000).Split('\n').Where(q => q.Contains("TheDarkRoot") || q.Contains("ERRO") || !q.Contains(".ini:")))); if (File.Exists(rmIni)) koy("Rainmeter.ini.txt", string.Join("\r\n", Regex.Matches(File.ReadAllText(rmIni), @"(?ms)^\[(?:Rainmeter|TheDarkRoot\\[^\]]*)\].*?(?=^\[|\z)").Cast<Match>().Select(q => q.Value)));
            }
            return bozuk.Count == 0 ? D.T("Bütün dosyalar sağlam.") : D.F("{0} dosya bozuk ya da eksik.", bozuk.Count);
        }
    }

    // ---------- adlı düzenler ----------
    public static class Duzen
    {
        static readonly string[] Dosya = { "Layout", "Sizes", "Theme", "AI Core", "Music Bar" }; static readonly HashSet<string> Haric = new HashSet<string> { "qBotAcik", "Ekran", "EkranSecimi", "Istenen" };
        public static string AdTemizle(string s) { s = Regex.Replace(s ?? "", @"[^\w \-]", "").Trim(); return s.Length > 32 ? s.Substring(0, 32).Trim() : s; }
        public static void Kaydet(string yol, string ayar, string rmIni)
        {
            var l = new List<string>(); foreach (var d in Dosya) foreach (var k in Inc.Oku(Path.Combine(ayar, d + ".inc"))) if (!Haric.Contains(k.Key)) l.Add(d + "|" + k.Key + "=" + k.Value);
            if (File.Exists(rmIni)) foreach (Match m in Regex.Matches(File.ReadAllText(rmIni), @"(?ms)^\[(TheDarkRoot\\[^\]]*)\](.*?)(?=^\[|\z)")) { var x = Regex.Match(m.Groups[2].Value, @"(?m)^WindowX=(-?\d+)"); var y = Regex.Match(m.Groups[2].Value, @"(?m)^WindowY=(-?\d+)"); if (x.Success && y.Success) l.Add("yer|" + m.Groups[1].Value + "=" + x.Groups[1].Value + "," + y.Groups[1].Value); }
            Directory.CreateDirectory(Path.GetDirectoryName(yol)); Inc.Atomik(yol, string.Join("\r\n", l) + "\r\n", new UTF8Encoding(false));
        }
        public static List<KeyValuePair<string, Point>> Yukle(string yol, string ayar)   // ayarları yazar; elle dizilmiş düzende pencere yerlerini döndürür
        {
            var yer = new List<KeyValuePair<string, Point>>(); bool elle = false; var d = new Dictionary<string, Dictionary<string, string>>();
            foreach (var s in File.ReadAllLines(yol)) { var m = Regex.Match(s, @"^([^|]+)\|([^=]+)=(.*)$"); if (!m.Success) continue; string f = m.Groups[1].Value, k = m.Groups[2].Value, v = m.Groups[3].Value; if (f == "yer") { var p = v.Split(','); int x, y; if (p.Length == 2 && int.TryParse(p[0], out x) && int.TryParse(p[1], out y) && Regex.IsMatch(k, @"^TheDarkRoot\\[\w \\]+$")) yer.Add(new KeyValuePair<string, Point>(k, new Point(x, y))); continue; } if (!Dosya.Contains(f) || Haric.Contains(k)) continue; if (k == "Konum" && v == "elle") elle = true; Dictionary<string, string> h; if (!d.TryGetValue(f, out h)) d[f] = h = new Dictionary<string, string>(); h[k] = v; }
            foreach (var f in d) { string y = Path.Combine(ayar, f.Key + ".inc"); var o = Inc.Oku(y); Inc.YazCok(y, f.Value.Where(q => o.ContainsKey(q.Key) && o[q.Key] != q.Value).ToList()); } return elle ? yer : new List<KeyValuePair<string, Point>>();
        }
    }

    // ---------- kısayollar: dosyayı, klasörü ya da adresi satırın üstüne bırakın ----------
    sealed class KisayolKutu : ListeKutu
    {
        static KisayolKutu tek; readonly string yol; int tur; readonly Button[] d = new Button[4]; static string[] Ad_ { get { return new[] { D.T("KLASÖRLER"), D.T("PROGRAMLAR"), D.T("SİTELER"), D.T("DİSKLER") }; } }
        static readonly string[] AdK = { "KlasorAd", "Program", "Site", "" }, IsK = { "KlasorYol", "ProgramIs", "SiteIs", "Disk" }; static readonly int[] Say = { 6, 18, 18, 4 };
        public static void Ac(string yol, int tur) { if (tek == null || tek.IsDisposed) tek = new KisayolKutu(yol); tek.Sec(tur); tek.Show(); tek.Activate(); }
        KisayolKutu(string yol) : base(D.T("KISAYOLLAR"), 640, 560, "", 34, D.T("Ad"), 170, D.T("Açılan"), 390)
        {
            this.yol = yol; L.Bounds = new Rectangle(18, 106, 604, 362); for (int i = 0; i < 4; i++) { int n = i; d[i] = Tema.Dugme(Ad_[i], 18 + i * 124, 50, 118); d[i].Click += (a, e) => Sec(n); Controls.Add(d[i]); }
            L.AllowDrop = true; L.DragEnter += (a, e) => e.Effect = Alir(e.Data) ? DragDropEffects.Copy | DragDropEffects.Link : DragDropEffects.None; L.DragOver += (a, e) => { e.Effect = Alir(e.Data) ? (e.AllowedEffect & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.Link : DragDropEffects.None; var i = Uzeri(e.X, e.Y); if (i != null) { i.Selected = true; i.Focused = true; } };
            L.DragDrop += (a, e) => { var i = Uzeri(e.X, e.Y); var l = Birakilan(e.Data); int no = i != null ? (int)i.Tag : BosYer(); foreach (var s in l) { if (no < 1 || no > Say[tur]) break; Koy(no, s); no++; } Doldur(); Bitti(); };
            L.DoubleClick += (a, e) => AdDegis(); Dug(D.T("KAPAT"), 90, Close); Dug(D.T("BOŞALT"), 90, () => { if (Secili != null) { Yaz((int)Secili, tur == 3 ? null : D.T("BOŞ"), tur == 3 ? "" : tur == 0 ? "C:\\" : ""); Doldur(); Bitti(); } }); Dug(D.T("ADINI DEĞİŞTİR"), 130, AdDegis); Dug(D.T("SEÇ..."), 90, SecDosya);
        }
        ListViewItem Uzeri(int x, int y) { var p = L.PointToClient(new Point(x, y)); return L.GetItemAt(20, p.Y); }
        static bool Alir(IDataObject o) { return o.GetDataPresent(DataFormats.FileDrop) || o.GetDataPresent(DataFormats.UnicodeText) || o.GetDataPresent("UniformResourceLocatorW"); }
        public static List<string> Birakilan(IDataObject o)
        {
            var f = o.GetData(DataFormats.FileDrop) as string[]; if (f != null) return f.Select(Coz).Where(q => q != "").ToList(); string t = o.GetData(DataFormats.UnicodeText) as string ?? ""; t = t.Trim().Split('\n')[0].Trim(); return Regex.IsMatch(t, @"^https?://\S+$") ? new List<string> { t } : new List<string>();
        }
        public static string Coz(string y)   // .lnk hedefi ve .url adresi
        {
            try { if (y.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) { var m = Regex.Match(File.ReadAllText(y), @"(?m)^URL=(\S+)"); if (m.Success) return m.Groups[1].Value; } if (y.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) { object s = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); object k = s.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, s, new object[] { y }); string h = k.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, k, null) as string, a = k.GetType().InvokeMember("Arguments", System.Reflection.BindingFlags.GetProperty, null, k, null) as string; return !string.IsNullOrEmpty(h) && string.IsNullOrEmpty(a) && (File.Exists(h) || Directory.Exists(h)) ? h : y; } } catch { } return y;
        }
        public static string AdBul(string y) { if (Regex.IsMatch(y, "^https?://")) { var h = new Uri(y).Host; h = Regex.Replace(h, @"^www\.", ""); int i = h.LastIndexOf('.'); return (i > 0 ? h.Substring(0, i) : h).ToUpperInvariant(); } string a = Directory.Exists(y) ? new DirectoryInfo(y).Name : Path.GetFileNameWithoutExtension(y); return a.TrimStart('#').Trim().ToUpper(D.K); }
        int BosYer() { foreach (ListViewItem i in L.Items) if (i.SubItems[2].Text == "" || i.SubItems[1].Text == /*k*/"BOŞ" || i.SubItems[1].Text == "EMPTY") return (int)i.Tag; return -1; }
        void Koy(int no, string y)
        {
            bool web = Regex.IsMatch(y, "^https?://"); if (tur == 0 && !Directory.Exists(y)) { Not = D.T("Buraya yalnız klasör bırakılabilir."); return; } if (tur == 1 && web) { Not = D.T("Adresler SİTELER bölümüne bırakılır."); return; } if (tur == 3) { if (!Directory.Exists(y)) { Not = D.T("Buraya sürücü ya da bağlanmış klasör bırakın."); return; } Yaz(no, null, Path.GetPathRoot(y).TrimEnd('\\') == y.TrimEnd('\\') ? y.TrimEnd('\\') : y); return; }
            string ad = AdBul(y); if (ad == "") ad = y.TrimEnd('\\'); Yaz(no, ad.Length > 18 ? ad.Substring(0, 18).Trim() : ad, y);
        }
        void Yaz(int no, string ad, string is_) { var l = new List<KeyValuePair<string, string>>(); if (AdK[tur] != "" && ad != null) l.Add(new KeyValuePair<string, string>(AdK[tur] + no, ad.Replace("#", "").Replace("[", "(").Replace("]", ")"))); if (is_ != null) l.Add(new KeyValuePair<string, string>(IsK[tur] + no, is_)); Inc.YazCok(yol, l); Not = D.F("{0} kaydedildi.", ad ?? is_); }
        void Bitti() { Sis.Bang("[!Refresh \"TheDarkRoot\\System\\Drives\"][!Refresh \"TheDarkRoot\\Launchers\\Multimedia\"]"); }
        void AdDegis() { if (Secili == null || tur == 3) return; int n = (int)Secili; TopMost = false; string y = Kutu.Yaz(D.T("KISAYOLUN ADI"), D.T("Düğmede görünecek ad (en çok 18 harf):"), L.SelectedItems[0].SubItems[1].Text); TopMost = true; if (string.IsNullOrEmpty(y)) return; Yaz(n, y.Length > 18 ? y.Substring(0, 18) : y, null); Doldur(); Bitti(); }
        void SecDosya()
        {
            if (Secili == null) { Not = D.T("Önce bir satır seçin."); return; } int n = (int)Secili; string y = null; TopMost = false; if (tur == 0 || tur == 3) using (var f = new FolderBrowserDialog()) { if (f.ShowDialog(this) == DialogResult.OK) y = f.SelectedPath; } else if (tur == 1) using (var f = new OpenFileDialog { Filter = D.T("Programlar|*.exe;*.lnk;*.bat;*.cmd|Bütün dosyalar|*.*") }) { if (f.ShowDialog(this) == DialogResult.OK) y = Coz(f.FileName); } else { y = Kutu.Yaz(D.T("SİTE ADRESİ"), D.T("https:// ile başlayan adresi yazın:"), "https://"); if (y != null && !Regex.IsMatch(y, @"^https?://\S+\.\S+$")) { y = null; Not = D.T("Geçerli bir adres değil."); } }
            TopMost = true; if (y != null) { Koy(n, y); Doldur(); Bitti(); }
        }
        void Sec(int t) { tur = t; for (int i = 0; i < 4; i++) d[i].ForeColor = i == t ? Tema.L : Tema.Y; Doldur(); Not = D.T("Dosyayı, klasörü ya da adresi istediğiniz satırın üstüne bırakın. Çift tıklayınca adı değişir."); }
        void Doldur() { int s = Secili == null ? 0 : (int)Secili; var o = Inc.Oku(yol); L.BeginUpdate(); L.Items.Clear(); for (int i = 1; i <= Say[tur]; i++) { string a = "", b; if (AdK[tur] != "") o.TryGetValue(AdK[tur] + i, out a); o.TryGetValue(IsK[tur] + i, out b); var x = Satir(i, i.ToString(), a ?? "", b ?? ""); if (i == s) x.Selected = true; } L.EndUpdate(); }
    }

    // ---------- düzen listesi ----------
    sealed class DuzenKutu : ListeKutu
    {
        public DuzenKutu(string klasor, Action<string> ac) : base(D.T("KAYITLI DÜZENLER"), 460, 380, D.T("Ad"), 260, D.T("Kaydedildi"), 150)
        {
            if (Directory.Exists(klasor)) foreach (var f in new DirectoryInfo(klasor).GetFiles("*.txt").OrderBy(q => q.Name)) Satir(f.FullName, Path.GetFileNameWithoutExtension(f.Name), f.LastWriteTime.ToString("dd.MM.yyyy HH:mm")); Not = L.Items.Count == 0 ? D.T("Henüz kayıtlı düzen yok. Ayarlar > MERKEZ > KAYDET ile ekleyin.") : D.T("Çift tıklayınca uygulanır.");
            Action uygula = () => { if (Secili == null) return; string y = (string)Secili; Close(); ac(y); }; L.DoubleClick += (a, e) => uygula(); Dug(D.T("KAPAT"), 90, Close); Dug(D.T("SİL"), 80, () => { if (Secili == null) return; string y = (string)Secili; TopMost = false; bool e = Kutu.Sor(D.T("DÜZENİ SİL"), D.F("{0} düzeni silinsin mi?", Path.GetFileNameWithoutExtension(y)), D.T("SİL")); TopMost = true; if (e) { File.Delete(y); L.SelectedItems[0].Remove(); } }); Dug(D.T("UYGULA"), 100, uygula);
        }
    }

    // ---------- açılışta başlayan programlar: silinmez, Görev Yöneticisi gibi açılıp kapatılır ----------
    public sealed class AcilisOge { public string Ad, Komut, Yer; public bool Acik, Yonetici; }
    public static class Acilislar
    {
        const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run", ONAY = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
        static bool Durum(RegistryKey kok, string alt, string ad) { try { using (var k = kok.OpenSubKey(ONAY + alt)) { var b = k == null ? null : k.GetValue(ad) as byte[]; return b == null || b.Length == 0 || (b[0] & 1) == 0; } } catch { return true; } }
        public static List<AcilisOge> Liste()
        {
            var o = new List<AcilisOge>(); foreach (var t in new[] { new { k = Registry.CurrentUser, y = RUN, a = "Run", yo = false }, new { k = Registry.LocalMachine, y = RUN, a = "Run", yo = true }, new { k = Registry.LocalMachine, y = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", a = "Run32", yo = true } }) try { using (var k = t.k.OpenSubKey(t.y)) if (k != null) foreach (var ad in k.GetValueNames()) if (ad != "" && !o.Any(q => q.Ad == ad && q.Yer == t.a && q.Yonetici == t.yo)) o.Add(new AcilisOge { Ad = ad, Komut = Convert.ToString(k.GetValue(ad)), Yer = t.a, Yonetici = t.yo, Acik = Durum(t.k, t.a, ad) }); } catch { }
            foreach (var t in new[] { new { y = Environment.SpecialFolder.Startup, k = Registry.CurrentUser, yo = false }, new { y = Environment.SpecialFolder.CommonStartup, k = Registry.LocalMachine, yo = true } }) { string y = Environment.GetFolderPath(t.y); if (y == "" || !Directory.Exists(y)) continue; foreach (var f in Directory.GetFiles(y)) { string ad = Path.GetFileName(f); if (ad.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue; o.Add(new AcilisOge { Ad = ad, Komut = f, Yer = "StartupFolder", Yonetici = t.yo, Acik = Durum(t.k, "StartupFolder", ad) }); } } return o.OrderBy(q => q.Ad, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        public static void Ayarla(AcilisOge o, bool acik) { var b = new byte[12]; b[0] = (byte)(acik ? 2 : 3); if (!acik) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(b, 4); using (var k = Registry.CurrentUser.CreateSubKey(ONAY + o.Yer)) k.SetValue(o.Ad, b, RegistryValueKind.Binary); o.Acik = acik; }
        public static List<AcilisOge> Yeniler(string dosya)   // son bakıştan beri eklenenler; ilk bakışta yalnız kaydeder
        {
            var l = Liste(); Func<AcilisOge, string> im = q => (q.Yonetici ? "M" : "K") + "|" + q.Yer + "|" + q.Ad; bool ilk = !File.Exists(dosya); var e = ilk ? new HashSet<string>() : new HashSet<string>(File.ReadAllLines(dosya)); var y = ilk ? new List<AcilisOge>() : l.Where(q => !e.Contains(im(q))).ToList(); string t = string.Join("\n", l.Select(im)) + "\n"; if (ilk || !e.SetEquals(l.Select(im))) Inc.Atomik(dosya, t, new UTF8Encoding(false)); return y;
        }
    }
    sealed class AcilisKutu : ListeKutu
    {
        public AcilisKutu() : base(D.T("AÇILIŞ PROGRAMLARI"), 660, 480, D.T("Durum"), 80, "Program", 190, D.T("Kim için"), 90, D.T("Komut"), 250)
        {
            Doldur(); Dug(D.T("KAPAT"), 90, Close); Dug(D.T("GÖREV YÖNETİCİSİ"), 150, () => Process.Start(new ProcessStartInfo("taskmgr.exe", "/0 /startup") { UseShellExecute = true })); Dug(D.T("AÇ / KAPAT"), 110, Degis); L.DoubleClick += (a, e) => Degis(); Not = D.T("Kapatılan program silinmez, yalnız Windows açılırken başlamaz.");
        }
        void Doldur() { L.Items.Clear(); foreach (var o in Acilislar.Liste()) { var i = Satir(o, o.Acik ? D.T("AÇIK") : D.T("KAPALI"), o.Ad, o.Yonetici ? D.T("Herkes") : D.T("Siz"), o.Komut); if (!o.Acik) i.ForeColor = Color.FromArgb(110, 130, 150); } }
        void Degis() { var o = Secili as AcilisOge; if (o == null) { Not = D.T("Önce bir program seçin."); return; } if (o.Yonetici) { Not = D.T("Bu program bütün kullanıcılar için kurulu; GÖREV YÖNETİCİSİ düğmesinden kapatın."); return; } if (o.Acik && Regex.IsMatch(o.Komut, "Rainmeter", RegexOptions.IgnoreCase)) { TopMost = false; bool e = Kutu.Sor("RAINMETER", D.T("Rainmeter kapatılırsa paneller Windows'la birlikte açılmaz. Emin misiniz?"), D.T("KAPAT")); TopMost = true; if (!e) return; } Acilislar.Ayarla(o, !o.Acik); Not = D.F(o.Acik ? "{0} açılışta başlayacak." : "{0} açılışta başlamayacak.", o.Ad); Doldur(); }
    }

    // ---------- USB diskler ----------
    public static class Usb
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFile(string y, uint e, uint p, IntPtr g, uint o, uint b, IntPtr s); [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(IntPtr h, uint k, byte[] g, int gn, byte[] c, int cn, out int n, IntPtr o); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); static readonly IntPtr YOK = new IntPtr(-1);
        public static bool UsbMi(string harf) { var h = CreateFile(@"\\.\" + harf.Substring(0, 1) + ":", 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == YOK) return false; try { var c = new byte[1024]; int n; return DeviceIoControl(h, 0x2D1400, new byte[12], 12, c, c.Length, out n, IntPtr.Zero) && n >= 32 && BitConverter.ToInt32(c, 28) == 7; } catch (EntryPointNotFoundException) { return false; } finally { CloseHandle(h); } }
        public static List<DriveInfo> Liste() { string win = Path.GetPathRoot(Environment.SystemDirectory); return DriveInfo.GetDrives().Where(q => { try { return q.IsReady && !q.Name.Equals(win, StringComparison.OrdinalIgnoreCase) && (q.DriveType == DriveType.Removable || q.DriveType == DriveType.Fixed && UsbMi(q.Name)); } catch { return false; } }).ToList(); }
        public static string Ad(DriveInfo d) { try { return d.Name.Substring(0, 2) + (d.VolumeLabel == "" ? "" : " " + d.VolumeLabel); } catch { return d.Name.Substring(0, 2); } }
        static bool Var(string harf) { try { return DriveInfo.GetDrives().Any(q => q.Name.StartsWith(harf, StringComparison.OrdinalIgnoreCase) && q.IsReady); } catch { return true; } }
        public static bool Cikar(string harf)   // yalnız sürücü gerçekten kaybolduysa true
        {
            harf = harf.Substring(0, 1).ToUpperInvariant() + ":"; bool cikti = false; if (new DriveInfo(harf).DriveType == DriveType.Removable) { var h = CreateFile(@"\\.\" + harf, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h != YOK) try { int n; bool k = false; for (int i = 0; i < 12 && !k; i++) { k = DeviceIoControl(h, 0x90018, null, 0, null, 0, out n, IntPtr.Zero); if (!k) Thread.Sleep(250); } if (!k) return false; DeviceIoControl(h, 0x90020, null, 0, null, 0, out n, IntPtr.Zero); DeviceIoControl(h, 0x2D4804, new byte[] { 0 }, 1, null, 0, out n, IntPtr.Zero); cikti = DeviceIoControl(h, 0x2D4808, null, 0, null, 0, out n, IntPtr.Zero); } finally { CloseHandle(h); } }
            if (!cikti) { var t = new Thread(() => { try { var s = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); var b = System.Reflection.BindingFlags.InvokeMethod; var a = s.GetType().InvokeMember("NameSpace", b, null, s, new object[] { 17 }); var o = a.GetType().InvokeMember("ParseName", b, null, a, new object[] { harf + "\\" }); o.GetType().InvokeMember("InvokeVerb", b, null, o, new object[] { "Eject" }); Thread.Sleep(4000); } catch { } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start(); } for (int i = 0; i < 28; i++) { if (!Var(harf)) return true; Thread.Sleep(250); } return false;
        }
    }
    sealed class UsbKutu : ListeKutu
    {
        static UsbKutu tek; static HashSet<string> onceki; static System.Windows.Forms.Timer bekle;
        public static void Ac() { if (tek == null || tek.IsDisposed) tek = new UsbKutu(); tek.Doldur(); tek.Show(); tek.Activate(); }
        public static void Degisti(int olay)   // Windows "aygıt takıldı / çıkarıldı" dediğinde
        {
            if (olay != 0x8000 && olay != 0x8004) return; if (bekle == null) { bekle = new System.Windows.Forms.Timer { Interval = 1200 }; bekle.Tick += (a, e) => { bekle.Stop(); Bak(); }; } bekle.Stop(); bekle.Start();
        }
        public static void Bak() { var l = Usb.Liste(); var y = new HashSet<string>(l.Select(q => q.Name)); if (onceki != null) foreach (var d in l.Where(q => !onceki.Contains(q.Name))) { string h = d.Name; Bildirim.Goster(D.T("USB takıldı: ") + Usb.Ad(d), Dosyalar.Yazi(d.TotalSize) + ", " + D.F("{0} boş. Açmak ya da çıkarmak için tıklayın.", Dosyalar.Yazi(d.TotalFreeSpace)), 12, Ac); } onceki = y; Sis.KoyD("usb", l.Count.ToString()); if (tek != null && !tek.IsDisposed && tek.Visible) tek.Doldur(); }
        UsbKutu() : base(D.T("USB DİSKLER"), 540, 340, D.T("Sürücü"), 220, D.T("Boyut"), 100, D.T("Boş"), 100, D.T("Biçim"), 80) { Dug(D.T("KAPAT"), 90, Close); Dug(D.T("ÇIKAR"), 100, Cikar); Dug(D.T("AÇ"), 80, () => { if (Secili != null) Process.Start(new ProcessStartInfo((string)Secili) { UseShellExecute = true }); }); }
        void Doldur() { L.Items.Clear(); foreach (var d in Usb.Liste()) Satir(d.Name, Usb.Ad(d), Dosyalar.Yazi(d.TotalSize), Dosyalar.Yazi(d.TotalFreeSpace), d.DriveFormat); if (L.Items.Count > 0) L.Items[0].Selected = true; Not = L.Items.Count == 0 ? D.T("Takılı USB disk yok.") : D.T("Çıkarmadan önce o diskteki dosyaları kapatın."); }
        void Cikar() { if (Secili == null) return; string h = (string)Secili; Not = D.F("{0} çıkarılıyor...", h.Substring(0, 2)); bool o = false; Arkada(() => o = Usb.Cikar(h), () => { Doldur(); Not = D.F(o ? "{0} güvenle çıkarıldı, fişini çekebilirsiniz." : "{0} kullanımda, çıkarılamadı. Açık dosyaları kapatıp yeniden deneyin.", h.Substring(0, 2)); }); }
    }

    // ---------- interneti kullanan programlar ----------
    public static class AgOlc
    {
        [DllImport("iphlpapi.dll")] static extern int GetExtendedTcpTable(IntPtr t, ref int b, bool s, int af, int sinif, int r);
        public static Dictionary<int, HashSet<string>> Baglantilar() { var o = new Dictionary<int, HashSet<string>>(); foreach (int af in new[] { 2, 23 }) { int b = 0; GetExtendedTcpTable(IntPtr.Zero, ref b, false, af, 4, 0); if (b < 4) continue; b += 4096; var p = Marshal.AllocHGlobal(b); try { if (GetExtendedTcpTable(p, ref b, false, af, 4, 0) != 0) continue; int n = Marshal.ReadInt32(p); int s = af == 2 ? 24 : 56; for (int i = 0; i < n; i++) { var r = p + 4 + i * s; byte[] a; int pid; if (af == 2) { a = new byte[4]; Marshal.Copy(r + 12, a, 0, 4); pid = Marshal.ReadInt32(r, 20); } else { a = new byte[16]; Marshal.Copy(r + 24, a, 0, 16); pid = Marshal.ReadInt32(r, 52); } var ip = new System.Net.IPAddress(a); if (System.Net.IPAddress.IsLoopback(ip)) continue; HashSet<string> h; if (!o.TryGetValue(pid, out h)) o[pid] = h = new HashSet<string>(); h.Add(ip.ToString()); } } finally { Marshal.FreeHGlobal(p); } } return o; }
        public static string Komut(string etl, int sn) { string s = Environment.SystemDirectory; return "/d /c \"\"" + s + "\\logman.exe\" start TDRainmeterAg -p Microsoft-Windows-Kernel-Network 0xffffffffffffffff 0xff -o \"" + etl + "\" -bs 256 -nb 16 128 -ets & \"" + s + "\\ping.exe\" -n " + (sn + 1) + " 127.0.0.1 >nul & \"" + s + "\\logman.exe\" stop TDRainmeterAg -ets\""; }
        // olay numaraları: 10/26/42/58 gönderilen, 11/27/43/59 alınan (TCP ve UDP, IPv4 ve IPv6); ilk iki alan program numarası ve boyut
        public static bool Yon(int id, out bool giden) { giden = id == 10 || id == 26 || id == 42 || id == 58; return giden || id == 11 || id == 27 || id == 43 || id == 59; }
        public static Dictionary<int, long[]> Coz(string etl) { var o = new Dictionary<int, long[]>(); using (var r = new System.Diagnostics.Eventing.Reader.EventLogReader(etl, System.Diagnostics.Eventing.Reader.PathType.FilePath)) for (var e = r.ReadEvent(); e != null; e = r.ReadEvent()) using (e) { bool g; if (!Yon(e.Id, out g)) continue; var p = e.Properties; if (p.Count < 2) continue; int pid = (int)Convert.ToUInt32(p[0].Value); long n = Convert.ToInt64(p[1].Value); long[] k; if (!o.TryGetValue(pid, out k)) o[pid] = k = new long[2]; k[g ? 0 : 1] += n; } return o; }
        public static string AdAl(int pid) { if (pid <= 4) return "Windows"; try { using (var p = Process.GetProcessById(pid)) return p.ProcessName; } catch { return D.T("kapanmış program"); } }
    }
    sealed class AgKutu : ListeKutu
    {
        bool mesgul; const int SN = 15; public AgKutu() : base(D.T("İNTERNETİ KULLANAN PROGRAMLAR"), 620, 460, "Program", 210, D.T("Gönderilen"), 115, D.T("Alınan"), 115, D.T("Bağlantı"), 120) { Dug(D.T("KAPAT"), 90, Close); Dug(D.T("15 SANİYE ÖLÇ"), 130, Olc); Doldur(null); Not = D.T("Şu an bağlı programlar. Veri miktarı için ÖLÇ deyin; Windows yönetici izni sorar."); }
        void Doldur(Dictionary<int, long[]> v)
        {
            L.Items.Clear(); var b = AgOlc.Baglantilar(); var t = new Dictionary<string, long[]>(StringComparer.OrdinalIgnoreCase); foreach (int pid in b.Keys.Union(v == null ? new int[0] : (IEnumerable<int>)v.Keys)) { string ad = AgOlc.AdAl(pid); long[] k; if (!t.TryGetValue(ad, out k)) t[ad] = k = new long[3]; if (b.ContainsKey(pid)) k[2] += b[pid].Count; long[] x; if (v != null && v.TryGetValue(pid, out x)) { k[0] += x[0]; k[1] += x[1]; } } foreach (var k in t.OrderByDescending(q => q.Value[0]).ThenByDescending(q => q.Value[1]).ThenByDescending(q => q.Value[2])) Satir(k.Key, k.Key, v == null ? "-" : Dosyalar.Yazi(k.Value[0]), v == null ? "-" : Dosyalar.Yazi(k.Value[1]), D.F("{0} adres", k.Value[2]));
        }
        void Olc()
        {
            if (mesgul) return; mesgul = true; string f = Path.Combine(Sis.Klasor, "ag.etl"); Dictionary<int, long[]> v = null; Not = D.F("İzin verince {0} saniye ölçülür. İnternette her zamanki işinizi yapın.", SN); TopMost = false; bool izin = true;
            Arkada(() => { try { if (File.Exists(f)) File.Delete(f); } catch { } try { using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), AgOlc.Komut(f, SN)) { Verb = "runas", UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden })) p.WaitForExit((SN + 25) * 1000); } catch (System.ComponentModel.Win32Exception) { izin = false; return; } Yaz_(D.T("Sonuç hesaplanıyor...")); if (!File.Exists(f)) throw new IOException(D.T("ölçüm dosyası oluşmadı")); v = AgOlc.Coz(f); try { File.Delete(f); } catch { } }, () => { mesgul = false; TopMost = true; if (!izin) { Not = D.T("İzin verilmedi, ölçüm yapılmadı."); return; } if (v != null) { Doldur(v); Not = D.F("{0} saniyede toplam {1} gönderildi, {2} alındı.", SN, Dosyalar.Yazi(v.Values.Sum(q => q[0])), Dosyalar.Yazi(v.Values.Sum(q => q[1]))); } });
        }
    }

    // ---------- kopya dosyalar ----------
    public static class Kopyalar
    {
        static string Parca(string y, bool tam) { using (var h = SHA1.Create()) using (var f = new FileStream(y, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16)) { if (tam) return Convert.ToBase64String(h.ComputeHash(f)); var b = new byte[131072]; int n = f.Read(b, 0, 65536); if (f.Length > 131072) { f.Seek(-65536, SeekOrigin.End); n += f.Read(b, 65536, 65536); } return Convert.ToBase64String(h.ComputeHash(b, 0, n)); } }
        public static List<List<FileInfo>> Bul(string kok, long enAz, Action<string> bildir, Func<bool> dur)
        {
            var b = new Dictionary<long, List<FileInfo>>(); var y = new Stack<string>(); y.Push(kok); int say = 0; while (y.Count > 0 && !dur()) { DirectoryInfo d; try { d = new DirectoryInfo(y.Pop()); foreach (var f in d.EnumerateFiles()) try { if (f.Length < enAz || (f.Attributes & (FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Offline)) != 0) continue; List<FileInfo> l; if (!b.TryGetValue(f.Length, out l)) b[f.Length] = l = new List<FileInfo>(); l.Add(f); if (++say % 500 == 0) bildir(D.F("{0} dosyaya bakıldı", say)); } catch { } } catch { continue; } try { foreach (var a in d.EnumerateDirectories()) if ((a.Attributes & (FileAttributes.ReparsePoint | FileAttributes.System)) == 0 && !a.Name.StartsWith("$")) y.Push(a.FullName); } catch { } }
            var aday = b.Values.Where(q => q.Count > 1).OrderByDescending(q => q[0].Length * (q.Count - 1)).ToList(); var o = new List<List<FileInfo>>(); int i = 0; foreach (var l in aday) { if (dur()) break; bildir(D.F("Karşılaştırılıyor %{0}", 100 * i++ / aday.Count)); foreach (var g in Grupla(l, false)) foreach (var t in g[0].Length <= 131072 ? new List<List<FileInfo>> { g } : Grupla(g, true)) o.Add(t.OrderBy(q => q.CreationTimeUtc).ThenBy(q => q.FullName.Length).ToList()); } return o.OrderByDescending(q => q[0].Length * (q.Count - 1)).ToList();
        }
        static List<List<FileInfo>> Grupla(List<FileInfo> l, bool tam) { var d = new Dictionary<string, List<FileInfo>>(); foreach (var f in l) try { string k = Parca(f.FullName, tam); List<FileInfo> g; if (!d.TryGetValue(k, out g)) d[k] = g = new List<FileInfo>(); g.Add(f); } catch { } return d.Values.Where(q => q.Count > 1).ToList(); }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SH { public IntPtr h; public uint is_; [MarshalAs(UnmanagedType.LPWStr)] public string k, y; public ushort b; public bool iptal; public IntPtr ad; [MarshalAs(UnmanagedType.LPWStr)] public string bas; } [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref SH s);
        public static bool CopeAt(string yol) { if (IntPtr.Size != 8 || new DriveInfo(Path.GetPathRoot(yol)).DriveType != DriveType.Fixed) return false; var s = new SH { is_ = 3, k = yol + "\0\0", b = 0x40 | 0x10 | 0x4 | 0x400 | 0x4000 }; return SHFileOperation(ref s) == 0 && !s.iptal && !File.Exists(yol); }
    }
    sealed class KopyaKutu : ListeKutu
    {
        volatile bool dur; bool mesgul; string kok = ""; readonly Button basla; public KopyaKutu() : base(D.T("KOPYA DOSYALAR"), 760, 560, D.T("Dosya"), 250, D.T("Boyut"), 80, D.T("Tarih"), 90, D.T("Klasör"), 280)
        {
            L.CheckBoxes = true; Baslar(); Dug(D.T("KAPAT"), 90, Close); Dug(D.T("ÇÖPE TAŞI"), 110, Sil); Dug(D.T("KLASÖRÜNÜ AÇ"), 130, () => { var f = Secili as FileInfo; if (f != null) Process.Start("explorer.exe", "/select,\"" + f.FullName + "\""); }); basla = Dug(D.T("KLASÖR SEÇ"), 120, Basla); Not = D.T("Bir klasör seçin; içindeki aynı dosyalar bulunur. İşaretlenenler çöp kutusuna gider, her gruptan en az biri kalır."); FormClosed += (a, e) => dur = true;
        }
        void Basla()
        {
            if (mesgul) { dur = true; return; } TopMost = false; using (var f = new FolderBrowserDialog { Description = D.T("Kopyaların aranacağı klasör") }) { var r = f.ShowDialog(this); TopMost = true; if (r != DialogResult.OK) return; kok = f.SelectedPath; } string w = Environment.GetFolderPath(Environment.SpecialFolder.Windows); if (w != "" && (kok.StartsWith(w, StringComparison.OrdinalIgnoreCase) || kok.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), StringComparison.OrdinalIgnoreCase))) { Not = D.T("Windows ve program klasörlerinde kopya silmek sorun çıkarır; başka klasör seçin."); return; }
            mesgul = true; dur = false; basla.Text = D.T("DURDUR"); L.Items.Clear(); List<List<FileInfo>> l = null; Arkada(() => l = Kopyalar.Bul(kok, 100000, Yaz_, () => dur), () => { mesgul = false; basla.Text = D.T("KLASÖR SEÇ"); if (l == null) return; L.BeginUpdate(); int g = 0; long b = 0; foreach (var t in l.Take(400)) { g++; for (int i = 0; i < t.Count; i++) { var x = Satir(t[i], t[i].Name, Dosyalar.Yazi(t[i].Length), t[i].LastWriteTime.ToString("dd.MM.yyyy"), t[i].DirectoryName); x.Name = g.ToString(); if (i == 0) x.ForeColor = Tema.L; } b += t[0].Length * (t.Count - 1); } L.EndUpdate(); Not = g == 0 ? D.T("Kopya dosya bulunmadı.") : D.F("{0} grup, {1} yer kazanılabilir. Parlak satır grubun en eskisidir. Silinecekleri işaretleyin.", g, Dosyalar.Yazi(b)); });
        }
        void Sil()
        {
            var l = L.CheckedItems.Cast<ListViewItem>().ToList(); if (l.Count == 0) { Not = D.T("Önce silinecek dosyaları işaretleyin."); return; } foreach (var g in l.GroupBy(q => q.Name)) if (g.Count() == L.Items.Cast<ListViewItem>().Count(q => q.Name == g.Key)) { Not = D.F("Bir grubun bütün kopyaları işaretli: {0}. En az birini bırakın.", g.First().Text); return; }
            long b = l.Sum(q => ((FileInfo)q.Tag).Length); TopMost = false; bool e = Kutu.Sor(D.T("KOPYALARI SİL"), D.F("{0} dosya ({1}) çöp kutusuna taşınsın mı? Çöp kutusundan geri alabilirsiniz.", l.Count, Dosyalar.Yazi(b)), D.T("TAŞI")); TopMost = true; if (!e) return; int n = 0; foreach (var i in l) { var f = (FileInfo)i.Tag; var y = new FileInfo(f.FullName); if (!y.Exists || y.Length != f.Length || y.LastWriteTimeUtc != f.LastWriteTimeUtc) continue; if (Kopyalar.CopeAt(f.FullName)) { n++; i.Remove(); } } Not = D.F("{0} dosya çöp kutusuna taşındı.", n) + (n < l.Count ? " " + D.F("{0} dosya kullanımda ya da değişmiş olduğu için bırakıldı.", l.Count - n) : "");
        }
    }

    // ---------- disk ne zaman dolar: günlük boş alanın eğilimi ----------
    public static class DiskTahmin
    {
        public static int Gun(List<KeyValuePair<DateTime, long>> l)   // -1: tahmin yok
        {
            l = l.Where(q => q.Key > l.Max(x => x.Key).AddDays(-30)).OrderBy(q => q.Key).ToList(); if (l.Count < 4 || (l[l.Count - 1].Key - l[0].Key).TotalDays < 4) return -1; double ox = l.Average(q => (q.Key - l[0].Key).TotalDays), oy = l.Average(q => (double)q.Value), a = 0, b = 0; foreach (var q in l) { double x = (q.Key - l[0].Key).TotalDays - ox; a += x * (q.Value - oy); b += x * x; } double e = b > 0 ? a / b : 0; if (e > -50e6) return -1; double g = l[l.Count - 1].Value / -e; return g > 730 ? -1 : Math.Max(1, (int)Math.Round(g));
        }
        public static Dictionary<string, int> Yaz(string dosya, DateTime bugun, IEnumerable<KeyValuePair<string, long>> disk)   // satır: gün|harf|boş
        {
            string g = bugun.ToString("yyyyMMdd"); var l = (File.Exists(dosya) ? File.ReadAllLines(dosya) : new string[0]).Select(q => q.Split('|')).Where(q => q.Length == 3 && string.CompareOrdinal(q[0], bugun.AddDays(-90).ToString("yyyyMMdd")) >= 0).ToList(); foreach (var d in disk) { l.RemoveAll(q => q[0] == g && q[1] == d.Key); l.Add(new[] { g, d.Key, d.Value.ToString(CultureInfo.InvariantCulture) }); } Inc.Atomik(dosya, string.Join("\n", l.Select(q => string.Join("|", q))) + "\n", new UTF8Encoding(false)); return l.GroupBy(q => q[1]).ToDictionary(q => q.Key, q => Gun(q.Select(x => new KeyValuePair<DateTime, long>(DateTime.ParseExact(x[0], "yyyyMMdd", CultureInfo.InvariantCulture), long.Parse(x[2], CultureInfo.InvariantCulture))).ToList()));
        }
    }

    // ---------- klasör yedeği: yalnız yeni ve değişen dosyaları kopyalar, hiçbir şeyi silmez ----------
    public sealed class YedekAyar
    {
        public List<string> Kaynak = new List<string>(); public string Hedef = "", Saat = "21:00", Son = ""; public bool Acik; public static YedekAyar Oku(string y) { var o = new YedekAyar(); if (File.Exists(y)) foreach (var s in File.ReadAllLines(y)) { int i = s.IndexOf('='); if (i < 0) continue; string k = s.Substring(0, i), v = s.Substring(i + 1); if (k == "kaynak") o.Kaynak.Add(v); else if (k == "hedef") o.Hedef = v; else if (k == /*k*/"saat") o.Saat = v; else if (k == "son") o.Son = v; else if (k == "acik") o.Acik = v == "1"; } return o; }
        public void Yaz(string y) { Inc.Atomik(y, string.Join("\n", Kaynak.Select(q => "kaynak=" + q)) + "\nhedef=" + Hedef + "\nsaat=" + Saat + "\nson=" + Son + "\nacik=" + (Acik ? "1" : "0") + "\n", new UTF8Encoding(false)); }
        public bool Zamani(DateTime n) { TimeSpan t; return Acik && Kaynak.Count > 0 && Hedef != "" && TimeSpan.TryParse(Saat, CultureInfo.InvariantCulture, out t) && n.TimeOfDay >= t && Son != n.ToString("yyyyMMdd"); }
    }
    public static class KlasorYedek
    {
        public static volatile bool Suruyor, Tamam; public static string Duz(string y) { return Path.GetFullPath(y).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar; }
        public static string Denetle(YedekAyar a) { if (a.Kaynak.Count == 0) return D.T("Yedeklenecek klasör ekleyin."); if (a.Hedef == "") return D.T("Yedeğin konacağı klasörü seçin."); foreach (var k in a.Kaynak) if (Duz(a.Hedef).StartsWith(Duz(k), StringComparison.OrdinalIgnoreCase) || Duz(k).StartsWith(Duz(a.Hedef), StringComparison.OrdinalIgnoreCase)) return D.T("Hedef ile kaynak iç içe olamaz: ") + k; if (!Directory.Exists(a.Hedef)) return D.T("Hedef klasör bulunamadı (disk takılı mı?): ") + a.Hedef; return ""; }
        public static string Yap(YedekAyar a, Action<string> bildir)
        {
            string h = Denetle(a); if (h != "") return h; if (Suruyor) return D.T("Yedekleme sürüyor."); Suruyor = true; Tamam = false; int yeni = 0, hata = 0, bak = 0; long bayt = 0; string eski = Path.Combine(a.Hedef, D.T("_Eski sürümler"), DateTime.Now.ToString("yyyy-MM-dd HHmm"));
            try
            {
                var adlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var k in a.Kaynak) { if (!Directory.Exists(k)) { hata++; continue; } string ad = new DirectoryInfo(k).Name.Replace(":", "").Trim('\\', '/'); if (ad == "") ad = "Disk"; string t = ad; for (int i = 2; !adlar.Add(t); i++) t = ad + " " + i; var y = new Stack<string>(); y.Push(""); while (y.Count > 0) { string alt = y.Pop(); DirectoryInfo d; FileInfo[] f; DirectoryInfo[] s; try { d = new DirectoryInfo(Path.Combine(k, alt)); f = d.GetFiles(); s = d.GetDirectories(); } catch { hata++; continue; } foreach (var x in s) if ((x.Attributes & FileAttributes.ReparsePoint) == 0) y.Push(Path.Combine(alt, x.Name)); string hk = Path.Combine(a.Hedef, t, alt);
                        foreach (var x in f) { if (++bak % 200 == 0) bildir(D.F("{0} dosyaya bakıldı, {1} kopyalandı", bak, yeni)); if (x.Name.StartsWith("~$")) continue; try { var c = new FileInfo(Path.Combine(hk, x.Name)); if (c.Exists && c.Length == x.Length && Math.Abs((c.LastWriteTimeUtc - x.LastWriteTimeUtc).TotalSeconds) <= 2) continue; Directory.CreateDirectory(hk); string g = c.FullName + ".tdr-yarim"; File.Copy(x.FullName, g, true); File.SetAttributes(g, FileAttributes.Normal); File.SetLastWriteTimeUtc(g, x.LastWriteTimeUtc); if (c.Exists) { string e = Path.Combine(eski, t, alt); Directory.CreateDirectory(e); File.Move(c.FullName, Path.Combine(e, x.Name)); } File.Move(g, c.FullName); yeni++; bayt += x.Length; } catch (IOException q) { hata++; try { File.Delete(Path.Combine(hk, x.Name + ".tdr-yarim")); } catch { } if ((q.HResult & 0xFFFF) == 0x70 || (q.HResult & 0xFFFF) == 0x27) return D.F("Hedef diskte yer kalmadı. {0} dosya kopyalandı.", yeni); } catch (UnauthorizedAccessException) { hata++; } } } }
                Tamam = true; return (yeni == 0 ? D.T("Yedek güncel, değişen dosya yok.") : D.F("{0} dosya yedeklendi ({1}).", yeni, Dosyalar.Yazi(bayt))) + (hata > 0 ? " " + D.F("{0} öğe okunamadı (açık ya da izinsiz).", hata) : "");
            }
            finally { Suruyor = false; }
        }
    }
    sealed class YedekKutu : ListeKutu
    {
        readonly string dosya; YedekAyar a; readonly Button ac; readonly Label bilgi; public YedekKutu(string dosya) : base(D.T("KLASÖR YEDEĞİ"), 660, 480, D.T("Yedeklenen klasörler"), 600)
        {
            this.dosya = dosya; a = YedekAyar.Oku(dosya); L.Bounds = new Rectangle(18, 68, 624, 222); bilgi = new Label { Bounds = new Rectangle(18, 300, 624, 44), ForeColor = Tema.Y }; Controls.Add(bilgi); Func<string, string> sec = b => { TopMost = false; try { using (var f = new FolderBrowserDialog { Description = b }) return f.ShowDialog(this) == DialogResult.OK ? f.SelectedPath : null; } finally { TopMost = true; } }; int x = 18; Action<string, int, Action> ust = (t, w, f) => { var b = Tema.Dugme(t, x, 352, w); x += w + 8; b.Click += (q, e) => f(); Controls.Add(b); };
            ust(D.T("KLASÖR EKLE"), 120, () => { string y = sec(D.T("Yedeklenecek klasör")); if (y != null && !a.Kaynak.Contains(y, StringComparer.OrdinalIgnoreCase)) { a.Kaynak.Add(y); Kaydet(); } }); ust(D.T("LİSTEDEN ÇIKAR"), 140, () => { if (Secili != null) { a.Kaynak.Remove((string)Secili); Kaydet(); } }); ust(D.T("HEDEF SEÇ"), 110, () => { string y = sec(D.T("Yedeğin konacağı klasör (başka bir disk önerilir)")); if (y != null) { a.Hedef = y; Kaydet(); } }); ust(D.T("SAAT"), 80, () => { TopMost = false; string y = Kutu.Yaz(D.T("YEDEK SAATİ"), D.T("Her gün saat kaçta yedeklensin? (örnek 21:30)"), a.Saat); TopMost = true; TimeSpan t; if (y == null) return; if (Regex.IsMatch(y, @"^\d{1,2}:\d{2}$") && TimeSpan.TryParse(y, CultureInfo.InvariantCulture, out t) && t.TotalHours < 24) { a.Saat = t.ToString(@"hh\:mm"); Kaydet(); } else Not = D.T("Saat 21:30 biçiminde yazılmalı."); });
            Dug(D.T("KAPAT"), 90, Close); Dug(D.T("ŞİMDİ YEDEKLE"), 130, Simdi); ac = Dug("", 180, () => { string h = a.Acik ? "" : KlasorYedek.Denetle(a); if (h != "") { Not = h; return; } a.Acik = !a.Acik; Kaydet(); }); Goster(); Not = D.T("Yalnız yeni ve değişen dosyalar kopyalanır. Eski hallerini _Eski sürümler klasöründe saklar, hiçbir şey silmez.");
        }
        void Kaydet() { a.Yaz(dosya); Goster(); string h = KlasorYedek.Denetle(a); Not = h == "" ? D.T("Kaydedildi.") : h; }
        void Goster() { L.Items.Clear(); foreach (var k in a.Kaynak) Satir(k, k); bilgi.Text = D.T("Hedef: ") + (a.Hedef == "" ? D.T("seçilmedi") : a.Hedef) + "\n" + D.F("Her gün {0}", a.Saat) + (a.Son == "" ? "" : D.T(", son yedek ") + a.Son.Substring(6, 2) + "." + a.Son.Substring(4, 2) + "." + a.Son.Substring(0, 4)); ac.Text = a.Acik ? D.T("OTOMATİK: AÇIK") : D.T("OTOMATİK: KAPALI"); }
        void Simdi() { string s = ""; Not = D.T("Yedekleniyor..."); Arkada(() => s = KlasorYedek.Yap(a, Yaz_), () => { if (KlasorYedek.Tamam) { a = YedekAyar.Oku(dosya); a.Son = DateTime.Now.ToString("yyyyMMdd"); a.Yaz(dosya); Goster(); } Not = s; }); }
    }

    // ---------- haftalık rapor ----------
    public static class Hafta
    {
        public sealed class Gun { public string T; public double Dk, Cpu, Gpu; public long Inen, Giden; } static long[] onceki; public static readonly object K = new object();
        public static List<Gun> Oku(string y) { var o = new List<Gun>(); if (File.Exists(y)) foreach (var s in File.ReadAllLines(y)) { var p = s.Split('|'); if (p.Length != 6) continue; try { var c = CultureInfo.InvariantCulture; o.Add(new Gun { T = p[0], Dk = double.Parse(p[1], c), Inen = long.Parse(p[2], c), Giden = long.Parse(p[3], c), Cpu = double.Parse(p[4], c), Gpu = double.Parse(p[5], c) }); } catch { } } return o; }
        public static void Ekle(string y, DateTime t, double dk, long inen, long giden, double cpu, double gpu) { var l = Oku(y); string g = t.ToString("yyyyMMdd"); var x = l.FirstOrDefault(q => q.T == g); if (x == null) l.Add(x = new Gun { T = g }); x.Dk += dk; x.Inen += inen; x.Giden += giden; x.Cpu = Math.Max(x.Cpu, cpu); x.Gpu = Math.Max(x.Gpu, gpu); var c = CultureInfo.InvariantCulture; Inc.Atomik(y, string.Join("\n", l.OrderBy(q => q.T).Skip(Math.Max(0, l.Count - 60)).Select(q => string.Join("|", q.T, q.Dk.ToString("0.#", c), q.Inen.ToString(c), q.Giden.ToString(c), q.Cpu.ToString("0", c), q.Gpu.ToString("0", c)))) + "\n", new UTF8Encoding(false)); }
        public static void Dinle(string y, DateTime t, string ad, double dk) { string g = t.ToString("yyyyMMdd"), sinir = t.AddDays(-14).ToString("yyyyMMdd"); ad = ad.Replace("|", "/"); var l = (File.Exists(y) ? File.ReadAllLines(y) : new string[0]).Select(q => q.Split('|')).Where(q => q.Length == 3 && string.CompareOrdinal(q[0], sinir) >= 0).ToList(); var x = l.FirstOrDefault(q => q[0] == g && q[2] == ad); if (x == null) l.Add(x = new[] { g, "0", ad }); x[1] = (double.Parse(x[1], CultureInfo.InvariantCulture) + dk).ToString("0.#", CultureInfo.InvariantCulture); Inc.Atomik(y, string.Join("\n", l.Select(q => string.Join("|", q))) + "\n", new UTF8Encoding(false)); }
        public static List<KeyValuePair<string, double>> EnCok(string y, DateTime t, int n) { string s = t.AddDays(-6).ToString("yyyyMMdd"); return (File.Exists(y) ? File.ReadAllLines(y) : new string[0]).Select(q => q.Split('|')).Where(q => q.Length == 3 && string.CompareOrdinal(q[0], s) >= 0).GroupBy(q => q[2]).Select(q => new KeyValuePair<string, double>(q.Key, q.Sum(x => double.Parse(x[1], CultureInfo.InvariantCulture)))).OrderByDescending(q => q.Value).Take(n).ToList(); }
        public static long[] Ag() { long a = 0, b = 0; foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel) try { var p = n.GetIPProperties(); if (p.GatewayAddresses.Count == 0) continue; var s = n.GetIPv4Statistics(); a += s.BytesReceived; b += s.BytesSent; } catch { } long[] o = onceki, y = { a, b }; onceki = y; return o == null || a < o[0] || b < o[1] ? new long[] { 0, 0 } : new[] { a - o[0], b - o[1] }; }
    }
    sealed class HaftaKutu : Kutu
    {
        public HaftaKutu(List<Hafta.Gun> g, List<KeyValuePair<string, double>> m, int kesinti) : base(620, 470, D.T("HAFTALIK RAPOR"))
        {
            var tr = D.K; var l = Enumerable.Range(0, 7).Select(i => DateTime.Today.AddDays(i - 6)).Select(t => new { t, g = g.FirstOrDefault(q => q.T == t.ToString("yyyyMMdd")) ?? new Hafta.Gun() }).ToList(); double en = Math.Max(1, l.Max(q => q.g.Dk)); var k = Tema.Dugme(D.T("KAPAT"), 512, 424, 90); k.Click += (a, e) => Close(); Controls.Add(k);
            Paint += (a, e) => { var c = e.Graphics; c.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; using (var f = Tema.F(9)) using (var fb = Tema.F(13, true)) using (var y = new SolidBrush(Tema.Y)) using (var v = new SolidBrush(Tema.V)) using (var lb = new SolidBrush(Tema.L)) { var or = new StringFormat { Alignment = StringAlignment.Center }; for (int i = 0; i < 7; i++) { int x = 30 + i * 82; float h = (float)(l[i].g.Dk / en * 96); c.FillRectangle(v, x, 176 - h, 54, h); c.FillRectangle(lb, x, 176 - h, 54, 2); c.DrawString((l[i].g.Dk / 60).ToString("0.0", CultureInfo.InvariantCulture) + " " + D.T("sa"), f, y, x + 27, 158 - h, or); c.DrawString(l[i].t.ToString("dddd", tr), f, lb, x + 27, 182, or); }
                    var t = new[] { new[] { D.T("AÇIK KALDI"), (l.Sum(q => q.g.Dk) / 60).ToString("0") + " " + D.T("saat") }, new[] { D.T("İNDİRİLEN"), Dosyalar.Yazi(l.Sum(q => q.g.Inen)) }, new[] { D.T("GÖNDERİLEN"), Dosyalar.Yazi(l.Sum(q => q.g.Giden)) }, new[] { D.T("EN SICAK İŞLEMCİ"), l.Max(q => q.g.Cpu) > 0 ? l.Max(q => q.g.Cpu).ToString("0") + " °C" : "-" }, new[] { D.T("KESİNTİ"), kesinti.ToString() } }; for (int i = 0; i < 5; i++) { c.DrawString(t[i][0], f, v, 30 + i * 116, 214); c.DrawString(t[i][1], fb, y, 28 + i * 116, 230); }
                    c.DrawString(D.T("EN ÇOK DİNLENENLER"), f, v, 30, 276); if (m.Count == 0) c.DrawString(D.T("Henüz kayıt yok; müzik çaldıkça burada birikir."), f, y, 30, 298); for (int i = 0; i < m.Count; i++) { c.DrawString((i + 1) + ". " + m[i].Key, f, y, new RectangleF(30, 298 + i * 22, 460, 18), new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }); c.DrawString(m[i].Value.ToString("0") + " " + D.T("dk"), f, lb, 590, 298 + i * 22, new StringFormat { Alignment = StringAlignment.Far }); } } };
        }
    }
}
