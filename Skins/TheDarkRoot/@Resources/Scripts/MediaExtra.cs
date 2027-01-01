// Oynatıcının ek işleri: şarkı sözleri, altyazı, film bilgisi, geçmiş, favoriler, radyo, uyku zamanlayıcısı, film modu, kapak rengi
// İnternete yalnız şunlar çıkar: lrclib.net (çalan şarkının adı), radio-browser.info (istasyon listesi), dinlediğiniz radyonun kendi adresi, Wikipedia ya da anahtarınız varsa themoviedb.org (açılan filmin adı).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace TDR
{
    public static class Metin   // yalnız metin işleri, ayrıca sınanır
    {
        // "Sanatçı - Şarkı (Official Video) [4K]" -> sanatçı, şarkı
        public static string[] Sarki(string baslik, string sanatci)
        {
            string t = Regex.Replace(baslik ?? "", @"\s*[\(\[][^\)\]]*(?:official|video|audio|lyric|clip|klip|remaster|visuali[sz]er|4k|hd|mv|live|canlı|akustik|sözleri)[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase).Trim(); string a = Regex.Replace(sanatci ?? "", @"(?:\s*-\s*Topic|VEVO)$", "", RegexOptions.IgnoreCase).Trim();
            t = Regex.Replace(t, @"\s*\|.*$", "").Trim(); int i = t.IndexOf(" - "); if (i > 0) { string s = t.Substring(0, i).Trim(), p = t.Substring(i + 3).Trim(); if (a == "" || !Ayni(s, p, a)) a = s; t = p; } return new[] { a, t };
        }
        static bool Ayni(string s, string p, string a) { return string.Equals(s, a, StringComparison.OrdinalIgnoreCase); }
        public static List<KeyValuePair<int, string>> Lrc(string s)
        {
            var l = new List<KeyValuePair<int, string>>(); foreach (var y in (s ?? "").Split('\n')) { var m = Regex.Matches(y, @"\[(\d+):(\d+(?:\.\d+)?)\]"); if (m.Count == 0) continue; string t = Regex.Replace(y, @"\[[^\]]*\]", "").Trim(); foreach (Match k in m) l.Add(new KeyValuePair<int, string>((int)((int.Parse(k.Groups[1].Value) * 60 + double.Parse(k.Groups[2].Value, CultureInfo.InvariantCulture)) * 1000), t)); } return l.OrderBy(q => q.Key).ToList();
        }
        public sealed class Alt { public double Bas, Son; public string Yazi; }
        public static List<Alt> Srt(string s)
        {
            var l = new List<Alt>(); foreach (var b in Regex.Split((s ?? "").Replace("\r", ""), @"\n\s*\n")) { var m = Regex.Match(b, @"(\d+):(\d+):(\d+)[,.](\d+)\s*-->\s*(\d+):(\d+):(\d+)[,.](\d+)[^\n]*\n([\s\S]+)"); if (!m.Success) continue; Func<int, double> n = i => double.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture); string t = Regex.Replace(m.Groups[9].Value, @"<[^>]+>|\{[^}]+\}", "").Trim(); if (t != "") l.Add(new Alt { Bas = n(1) * 3600 + n(2) * 60 + n(3) + n(4) / 1000, Son = n(5) * 3600 + n(6) * 60 + n(7) + n(8) / 1000, Yazi = t }); } return l;
        }
        public static string Coz(byte[] b) { if (b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB) return Encoding.UTF8.GetString(b, 3, b.Length - 3); if (b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2); try { return new UTF8Encoding(false, true).GetString(b); } catch (ArgumentException) { return Encoding.GetEncoding(1254).GetString(b); } }
        public static string Temiz(string s) { return Regex.Replace(s ?? "", @"[\x00-\x1f|]", " ").Trim(); }
    }

    public static class Yayin   // radyoda çalan parçanın adı (ICY üst verisi); istasyon göndermiyorsa null
    {
        public static string Ayikla(byte[] b)
        {
            string t; try { t = new UTF8Encoding(false, true).GetString(b); } catch (ArgumentException) { t = Encoding.GetEncoding(1254).GetString(b); }
            var m = Regex.Match(t, @"StreamTitle='(.*?)';", RegexOptions.Singleline); if (!m.Success) return ""; t = WebUtility.HtmlDecode(m.Groups[1].Value).Trim(' ', '-', '\0', '\r', '\n'); return t.Length < 3 || Regex.IsMatch(t, @"^https?://|^unknown$|^advert", RegexOptions.IgnoreCase) ? "" : t.Length > 120 ? t.Substring(0, 120) : t;
        }
        static string Oku(Stream s, int ara) { var b = new byte[8192]; int k = ara; while (k > 0) { int n = s.Read(b, 0, Math.Min(b.Length, k)); if (n <= 0) return ""; k -= n; } int u = s.ReadByte() * 16; if (u <= 0) return ""; var v = new byte[u]; int i = 0; while (i < u) { int n = s.Read(v, i, u - i); if (n <= 0) break; i += n; } return Ayikla(v); }
        public static string Parca(string u)
        {
            int ara; try { var r = (HttpWebRequest)WebRequest.Create(u); r.Timeout = r.ReadWriteTimeout = 12000; r.UserAgent = "TDRainmeter/1.0"; r.Headers["Icy-MetaData"] = "1"; using (var y = r.GetResponse()) { try { if (!int.TryParse(y.Headers["icy-metaint"], out ara) || ara < 1 || ara > 1000000) return null; using (var s = y.GetResponseStream()) { string t = Oku(s, ara); r.Abort(); return t; } } finally { r.Abort(); } } } catch (WebException x) { if (x.Status != WebExceptionStatus.ServerProtocolViolation) throw; }
            var a = new Uri(u); if (a.Scheme != "http") return null; using (var c = new System.Net.Sockets.TcpClient())   // eski yayın sunucuları "ICY 200 OK" ile başlar
            {
                c.SendTimeout = c.ReceiveTimeout = 12000; c.Connect(a.Host, a.Port); var s = c.GetStream(); var g = Encoding.ASCII.GetBytes("GET " + a.PathAndQuery + " HTTP/1.0\r\nHost: " + a.Host + "\r\nUser-Agent: TDRainmeter/1.0\r\nIcy-MetaData: 1\r\n\r\n"); s.Write(g, 0, g.Length); var h = new StringBuilder(); while (h.Length < 8000 && !h.ToString().EndsWith("\r\n\r\n")) { int q = s.ReadByte(); if (q < 0) return null; h.Append((char)q); } var m = Regex.Match(h.ToString(), @"(?im)^icy-metaint:\s*(\d+)"); return m.Success && int.TryParse(m.Groups[1].Value, out ara) && ara > 0 && ara <= 1000000 ? Oku(s, ara) : null;
            }
        }
    }

    sealed class Altyazi : Form   // filmin üstündeki yazı; tıklamaları geçirir
    {
        static FontFamily Aile() { try { return new FontFamily("Segoe UI"); } catch (ArgumentException) { return new FontFamily(System.Drawing.Text.GenericFontFamilies.SansSerif); } }
        string t = ""; static readonly Color Bos = Color.FromArgb(1, 1, 1);
        public Altyazi() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Bos; TransparencyKey = Bos; Text = D.T("TDRainmeter Altyazı"); Bounds = new Rectangle(-4000, -4000, 10, 10); DoubleBuffered = true; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80 | 0x08000000 | 0x80000 | 0x20; return p; } }
        public void Yaz(string s) { if (s == t) return; t = s; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (t == "") return; var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float b = Math.Max(11, Width / 26f); using (var y = new GraphicsPath()) using (var f = Aile()) using (var k = new Pen(Color.Black, Math.Max(2.5f, b / 6)) { LineJoin = LineJoin.Round }) using (var d = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Far }) { y.AddString(t, f, (int)FontStyle.Bold, b, new RectangleF(6, 0, Width - 12, Height - 4), d); g.DrawPath(k, y); g.FillPath(Brushes.White, y); }
        }
    }

    public static partial class Medya
    {
        // ---------- çalan parçayı izler; döndürdüğü komutu köprü o kaynağa uygular
        static string izlenen = ""; static DateTime izAn; static double calinan; static bool yazildi; static volatile string renk = "", kapakSon = ""; static DateTime uyku = DateTime.MinValue; static readonly object is_ = new object(); static Thread isci; static string[] simdi_;
        public static string KapakRengi { get { return renk; } }
        public static int UykuKalan { get { return uyku == DateTime.MinValue ? 0 : Math.Max(1, (int)Math.Ceiling((uyku - DateTime.UtcNow).TotalMinutes)); } }
        public static bool Sinema { get { return sinema; } }
        static volatile bool favori; public static bool Favori { get { return favori; } }
        public static string Ayarlar = "";   // Settings klasörü (köprü verir)
        static string Yol_(string s) { return Path.Combine(Klasor, s); }
        static void Dosya_(string ad, string t) { Inc.Atomik(Yol_(ad), t, new UTF8Encoding(false)); }

        public static string Izle(string id, string ad, string baslik, string sanatci, string album, string durum, double sure, string tur, string kapak, string adres)
        {
            D.Bak();   // dil panelden değişmiş olabilir
            if (uyku != DateTime.MinValue && DateTime.UtcNow >= uyku) { uyku = DateTime.MinValue; if (durum == "PLAYING") return "playpause"; }
            if (kapak != kapakSon) { kapakSon = kapak ?? ""; string k = kapakSon; Is("renk", () => { var c = k != "" && File.Exists(k) ? Boya.Baskin(k) : Color.Empty; renk = c.IsEmpty ? "" : Boya.Metin(c); }); }
            string y = id + "|" + baslik + "|" + sanatci; if (y != izlenen)
            {
                izlenen = y; calinan = 0; yazildi = false; izAn = DateTime.UtcNow; if (string.IsNullOrEmpty(baslik)) { simdi_ = null; favori = false; Dosya_("lyrics.txt", ""); Dosya_("film.txt", ""); return ""; }
                if (id == "dosya") adres = Oynatici.Adres; simdi_ = new[] { tur == "video" ? "film" : /*k*/"müzik", baslik, sanatci, ad, adres ?? "" }; favori = Satirlar("favorites.txt").Any(q => Ayni(q, simdi_)); Dosya_("lyrics.txt", ""); Dosya_("film.txt", "");
                string b = baslik, s = sanatci, l = album; if (tur == "music" && ad != "RADYO") Is(D.T("söz"), () => Soz(y, b, s, l, sure)); else if (tur == "video" && !(ad ?? "").Contains("YouTube")) Is("film", () => FilmBilgi(y, b));
            }
            var an = DateTime.UtcNow; if (durum == "PLAYING") calinan += Math.Min(2, (an - izAn).TotalSeconds); izAn = an;
            if (!yazildi && calinan > 20 && simdi_ != null) { yazildi = true; var x = simdi_; Is(D.T("geçmiş"), () => { var g = Satirlar("history.txt"); g.RemoveAll(q => Ayni(q, x)); g.Insert(0, Satir(x)); Dosya_("history.txt", string.Join("\n", g.Take(60)) + "\n"); }); }
            return "";
        }
        static readonly Queue<KeyValuePair<string, Action>> sira_ = new Queue<KeyValuePair<string, Action>>();
        static void Is(string ad, Action a) { lock (is_) { sira_.Enqueue(new KeyValuePair<string, Action>(ad, a)); if (isci == null) { isci = new Thread(() => { while (!bitti) { KeyValuePair<string, Action> k; lock (is_) k = sira_.Count > 0 ? sira_.Dequeue() : default(KeyValuePair<string, Action>); if (k.Value == null) { Thread.Sleep(80); continue; } try { k.Value(); } catch (Exception x) { Not(k.Key, x); } } }) { IsBackground = true, Name = "TDR ek" }; isci.Start(); } } }
        static List<string> Satirlar(string f) { try { return File.ReadAllLines(Yol_(f), Encoding.UTF8).Where(q => q.Contains("|")).ToList(); } catch { return new List<string>(); } }
        static string Satir(string[] x) { return string.Join("|", x.Select(Metin.Temiz)); }
        static bool Ayni(string satir, string[] x) { var p = satir.Split('|'); return p.Length > 2 && p[1] == Metin.Temiz(x[1]) && p[2] == Metin.Temiz(x[2]); }

        // ---- sözler
        static void Soz(string anahtar, string baslik, string sanatci, string album, double sure)
        {
            var p = Metin.Sarki(baslik, sanatci); string ham = "", duz = "";
            try { var o = Ag.Json(Ag.Al("https://lrclib.net/api/get?track_name=" + Uri.EscapeDataString(p[1]) + "&artist_name=" + Uri.EscapeDataString(p[0]) + "&album_name=" + Uri.EscapeDataString(album ?? "") + "&duration=" + (int)sure)); ham = Ag.Metin(o, "syncedLyrics"); duz = Ag.Metin(o, "plainLyrics"); } catch (WebException) { }
            if (ham == "") { var l = Ag.Json(Ag.Al("https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(p[1]) + (p[0] == "" ? "" : "&artist_name=" + Uri.EscapeDataString(p[0])))) as object[]; if (l != null) { var u = l.Where(q => sure <= 0 || Math.Abs(Ag.Sayi(q, "duration") - sure) < 12).ToList(); var e = u.FirstOrDefault(q => Ag.Metin(q, "syncedLyrics") != "") ?? u.FirstOrDefault(); if (e != null) { ham = Ag.Metin(e, "syncedLyrics"); if (duz == "") duz = Ag.Metin(e, "plainLyrics"); } } }
            if (anahtar != izlenen) return; var s = Metin.Lrc(ham); Dosya_("lyrics.txt", s.Count > 0 ? "S\n" + string.Join("\n", s.Select(q => q.Key + "|" + Metin.Temiz(q.Value))) + "\n" : duz != "" ? "D\n" + string.Join("\n", duz.Split('\n').Select(q => "0|" + Metin.Temiz(q))) + "\n" : "Y\n");
        }

        // ---- film bilgisi: anahtar varsa TMDB (puan da gelir), yoksa Vikipedi
        static void FilmBilgi(string anahtar, string ad)
        {
            var m = Regex.Match(ad, @"^(.*?)\s*\(((?:19|20)\d\d)\)$"); string t = m.Success ? m.Groups[1].Value : Regex.Replace(ad, @"\s+S\d\dE\d+$", ""), yil = m.Success ? m.Groups[2].Value : ""; bool dizi = t != ad && !m.Success; string baslik = t, puan = "", konu = "", afis = "", y = yil, k; Inc.Oku(Path.Combine(Ayarlar, "Behavior.inc")).TryGetValue("TmdbAnahtar", out k);
            if (!string.IsNullOrEmpty(k)) { var o = Ag.Json(Ag.Al("https://api.themoviedb.org/3/search/" + (dizi ? "tv" : "movie") + "?language=" + (D.En ? "en-US" : "tr-TR") + "&api_key=" + Uri.EscapeDataString(k) + "&query=" + Uri.EscapeDataString(t) + (yil != "" ? "&year=" + yil : ""))); if (Ag.Yol(o, "results.0") != null) { baslik = Ag.Metin(o, dizi ? "results.0.name" : "results.0.title"); double v = Ag.Sayi(o, "results.0.vote_average"); puan = v > 0 ? v.ToString("0.0", CultureInfo.InvariantCulture) : ""; konu = Ag.Metin(o, "results.0.overview"); string p = Ag.Metin(o, "results.0.poster_path"); afis = p != "" ? "https://image.tmdb.org/t/p/w342" + p : ""; string g = Ag.Metin(o, dizi ? "results.0.first_air_date" : "results.0.release_date"); if (g.Length > 3) y = g.Substring(0, 4); } }
            if (konu == "") foreach (var dil in D.En ? new[] { "en", "tr" } : new[] { "tr", "en" })
            {
                var o = Ag.Json(Ag.Al("https://" + dil + ".wikipedia.org/w/api.php?action=query&format=json&formatversion=2&generator=search&gsrlimit=1&prop=extracts%7Cpageimages&exintro=1&explaintext=1&piprop=thumbnail&pithumbsize=342&gsrsearch=" + Uri.EscapeDataString(t + " " + yil + " " + (dizi ? "dizi series" : dil == "tr" ? "film" : "film movie"))));
                konu = Ag.Metin(o, "query.pages.0.extract"); string bs = Ag.Metin(o, "query.pages.0.title"); if (konu == "" || !Benzer(bs, t)) { konu = ""; continue; } if (afis == "") afis = Ag.Metin(o, "query.pages.0.thumbnail.source"); break;
            }
            string yol = ""; if (afis != "") try { var b = Indir(afis); if (b.Length > 500) { yol = Yol_("poster_" + (DateTime.UtcNow.Ticks % 4) + (b[0] == 0x89 ? ".png" : ".jpg")); File.WriteAllBytes(yol, b); } } catch (Exception x) { Not(D.T("afiş"), x); }
            if (anahtar != izlenen) return; konu = Regex.Replace(konu, @"\s+", " "); if (konu.Length > 420) konu = konu.Substring(0, 417) + "..."; Dosya_("film.txt", konu == "" && yol == "" ? "yok=1\n" : "title=" + Metin.Temiz(baslik) + "\nyear=" + y + "\nrating=" + puan + "\nposter=" + yol + "\nabout=" + Metin.Temiz(konu) + "\n");
        }
        public static bool Benzer(string a, string b) { Func<string, string> s = q => Regex.Replace((q ?? "").ToLowerInvariant(), @"\([^)]*\)|[^\p{L}\p{Nd}]", ""); string x = s(a), y = s(b); return x != "" && y != "" && (x.Contains(y) || y.Contains(x)); }
        // gösterilen parçanın kapağı: arkada iner, ilk adres olmazsa yedeği denenir; yeni istek eskisini geçersiz kılar
        static string kapakIstek = ""; static int kapakNo; static readonly object kapakKilit = new object(); public static volatile string KapakYolu = "";
        public static void KapakIste(string klasor, string u, string yedek)
        {
            lock (kapakKilit) { kapakIstek = u; KapakYolu = ""; }
            if (!u.StartsWith("https://")) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                foreach (var a in new[] { u, yedek })
                {
                    if (string.IsNullOrEmpty(a)) continue;
                    try
                    {
                        byte[] b; using (var w = new WebClient()) { w.Headers["Accept"] = "image/jpeg,image/png"; w.Headers["User-Agent"] = "Mozilla/5.0"; b = w.DownloadData(a); }
                        if (b.Length <= 200 || b.Length >= 8 << 20) continue;
                        lock (kapakKilit) { if (kapakIstek != u) return; string f = Path.Combine(klasor, "cover_" + (kapakNo = 1 - kapakNo) + (b[0] == 0x89 ? ".png" : ".jpg")); File.WriteAllBytes(f, b); KapakYolu = f; }
                        return;
                    }
                    catch { }
                }
            });
        }
        static byte[] Indir(string u) { using (var w = new WebClient()) { w.Headers["User-Agent"] = "TDRainmeter/1.0 (Rainmeter skin)"; return w.DownloadData(u); } }

        // ---- radyo: Türkiye'nin en çok dinlenen istasyonları (radio-browser.info), haftada bir yenilenir
        static void RadyoListe(bool zorla)
        {
            string f = Yol_("radio.txt"); if (!zorla && File.Exists(f) && new FileInfo(f).Length > 50 && (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalDays < 7) return; string u; Inc.Oku(Path.Combine(Ayarlar, "Player.inc")).TryGetValue("RadyoUlke", out u); if (!Regex.IsMatch(u ?? "", "^[A-Za-z]{2}$")) u = "TR";
            Exception son = null; foreach (var s in new[] { "de1", "de2", "fi1" }) try
            {
                var l = Ag.Json(Ag.Al("https://" + s + ".api.radio-browser.info/json/stations/bycountrycodeexact/" + u.ToUpperInvariant() + "?hidebroken=true&order=clickcount&reverse=true&limit=80")) as object[]; if (l == null) continue; var g = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var r = l.Where(q => Ag.Metin(q, "hls") != "1" && Regex.IsMatch(Ag.Metin(q, "codec"), "^(MP3|AAC\\+?)$")).Select(q => new[] { "radyo", Metin.Temiz(Ag.Metin(q, "name")), Metin.Temiz(Ag.Metin(q, "tags")).Split(',')[0], "RADYO", Ag.Metin(q, "url_resolved") }).Where(q => q[1] != "" && q[4].StartsWith("http") && g.Add(q[1])).Take(40).Select(Satir).ToList(); if (r.Count > 0) { Dosya_("radio.txt", string.Join("\n", r) + "\n"); return; }
            } catch (Exception x) { son = x; }
            if (son != null) throw son;
        }

        // ---- listeler ve düğmeler: "list history 2", "fav", "favdel 3", "radio load", "sleep 30", "cinema", "subs"
        static bool Ek(string k)
        {
            var p = k.Split(' '); if (p[0] == "list" && p.Length == 3) { var l = Satirlar(p[1] + ".txt"); int i = int.Parse(p[2]) - 1; if (i < 0 || i >= l.Count) return true; var s = l[i].Split('|'); if (s.Length < 5) return true; string u = s[4]; if (s[0] == "radyo") { arac.BeginInvoke((Action)(() => Oynatici.Radyo(l.Where(q => q.StartsWith("radyo|")).ToList(), l[i]))); return true; } if (u.StartsWith("http")) { if (Regex.IsMatch(u, @"^https://(?:www|music)\.youtube\.com/")) System.Diagnostics.Process.Start(u); } else if (u != "" && File.Exists(u)) arac.BeginInvoke((Action)(() => { try { Oynatici.Komut("file " + u); } catch (Exception x) { Not("dosya", x); } })); return true; }
            if (k == "fav") { var x = simdi_; if (x == null) return true; var l = Satirlar("favorites.txt"); if (l.RemoveAll(q => Ayni(q, x)) == 0) { l.Insert(0, Satir(x)); favori = true; } else favori = false; Dosya_("favorites.txt", string.Join("\n", l.Take(60)) + "\n"); return true; }
            if (k == "radio load") { Is("radyo", () => RadyoListe(false)); return true; }
            if (p[0] == "sleeptimer") { int d = int.Parse(p[1]); uyku = d <= 0 ? DateTime.MinValue : DateTime.UtcNow.AddMinutes(d); return true; }
            if (k == "cinema") { arac.BeginInvoke((Action)SinemaDegis); return true; } if (k == "subs") { altAcik = !altAcik; return true; } return false;
        }

        // ---- film modu: ekran kararır, yalnız panel kalır
        static volatile bool sinema; static Form karartma; static volatile bool altAcik = true;
        static void SinemaDegis()
        {
            if (sinema) { sinema = false; if (karartma != null) { karartma.Close(); karartma = null; } return; } var e = SystemInformation.VirtualScreen; karartma = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, BackColor = Color.Black, Opacity = .94, TopMost = true, Bounds = e, Text = D.T("TDRainmeter Film Modu"), KeyPreview = true, Cursor = Cursors.Hand };
            W.RECT r; var k = Kabuk(); if (k != IntPtr.Zero && W.GetWindowRect(k, out r)) { var b = new Region(new Rectangle(0, 0, e.Width, e.Height)); b.Exclude(new Rectangle(r.L - e.X, r.T - e.Y, r.R - r.L, r.B - r.T)); karartma.Region = b; }
            karartma.Click += (a, b) => { if (sinema) SinemaDegis(); }; karartma.KeyDown += (a, b) => { if (b.KeyCode == Keys.Escape && sinema) SinemaDegis(); }; karartma.Show(); karartma.Activate(); sinema = true;
        }
    }
}
