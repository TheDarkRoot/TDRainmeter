// TDRainmeter qBot köprüsü: qBot WebUI'den verileri okur, paneldeki düğmelerin işlerini yapar. qBotBridge.ps1 bu kodu çalıştırır.
// Yalnız Islemler() içindeki sabit işleri yapar; silme işlemi yoktur, program indirmez ve indirilen hiçbir şeyi çalıştırmaz.
// Adres, parola ve oturum %LOCALAPPDATA%\TDqBot içindedir; depoya hiç girmez. Parola ve oturum Windows hesabına bağlı şifrelenir (DPAPI).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace TDR
{
    // ---------- qBot bağlantısı: adrese istek gönderir, oturum çerezlerini tutar ----------
    public static class Kasa   // Windows hesabına bağlı şifreleme (DPAPI); PowerShell'in ConvertFrom-SecureString biçimiyle aynıdır, eski kayıtlar açılır
    {
        static string Kapat(byte[] b) { var s = new StringBuilder(); foreach (var x in ProtectedData.Protect(b, null, DataProtectionScope.CurrentUser)) s.Append(x.ToString("x2")); Array.Clear(b, 0, b.Length); return s.ToString(); }
        public static string Sifrele(string duz) { return Kapat(Encoding.Unicode.GetBytes(duz)); }
        public static string Sifrele(System.Security.SecureString s)
        {
            var b = new byte[s.Length * 2]; IntPtr p = System.Runtime.InteropServices.Marshal.SecureStringToGlobalAllocUnicode(s);
            try { System.Runtime.InteropServices.Marshal.Copy(p, b, 0, b.Length); } finally { System.Runtime.InteropServices.Marshal.ZeroFreeGlobalAllocUnicode(p); }
            return Kapat(b);
        }
        public static string Coz(string h)
        {
            h = h.Trim(); var b = new byte[h.Length / 2]; for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(h.Substring(i * 2, 2), 16);
            return Encoding.Unicode.GetString(ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser));
        }
    }
    public sealed class QBaglanti
    {
        readonly Uri kok; readonly CookieContainer kutu = new CookieContainer(); public string Metin = "";
        static QBaglanti() { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; ServicePointManager.Expect100Continue = false; }
        public QBaglanti(string adres) { kok = new Uri(adres); }
        public static bool EvAgi(Uri u) { return u.Host == "localhost" || Regex.IsMatch(u.Host, @"^(127\.|10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.)"); }
        // Yanıt kodunu döndürür, gövde Metin'de kalır. Sunucuya ulaşılamazsa hata fırlatır.
        public int Istek(string yontem, string yol, string govde, int ms)
        {
            var r = (HttpWebRequest)WebRequest.Create(new Uri(kok, "/ui/api/" + yol)); r.Method = yontem; r.Timeout = r.ReadWriteTimeout = ms; r.AllowAutoRedirect = false; r.CookieContainer = kutu;
            r.UserAgent = "TDRainmeter"; r.AutomaticDecompression = DecompressionMethods.GZip; r.Headers.Add("X-QBot", "1"); if (EvAgi(kok)) r.Proxy = null;
            if (!string.IsNullOrEmpty(govde)) { var b = Encoding.UTF8.GetBytes(govde); r.ContentType = "application/json"; r.ContentLength = b.Length; using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length); }
            HttpWebResponse y; try { y = (HttpWebResponse)r.GetResponse(); } catch (WebException x) { y = x.Response as HttpWebResponse; if (y == null) throw; }
            using (y) using (var o = new StreamReader(y.GetResponseStream(), Encoding.UTF8)) { Metin = o.ReadToEnd(); return (int)y.StatusCode; }
        }
        // Sunucudan gelmiş gibi eklenir; yoksa yeni oturum eskisinin yerine geçmez, ikisi birden gönderilir.
        public void CerezEkle(string c) { kutu.SetCookies(kok, c + "; Path=/" + (kok.Scheme == "https" ? "; Secure" : "")); }
        public string[] Cerezler() { var l = new List<string>(); foreach (Cookie c in kutu.GetCookies(kok)) l.Add(c.Name + "=" + c.Value); return l.ToArray(); }
    }

    public static class QBot
    {
        const double DIZI_SN = 1800, DURUM_SN = 3, SISTEM_SN = 6, SINIR_SN = 20, OZET_SN = 60, GECMIS_SN = 300;
        static readonly CultureInfo I = CultureInfo.InvariantCulture; static readonly Encoding U8 = new UTF8Encoding(false);
        static string klasor = "", tdr = "", ayarYolu = "", oturumYolu = "", veriYolu = "", behavior = "", ayarKlasoru = "";
        static string adres = "", ad = "", parola = ""; static DateTime ayarZamani; static QBaglanti bag;

        sealed class Soz : Exception { public Soz(string s) : base(s) { } }   // panelde olduğu gibi gösterilecek neden
        sealed class Yanit { public int Kod; public Dictionary<string, object> Veri; }

        public static void Hazirla(string ayarlar)
        {
            string l = Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? ""; klasor = Path.Combine(l, "TDqBot"); tdr = Path.Combine(l, "TDRainmeter");
            ayarYolu = Path.Combine(klasor, "ayar.json"); oturumYolu = Path.Combine(klasor, "oturum.dat"); veriYolu = Path.Combine(klasor, "veri.txt"); behavior = Path.Combine(ayarlar, "Behavior.inc"); ayarKlasoru = ayarlar; D.Oku(ayarlar);
        }

        // ---- küçük işler
        static void Yaz(string yol, string metin)   // yarım dosya okunmasın: önce yanına yazılır, sonra yerine geçer
        {
            string g = yol + ".tmp"; File.WriteAllText(g, metin, U8);
            for (int i = 0; i < 5; i++) try { if (File.Exists(yol)) File.Replace(g, yol, null); else File.Move(g, yol); return; } catch { Thread.Sleep(60); }
        }
        static string Temiz(string s)   // Rainmeter'ın özel saydığı karakterler addan ayıklanır
        {
            s = Regex.Replace((s ?? "").Replace('[', '(').Replace(']', ')'), "[\x00-\x1f\"#%$&]", " "); s = Regex.Replace(s, @"\s+", " ").Trim(); return s.Length > 90 ? s.Substring(0, 90) : s;
        }
        static int sayac;
        static void Bildir(string baslik, string metin) { if (Directory.Exists(tdr)) try { File.WriteAllText(Path.Combine(tdr, "sis_" + DateTime.UtcNow.Ticks + "_q" + ++sayac + ".txt"), "notify " + baslik + "|" + metin, U8); } catch { } }
        static string Davranis(string k) { string v; return Inc.Oku(behavior).TryGetValue(k, out v) ? v : ""; }
        static double N(object o) { if (o == null) return 0; var s = o as string; double d; if (s != null) return double.TryParse(s, NumberStyles.Float, I, out d) ? d : 0; try { return Convert.ToDouble(o, I); } catch { return 0; } }
        static double N(object o, string y) { return N(Ag.Yol(o, y)); }
        static string S(double d) { return d.ToString("0.####", I); }
        static string S(object o, string y) { return S(N(o, y)); }
        static string M(object o, string y) { return Ag.Metin(o, y); }
        static bool B(object o) { if (o == null) return false; if (o is bool) return (bool)o; var s = o as string; if (s != null) return s != ""; if (o is object[]) return ((object[])o).Length > 0; return o is Dictionary<string, object> || N(o) != 0; }
        static bool B(object o, string y) { return B(Ag.Yol(o, y)); }
        static string Bit(bool b) { return b ? "1" : "0"; }
        static bool Var(object o, string k) { var d = o as Dictionary<string, object>; return d != null && d.ContainsKey(k); }
        static IEnumerable<object> L(object o, string y) { var l = Ag.Yol(o, y) as object[]; return l == null ? Enumerable.Empty<object>() : l.Where(x => x != null); }
        static string Dizi(object o, string y) { var l = Ag.Yol(o, y) as object[]; return l == null ? "0" : string.Join(",", l.Select(x => S(N(x)))); }
        static Dictionary<string, object> G(params object[] a) { var d = new Dictionary<string, object>(); for (int i = 0; i < a.Length; i += 2) d[(string)a[i]] = a[i + 1]; return d; }

        // ---- bağlantı
        static string AdresDuzelt(string a) { a = (a ?? "").Trim().TrimEnd('/'); if (a != "" && !Regex.IsMatch(a, "^https?://", RegexOptions.IgnoreCase)) a = "http://" + a; return Regex.IsMatch(a, @"^https?://[A-Za-z0-9.\-]+(:\d{1,5})?$", RegexOptions.IgnoreCase) ? a : ""; }
        static Yanit Istek(string yontem, string yol, object govde = null, int sn = 15)   // sunucuya ulaşılamazsa hata fırlatır
        {
            var y = new Yanit { Kod = bag.Istek(yontem, yol, govde == null ? "" : Ag.Yaz(govde), sn * 1000) };
            if (bag.Metin.StartsWith("{")) try { y.Veri = Ag.Json(bag.Metin) as Dictionary<string, object>; } catch { }
            return y;
        }
        static void OturumOku()
        {
            bag = new QBaglanti(adres); if (!File.Exists(oturumYolu)) return;
            try { var p = Kasa.Coz(File.ReadAllText(oturumYolu)).Split('\n'); if (p.Length < 3 || p[0] != adres || p[1] != ad) return; foreach (var c in p.Skip(2)) bag.CerezEkle(c); } catch { }   // başka bir adresin ya da kişinin oturumu kullanılmaz
        }
        static void OturumYaz() { var c = bag.Cerezler(); if (c.Length > 0) Yaz(oturumYolu, Kasa.Sifrele(string.Join("\n", new[] { adres, ad }.Concat(c)))); }
        static string Giris()   // ok | parola | adim | bekle:<dk> | adres
        {
            var y = Istek("POST", "login", G("name", ad, "password", Kasa.Coz(parola), "remember", true));
            if (y.Kod == 200 && y.Veri != null) { if (Var(y.Veri, "step")) return "adim"; if (Var(y.Veri, "ok")) { OturumYaz(); return "ok"; } }
            if (y.Kod == 429) return "bekle:" + (int)N(y.Veri, "minutes");
            return y.Kod == 401 || y.Kod == 403 && M(y.Veri, "error") == "wrong" ? "parola" : "adres";
        }
        static string giris = "ok";
        static Yanit Al(string yol)   // oturum bittiyse bir kez yeniden girer; giremezse null
        {
            var y = Istek("GET", yol); if (y.Kod != 401) return y;
            giris = Giris(); return giris == "ok" ? Istek("GET", yol) : null;
        }
        static Dictionary<string, object> Gonder(string yol, object govde, int sn = 15)
        {
            var y = Istek("POST", yol, govde, sn);
            if (y.Kod == 401) { giris = Giris(); if (giris != "ok") throw new Soz(D.T("GİRİŞ YAPILAMADI")); y = Istek("POST", yol, govde, sn); }
            if (y.Kod == 200) return y.Veri;
            switch (M(y.Veri, "error"))
            {
                case "pin": throw new Soz(D.T("PIN GEREKLİ, WEBUI'DEN YAPIN"));
                case "forbidden": throw new Soz(D.T("BU HESABIN YETKİSİ YOK"));
                case "no_add": case "ask": throw new Soz(D.T("EKLEME YETKİSİ YOK"));
                case "quota": throw new Soz(D.T("GÜNLÜK SINIR DOLDU"));
                case "busy": throw new Soz(D.T("ZATEN ÇALIŞIYOR"));
                case "update_busy": throw new Soz(D.T("GÜNCELLEME ZATEN SÜRÜYOR"));
                case "qbt": throw new Soz(D.T("QBITTORRENT YANIT VERMİYOR"));
                case "unsupported": throw new Soz(D.T("DİSK BUNU DESTEKLEMİYOR"));
                case "bad_link": throw new Soz(D.T("BAĞLANTI GEÇERSİZ"));
                case "add_failed": throw new Soz(D.T("TORRENT EKLENEMEDİ"));
                case "no_dirs": throw new Soz(D.T("BU HESAP DİSKLERE ERİŞEMİYOR"));
            }
            string m = Temiz(M(y.Veri, "msg")); throw new Soz(m != "" ? m : D.F("YAPILAMADI ({0})", y.Kod));
        }

        // ---- veriler
        static Dictionary<string, bool> bitti; static string dokunulan = "", disIp = "", araNo = "", araAdim = "", aranan = "", araSid = ""; static object uyari, program; static bool testVar; static bool? otoTest;
        sealed class Bulunan { public string Ad = ""; public double Boy, Seed; public int No; }
        static List<Bulunan> bulunan = new List<Bulunan>(); static readonly HashSet<string> duyurulan = new HashSet<string>();

        static List<string> TorrentSatirlari(object d)
        {
            var yeni = new Dictionary<string, bool>();   // inen bir torrent bitince bir kez haber verir
            foreach (var t in L(d, "list")) { string h = M(t, "h"); bool b = N(t, "p") >= 1, once; yeni[h] = b; if (b && bitti != null && bitti.TryGetValue(h, out once) && !once) Bildir(D.T("İndirme bitti"), Temiz(M(t, "n"))); }
            bitti = yeni;
            var s = new List<string> { "dl=" + S(d, "dl"), "ul=" + S(d, "ul"), "alt=" + Bit(B(d, "alt")), "inen=" + S(d, "counts.down"), "seed=" + S(d, "counts.seed"), "duran=" + S(d, "counts.pause"), "hata=" + S(d, "counts.err") };
            if (B(d, /*k*/"disk")) { s.Add("disk_top=" + S(d, "disk.total")); s.Add("disk_bos=" + S(d, "disk.free")); }
            // üç satır: önce inenler, sonra panelden dokunulan, sonra hatalı, sonra en çok yükleyenler
            int i = 0;
            foreach (var t in L(d, "list").OrderBy(x => { string k = M(x, "k"); return k == "down" ? 0 : M(x, "h") == dokunulan ? 1 : k == "err" ? 2 : k == "seed" ? 3 : 4; }).ThenByDescending(x => N(x, "d") + N(x, "u")).ThenByDescending(x => N(x, "a")).Take(3))
            {
                string p = "t" + ++i + "_";
                s.AddRange(new[] { p + "ad=" + Temiz(M(t, "n")), p + "h=" + M(t, "h"), p + "tur=" + M(t, "k"), p + "oran=" + S(t, "p"), p + "hiz=" + S(t, "d"), p + "yuk=" + S(t, "u"), p + "sure=" + S(t, "e"), p + "pay=" + S(t, "r") });
            }
            return s;
        }
        static List<string> SistemSatirlari(object d)
        {
            disIp = M(d, "wan_ip"); uyari = Ag.Yol(d, "alerts");
            var s = new List<string> { "ram_top=" + S(d, "mem_total"), "ram=" + S(d, "mem_used"), "swap_top=" + S(d, "swap_total"), "swap=" + S(d, "swap_used"), "acik=" + S(d, "uptime_sec"), "yuk=" + Temiz(M(d, "load").Split('/')[0]) };
            if (uyari != null) s.Add("uyari=" + Bit(B(uyari)));
            s.Add("isi=" + S(L(d, "temps").Select(z => N(z, "temp_c")).Concat(new[] { 0.0 }).Max()));
            var n = L(d, "net").FirstOrDefault(x => B(x, "is_default")) ?? L(d, "net").FirstOrDefault(); if (n != null) { s.Add("rx=" + S(n, "rx_bps")); s.Add("tx=" + S(n, "tx_bps")); }
            int i = 0; foreach (var k in L(d, "disks").Where(x => N(x, "total") > 0).OrderByDescending(x => N(x, "total")).Take(3)) { string p = "d" + ++i + "_"; s.AddRange(new[] { p + "ad=" + Temiz(M(k, "label")), p + "top=" + S(k, "total"), p + "bos=" + S(k, "free") }); }
            return s;
        }
        static List<string> OzetSatirlari(object d) { var s = new List<string> { "surum=" + Temiz(M(d, "version")), "yeni=" + Temiz(M(d, "latest")), "servis=" + S(d, "services") }; if (B(d, "offline")) s.Add("kesik=1"); return s; }
        static List<string> TrafikSatirlari(object d)
        {
            Func<string, string> top = k => S(N(d, k + ".0") + N(d, k + ".1")); var c = L(d, "chart").ToList();
            return new List<string> { "sayac=" + Bit(B(d, "on")), "izle=" + Bit(B(d, "wan.on")), "bugun=" + top("today"), "bugun_in=" + S(d, "today.0"), "dun=" + top("yesterday"), "hafta=" + top("week"), "ay=" + top("month"), "kesinti=" + S(d, "wan.count"), "kesinti_sn=" + S(d, "wan.total"),
                "tr_gun=" + string.Join(",", c.Select(x => M(x, "0"))), "tr_in=" + string.Join(",", c.Select(x => S(x, "1"))), "tr_out=" + string.Join(",", c.Select(x => S(x, "2"))) };
        }
        static List<string> TestSatirlari(object d)
        {
            var s = new List<string>();
            if (B(d, "running"))
            {
                s.AddRange(new[] { "test=1", "test_kim=" + Temiz(M(d, "source")), "test_adim=" + S(d, "step") + "/" + S(d, "steps") });
                if (B(d, "live")) s.AddRange(new[] { "test_faz=" + M(d, "live.phase"), "test_pay=" + S(d, "live.part"), "test_in=" + S(d, "live.down"), "test_out=" + S(d, "live.up"), "test_ping=" + S(d, "live.ping") });
                return s;
            }
            if (B(d, "set")) otoTest = B(d, "set.auto_enabled"); if (otoTest != null) s.Add("ototest=" + Bit(otoTest.Value));
            var h = L(d, "history").FirstOrDefault(); if (h != null) s.AddRange(new[] { "test_in=" + S(h, "down"), "test_out=" + S(h, "up"), "test_ping=" + S(h, "ping"), "test_kim=" + Temiz(M(h, "server")), "test_an=" + Temiz(M(h, "when")) });
            if (L(d, "errors").Any()) s.Add("test_hata=1"); return s;
        }
        static List<string> SinirSatirlari(object d)   // gece/gündüz hız programı yalnız yönetici hesabına gelir
        {
            var s = new List<string> { "sinir_in=" + S(d, "dl"), "sinir_out=" + S(d, "ul") }; if (!B(d, "sched")) return s; var p = program = Ag.Yol(d, "sched");
            s.AddRange(new[] { "prg=" + Bit(B(p, "enabled")), "prg_bas=" + M(p, "night_start"), "prg_son=" + M(p, "night_end"), "prg_gece=" + S(p, "night_dl_limit_kb") + "|" + S(p, "night_ul_limit_kb"), "prg_gunduz=" + S(p, "day_dl_limit_kb") + "|" + S(p, "day_ul_limit_kb"), "prg_simdi=" + M(p, "now") }); return s;
        }
        static List<string> DiziSatirlari(object d)   // izlenen diziler: son çıkan ve sıradaki bölüm
        {
            var s = new List<string> { "dizi_var=1" }; int i = 0; string gun = DateTime.Now.ToString("yyyy-MM-dd", I);
            foreach (var x in L(d, "list").OrderBy(z => B(z, "i.next") ? M(z, "i.next.day") : "9999", StringComparer.Ordinal).Take(8))
            {
                string a = B(x, "i.t") ? M(x, "i.t") : M(x, "name"); object n = Ag.Yol(x, "i.next"), p = Ag.Yol(x, "i.prev");
                s.Add("s" + ++i + "=" + Temiz(a) + "|" + (B(n) ? string.Format(I, "S{0:00}E{1:00} {2}", (int)N(n, "s"), (int)N(n, "e"), M(n, "day")) : B(p) ? string.Format(I, D.T("SON S{0:00}E{1:00}"), (int)N(p, "s"), (int)N(p, "e")) : ""));
                foreach (var b in new[] { n, p }) if (B(b) && M(b, "day") == gun && duyurulan.Add(M(x, "id") + "-" + M(b, "s") + "-" + M(b, "e"))) Bildir(D.T("Yeni bölüm bugün"), string.Format(I, "{0} S{1:00}E{2:00}", Temiz(a), (int)N(b, "s"), (int)N(b, "e")));
            }
            return s;
        }
        static List<string> AramaSatirlari()
        {
            var s = new List<string>(); if (aranan != "") s.AddRange(new[] { "ara=" + Temiz(aranan), "ara_suruyor=" + Bit(araNo != ""), "ara_adim=" + araAdim, "ara_sayi=" + bulunan.Count });
            int i = 0; foreach (var x in bulunan.Take(24)) s.Add("a" + ++i + "=" + Temiz(x.Ad) + "|" + S(x.Boy) + "|" + S(x.Seed)); return s;
        }
        static void AramaAl(object v) { araNo = ""; araSid = M(v, "sid"); int i = 0; bulunan = L(v, "list").Select(x => new Bulunan { Ad = M(x, "n"), Boy = N(x, "z"), Seed = N(x, "s"), No = i++ }).ToList().OrderByDescending(x => x.Seed).ToList(); }
        static void AramayaBak()   // süren aramanın sonucunu sorar; panel bu arada çalışmayı sürdürür
        {
            if (araNo == "") return; Yanit y; try { y = Al("search?id=" + araNo); } catch { return; }
            if (y == null || y.Kod != 200) { araNo = ""; return; }
            if (Var(y.Veri, "running")) araAdim = S(y.Veri, "done") + "/" + S(y.Veri, "of"); else AramaAl(y.Veri);
        }

        // ---- işlemler
        static T Sta<T>(Func<T> f) { T r = default(T); Exception h = null; var t = new Thread(() => { try { r = f(); } catch (Exception x) { h = x; } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); if (h != null) throw h; return r; }   // pano bu tür bir iş parçacığı ister
        static string PanodanBaglanti()
        {
            var b = Regex.Split(Sta(() => Clipboard.GetText()) ?? "", @"\s+").Where(x => Regex.IsMatch(x, @"^magnet:\?\S*xt=urn:bt(ih|mh):", RegexOptions.IgnoreCase) || Regex.IsMatch(x, @"^https?://\S+\.torrent(\?\S*)?$", RegexOptions.IgnoreCase)).Distinct().ToList();
            if (b.Count == 0) throw new Soz(D.T("PANODA MAGNET BAĞLANTISI YOK")); if (b.Count > 20) throw new Soz(D.T("PANODA ÇOK FAZLA BAĞLANTI VAR")); return string.Join("\n", b);
        }
        static string Toplu(string a, string neyi, string soz) { int n = (int)N(Gonder("batch", G("a", a, "of", neyi)), "count"); return n > 0 ? D.F(soz, n) : D.T("UYGUN TORRENT YOK"); }
        static List<object> Diskler(string alan)
        {
            var y = Al("smart"); if (y == null || y.Kod != 200) throw new Soz(D.T("DİSK BİLGİSİ OKUNAMADI"));
            var l = L(y.Veri, "disks").Where(x => B(x, alan)).ToList(); if (l.Count == 0) throw new Soz(D.T("DİSK BUNU DESTEKLEMİYOR")); return l;
        }
        static int Tam(string x, int enCok) { int n; if (!int.TryParse(x, NumberStyles.Integer, I, out n) || n < 0 || n > enCok) throw new Soz(D.T("GEÇERSİZ DEĞER")); return n; }
        static string Kb(int kb) { return kb == 0 ? D.T("SINIRSIZ") : kb >= 1024 ? S(Math.Round(kb / 1024.0, 1)) + " MB/S" : kb + " KB/S"; }
        static string Ekle(Dictionary<string, object> d)
        {
            if (B(d, "dup")) { Gonder("prepcancel", G("id", Ag.Yol(d, "id"))); throw new Soz(D.T("BU TORRENT ZATEN VAR")); }
            Gonder("prepadd", G("id", Ag.Yol(d, "id"), "cat", M(d, "cat"), "seq", false, "paused", false), 30); return D.F("EKLENDİ: {0}", Temiz(M(d, "name")));
        }
        static string TorrentNo(string h) { if (!Regex.IsMatch(h, "^[0-9a-f]{40,64}$", RegexOptions.IgnoreCase)) throw new Soz(D.T("GEÇERSİZ TORRENT")); return h; }
        static string AcKapat(string yol, string alan, bool ac, string acik, string kapali) { Gonder(yol, G(alan, ac)); return ac ? acik : kapali; }
        static Yanit Guncelleme() { var y = Al("update"); if (y == null || y.Kod == 403) throw new Soz(D.T("AYARLAR YETKİSİ GEREKLİ")); if (y.Kod != 200) throw new Soz(D.T("GÜNCELLEME DENETLENEMEDİ")); return y; }

        static string Islemler(string ne, string[] a)   // panellerin yaptırabildiği işlerin tamamı
        {
            Func<int, string> A = i => i < a.Length ? a[i] : "";
            switch (ne)
            {
                case "durdur": return Toplu("pause", "all", D.T("{0} TORRENT DURDURULDU"));
                case "baslat": return Toplu("resume", "all", D.T("{0} TORRENT BAŞLATILDI"));
                case "bitenler": return Toplu("pause", "done", D.T("{0} TORRENT DURDURULDU"));
                case "duyur": return Toplu("reannounce", "all", D.T("{0} TORRENT DUYURULDU"));
                case "onar": return Toplu("recheck", "err", D.T("{0} TORRENT DENETLENİYOR"));
                case "magnet": return Ekle(Gonder("prep", G("links", PanodanBaglanti()), 30));
                case "satir": { string h = TorrentNo(A(0)); bool b = A(1) == "baslat"; Gonder("torrent", G("a", b ? "resume" : "pause", "h", h)); dokunulan = h; return b ? D.T("TORRENT BAŞLATILDI") : D.T("TORRENT DURDURULDU"); }
                case "ara":   // qBot'un kendi arama motorları
                {
                    string q = string.Join(" ", a).Trim(); if (q.Length < 2) throw new Soz(D.T("ARANACAK SÖZ KISA"));
                    var v = Gonder("search", G("q", q), 20); aranan = q; bulunan = new List<Bulunan>(); araAdim = "";
                    if (Var(v, "running")) { araNo = M(v, "id"); return D.T("ARANIYOR"); } AramaAl(v); return D.F("{0} SONUÇ", bulunan.Count);
                }
                case "aracek": { int n = Tam(A(0), 24) - 1; if (n < 0 || n >= bulunan.Count) throw new Soz(D.T("SONUÇ YOK")); return Ekle(Gonder("pick", G("sid", araSid, "i", bulunan[n].No), 30)); }
                case "oynat":   // biten torrentin en büyük videosunu oynatıcı panelinde açar
                {
                    string h = TorrentNo(A(0)), kok = Davranis("QbotYol").TrimEnd('/'), pay = Davranis("QbotPaylasim").TrimEnd('\\'); if (pay == "") throw new Soz(D.T("PAYLAŞIM YOLU AYARLANMADI"));
                    var t = Al("torrent?h=" + h); if (t == null || t.Kod != 200) throw new Soz(D.T("TORRENT BULUNAMADI")); var f = Al("tfiles?h=" + h); if (f == null || f.Kod != 200) throw new Soz(D.T("DOSYALAR OKUNAMADI"));
                    var v = L(f.Veri, "list").Where(x => N(x, "p") >= 1 && Regex.IsMatch(M(x, "n"), @"\.(mkv|mp4|avi|mov|wmv|m4v|webm|ts|m2ts|mpg|mpeg|mp3|flac|m4a|wav|ogg)$", RegexOptions.IgnoreCase)).OrderByDescending(x => N(x, "z")).FirstOrDefault(); if (v == null) throw new Soz(D.T("BİTMİŞ VİDEO YOK"));
                    string y = M(t.Veri, "path").TrimEnd('/') + "/" + M(v, "n"); if (kok != "" && y.StartsWith(kok, StringComparison.Ordinal)) y = y.Substring(kok.Length);
                    y = pay + Path.DirectorySeparatorChar + y.TrimStart('/').Replace('/', Path.DirectorySeparatorChar); if (!File.Exists(y)) throw new Soz(D.T("DOSYAYA ULAŞILAMADI"));
                    File.WriteAllText(Path.Combine(tdr, "cmd_" + DateTime.UtcNow.Ticks + "_q.txt"), "file " + y, U8); return D.T("PANELDE AÇILIYOR");
                }
                case "prgdegis":   // prgdegis ac | bas +60 | son -60 | gece 512 | gunduz 0
                {
                    if (program == null) throw new Soz(D.T("YÖNETİCİ YETKİSİ GEREKLİ")); Dictionary<string, object> g;
                    if (A(0) == "ac") g = G("enabled", !B(program, "enabled"));
                    else if (A(0) == "bas" || A(0) == "son") { string k = A(0) == "bas" ? "night_start" : "night_end"; int ek; if (!int.TryParse(A(1), NumberStyles.Integer, I, out ek)) throw new Soz(D.T("GEÇERSİZ DEĞER")); int m = (((int)TimeSpan.Parse(M(program, k), I).TotalMinutes + ek) % 1440 + 1440) % 1440; g = G(k, string.Format(I, "{0:00}:{1:00}", m / 60, m % 60)); }
                    else if (A(0) == "gece") g = G("night_dl_limit_kb", Tam(A(1), 1000000)); else if (A(0) == "gunduz") g = G("day_dl_limit_kb", Tam(A(1), 1000000)); else throw new Soz(D.T("GEÇERSİZ DEĞER"));
                    Gonder("sched", g); return D.T("HIZ PROGRAMI KAYDEDİLDİ");
                }
                case "kaplumbaga": return AcKapat("alt", "on", !B(Istek("GET", "limits").Veri, "alt"), D.T("YAVAŞ MOD AÇILDI"), D.T("YAVAŞ MOD KAPANDI"));
                case "hiz":   // hiz <indirme KB/s | -> <yükleme KB/s | ->  (0 = sınırsız, - = olduğu gibi)
                {
                    var l = Al("limits"); if (l == null || l.Kod != 200) throw new Soz(D.T("SINIRLAR OKUNAMADI"));
                    int dl = A(0) == "-" ? (int)N(l.Veri, "dl") : Tam(A(0), 10000000), ul = A(1) == "-" ? (int)N(l.Veri, "ul") : Tam(A(1), 10000000); Gonder("limits", G("dl", dl, "ul", ul)); return D.F("İNME {0}, YÜK {1}", Kb(dl), Kb(ul));
                }
                case "program": Gonder("schednow", G()); return D.T("HIZ PROGRAMI UYGULANDI");
                case "qbtyeniden": Gonder("qbtrestart", G(), 90); return D.T("QBITTORRENT YENİDEN BAŞLADI");
                case "botyeniden": try { Gonder("services", G("n", "S99qbot", "a", "restart"), 30); } catch (Soz) { throw; } catch { } return D.T("QBOT YENİDEN BAŞLIYOR");   // yanıt gelmeden kapandıysa beklenen budur
                case "servisler":
                {
                    var y = Al("services"); if (y == null || y.Kod != 200) throw new Soz(D.T("SERVİSLER OKUNAMADI")); var l = L(y.Veri, "list").ToList(); var k = l.Where(x => M(x, "s") == "stopped").ToList();
                    return k.Count > 0 ? D.F("{0} SERVİS KAPALI: {1}", k.Count, Temiz(string.Join(", ", k.Select(x => Regex.Replace(M(x, "n"), @"^S\d+", ""))))) : D.F("{0} SERVİS, HEPSİ AÇIK", l.Count);
                }
                case "disktest": { var l = Diskler("self_test"); foreach (var d in l) Gonder("smart", G("dev", Ag.Yol(d, "device"), "kind", "short")); return D.F("{0} DİSKTE KISA TEST BAŞLADI", l.Count); }
                case "uyut": { var l = Diskler("spindown"); foreach (var d in l) Gonder("standby", G("dev", Ag.Yol(d, "device"))); return D.F("{0} DİSK UYUTULDU", l.Count); }
                case "uyarilar": { bool ac = !B(uyari); string s = AcKapat("alerts", "on", ac, D.T("SİSTEM UYARILARI AÇILDI"), D.T("SİSTEM UYARILARI KAPANDI")); uyari = ac; return s; }
                case "denetle": { var y = Guncelleme(); if (B(y.Veri, "check_error")) throw new Soz(D.T("GÜNCELLEME DENETLENEMEDİ")); return B(y.Veri, "newer") ? D.F("YENİ SÜRÜM: {0}", Temiz(M(y.Veri, "latest"))) : D.F("QBOT GÜNCEL: {0}", Temiz(M(y.Veri, "version"))); }
                case "guncelle": { var y = Guncelleme(); if (!B(y.Veri, "newer")) return D.F("QBOT ZATEN GÜNCEL: {0}", Temiz(M(y.Veri, "version"))); Gonder("update", G("a", "update"), 60); return D.F("GÜNCELLENİYOR: {0}", Temiz(M(y.Veri, "latest"))); }
                case "test": if (!new[] { "all", "cloudflare", "speedtest.net", "cachefly", "ovh" }.Contains(A(0))) throw new Soz(D.T("GEÇERSİZ KAYNAK")); Gonder("speed", G("src", A(0))); testVar = true; return D.T("HIZ TESTİ BAŞLADI");
                case "ototest": { bool ac = otoTest != true; string s = AcKapat("speedset", "auto_enabled", ac, D.T("OTOMATİK HIZ TESTİ AÇILDI"), D.T("OTOMATİK HIZ TESTİ KAPANDI")); otoTest = ac; return s; }
                case "sayac": { var y = Al("traffic"); return AcKapat("trafficset", "enabled", !B(y == null ? null : y.Veri, "on"), D.T("TRAFİK SAYACI AÇILDI"), D.T("TRAFİK SAYACI KAPANDI")); }
                case "izle": { var y = Al("traffic"); return AcKapat("wanset", "enabled", !B(y == null ? null : y.Veri, "wan.on"), D.T("KESİNTİ İZLEME AÇILDI"), D.T("KESİNTİ İZLEME KAPANDI")); }
                case "ping":
                {
                    var ms = new List<long>(); using (var p = new Ping()) for (int i = 0; i < 4; i++) try { var c = p.Send("1.1.1.1", 1500); if (c.Status == IPStatus.Success) ms.Add(c.RoundtripTime); } catch { }
                    if (ms.Count == 0) throw new Soz(D.T("PING YANITI YOK")); return D.F("PING {0} MS, KAYIP {1}/4", Math.Round(ms.Average()), 4 - ms.Count);
                }
                case "disip": if (disIp == "") throw new Soz(D.T("DIŞ IP BİLİNMİYOR")); Sta(() => { Clipboard.SetDataObject(disIp, true, 5, 100); return 0; }); return D.T("DIŞ IP PANOYA KOPYALANDI");
                case "dns":
                    using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ipconfig.exe"), "/flushdns") { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(10000); if (!p.HasExited || p.ExitCode != 0) throw new Soz(D.T("DNS TEMİZLENEMEDİ")); }
                    return D.T("BU PC'NİN DNS BELLEĞİ TEMİZ");
            }
            throw new Soz(D.T("BİLİNMEYEN İŞLEM"));
        }

        static string sonIslem = ""; static readonly List<string> gunluk = new List<string>();
        static bool KomutlariIsle(bool bagliMi)   // panelin bıraktığı komut_*.txt dosyaları: "panel|kimlik|işlem|değerler|son"; işlendiyse true
        {
            bool oldu = false;
            foreach (var f in Directory.GetFiles(klasor, "komut_*.txt"))
            {
                string m; double yas; try { m = File.ReadAllText(f); yas = (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalSeconds; } catch { continue; }
                if (!m.EndsWith("|son") && yas < 5) continue;   // hâlâ yazılıyor
                try { File.Delete(f); } catch { continue; }     // silinemeyen komut çalıştırılmaz; yoksa yinelenir
                var p = m.Split('|'); if (p.Length != 5 || yas > 20) continue;   // eski komut sonradan çalışmasın
                oldu = true; string iyi = "1", soz;
                try { if (!bagliMi && p[2] != "ping" && p[2] != "dns") throw new Soz(D.T("QBOT'A BAĞLI DEĞİL")); soz = Islemler(p[2], p[3].Split(' ')); }
                catch (Soz x) { iyi = "0"; soz = x.Message; } catch { iyi = "0"; soz = D.T("QBOT YANIT VERMEDİ"); }
                sonIslem = p[0] + "|" + p[1] + "|" + iyi + "|" + soz; gunluk.Insert(0, p[0] + "|" + iyi + "|" + DateTime.Now.ToString("HH:mm", I) + "|" + soz); while (gunluk.Count > 24) gunluk.RemoveAt(24);
            }
            return oldu;
        }

        // ---- sürekli çalışma
        static readonly string[] KAYNAK = { "sinir", "sistem", "ozet", "trafik", "gun", "cihaz", "test", "dizi" };
        static Dictionary<string, List<string>> veri = new Dictionary<string, List<string>>(); static readonly Dictionary<string, DateTime> son = new Dictionary<string, DateTime>();
        static bool yetki = true, bagli, ilk; static int hataSay; static string engel = "", engelEk = ""; static DateTime engelSon;

        static void DurumYaz(string durum, IEnumerable<string> satirlar, string ek)
        {
            var b = new List<string> { "t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds(), "durum=" + durum, "adres=" + adres }; if (ek != "") b.Add("ek=" + ek); if (sonIslem != "") b.Add("islem=" + sonIslem);
            var say = new Dictionary<string, int>();   // her panele kendi son üç işlemi
            foreach (var g in gunluk) { var p = g.Split(new[] { '|' }, 2); int n; say.TryGetValue(p[0], out n); say[p[0]] = ++n; if (n <= 3) b.Add("g_" + p[0] + "_" + n + "=" + p[1]); }
            Yaz(veriYolu, string.Join("\n", b.Concat(satirlar.Where(x => x != ""))));
        }
        static void Yayinla()
        {
            var l = new List<string> { "yetki=" + Bit(yetki) }; List<string> v; foreach (var k in new[] { "torrent", "sinir", "gun", "sistem", "ozet", "trafik", "cihaz", "test", "dizi" }) if (veri.TryGetValue(k, out v)) l.AddRange(v);
            l.AddRange(AramaSatirlari()); DurumYaz("ok", l, "");
        }
        static void AyarOku() { var o = Ag.Json(File.ReadAllText(ayarYolu)); adres = M(o, "adres"); ad = M(o, "ad"); parola = M(o, "parola"); ayarZamani = File.GetLastWriteTimeUtc(ayarYolu); OturumOku(); }
        static void Bastan()
        {
            veri = new Dictionary<string, List<string>>(); yetki = true; bitti = null; aranan = araNo = araAdim = ""; bulunan = new List<Bulunan>(); duyurulan.Clear(); program = null; foreach (var k in KAYNAK) son[k] = DateTime.MinValue;
        }
        static void Oku(string k, string yol, double aralik, Func<object, List<string>> cevir)   // bir kaynağı kendi aralığında yeniler; son iyi hâli kalır
        {
            if ((DateTime.UtcNow - son[k]).TotalSeconds < aralik) return; son[k] = DateTime.UtcNow;
            Yanit y; try { y = Al(yol); } catch { return; }   // tek bir kaynağın aksaması bağlantıyı kopmuş saydırmaz
            if (y == null) return;
            if (y.Kod == 200 && y.Veri != null) veri[k] = cevir(y.Veri);
            else if (k == "dizi") veri[k] = new List<string> { "dizi_yok=" + y.Kod };   // 403: sahip hesabı ister, 409: qBot'ta Dizilerim kapalı
            else if (y.Kod == 401 || y.Kod == 403) { veri[k] = new List<string>(); if (k == "sistem") yetki = false; }
        }
        static double Tur()   // bir okuma turu; bekleme süresini (sn) döndürür
        {
            giris = "ok"; var y = Al("status?list=1");
            if (giris != "ok")
            {
                // yanlış parolayla denemeyi sürdürmek qBot'un kilidini uzatır: ayar değişene dek beklenir
                var p = giris.Split(':'); engel = p[0]; engelEk = p.Length > 1 ? p[1] : ""; engelSon = DateTime.UtcNow.AddMinutes(engel == "bekle" ? Math.Max(1, int.Parse(engelEk, I)) : engel == "adres" ? 1 : 525600); return 0;
            }
            bagli = true;
            if (y.Kod != 200 || y.Veri == null) { hataSay++; DurumYaz(y.Kod >= 500 && y.Veri != null ? "qbt" : "adres", new string[0], ""); return Math.Min(30, 5 * hataSay); }
            veri["torrent"] = TorrentSatirlari(y.Veri); if (hataSay > 0 || !ilk) { hataSay = 0; ilk = true; Yayinla(); }   // ilk görüntü beklemesin
            Oku("sinir", "limits", SINIR_SN, SinirSatirlari); AramayaBak(); Oku("dizi", "shows", DIZI_SN, DiziSatirlari); Oku("gun", "day", GECMIS_SN, d => new List<string> { "gun_in=" + Dizi(d, "dl"), "gun_out=" + Dizi(d, "ul") });
            if (yetki || (DateTime.UtcNow - son["sistem"]).TotalSeconds >= 300) { yetki = true; Oku("sistem", "system", SISTEM_SN, SistemSatirlari); }
            if (yetki)
            {
                Oku("ozet", "syshub", OZET_SN, OzetSatirlari); Oku("trafik", "traffic", OZET_SN, TrafikSatirlari); Oku("cihaz", "devday", GECMIS_SN, d => new List<string> { "ram_gun=" + Dizi(d, "mem") });
                if (testVar) Oku("test", "speed?live=1", 1, d => { if (!B(d, "running")) { testVar = false; son["test"] = DateTime.MinValue; } return TestSatirlari(d); });
                if (!testVar) Oku("test", "speed", OZET_SN, d => { testVar = B(d, "running"); return TestSatirlari(d); });
            }
            hataSay = 0; Yayinla(); return testVar || araNo != "" ? 1 : DURUM_SN;
        }
        // ---- masaüstü rengi: qBot'ta "TDRainmeter'ı izle" açıksa Divoom ekranları panellerle aynı renge geçer
        static string renkDamga = "", renk = "", renkGiden = ""; static DateTime renkBak, renkSon;
        static string TemaDosyasi() { string r; return Inc.Oku(Path.Combine(ayarKlasoru, "Theme.inc")).TryGetValue("Renk", out r) && Regex.IsMatch(r, "^[A-Za-z]+$") ? Path.Combine(ayarKlasoru, "..", "Themes", r + ".inc") : ""; }
        static string TemaRengi(string yol)   // vurgu, çizgi, parlak, ikinci: #1b80cb,#7dc8ff,#b9ffff,#ffbe5a ; okunamazsa boş
        {
            var t = Inc.Oku(yol); var l = new List<string>();
            foreach (var k in new[] { "Vurgu", "Cizgi", "Parlak", "Ikinci" })
            {
                string v; if (!t.TryGetValue(k, out v)) return ""; var p = v.Split(','); byte a, b, c; if (p.Length < 3 || !byte.TryParse(p[0].Trim(), out a) || !byte.TryParse(p[1].Trim(), out b) || !byte.TryParse(p[2].Trim(), out c)) return "";
                l.Add("#" + a.ToString("x2") + b.ToString("x2") + c.ToString("x2"));
            }
            return string.Join(",", l);
        }
        static void RenkBildir()   // değişince hemen, ayrıca dakikada bir; hatası panelleri etkilemez
        {
            var simdi = DateTime.UtcNow; if (simdi < renkBak) return; renkBak = simdi.AddSeconds(1);
            try
            {
                string yol = TemaDosyasi(); if (yol == "") return; string d = yol + File.GetLastWriteTimeUtc(yol).Ticks;   // özel renkte ad aynı kalır, dosyanın içi değişir
                if (d != renkDamga) { string y = TemaRengi(yol); if (y == "") return; renk = y; renkDamga = d; }   // yarım yazılmış dosya bir sonraki turda yeniden okunur
                if (renk == renkGiden && simdi < renkSon) return;
                renkGiden = renk; renkSon = simdi.AddSeconds(15); int kod = Istek("POST", "gatecolor", G("color", renk), 5).Kod;
                renkSon = DateTime.UtcNow.AddSeconds(kod == 200 ? 60 : kod == 403 || kod == 404 ? 300 : 5);   // 403: hesap Sistem bölümünü göremiyor, 404: qBot sürümü bunu bilmiyor
            }
            catch { }
        }
        static bool RainmeterVar() { var l = Process.GetProcessesByName("Rainmeter"); foreach (var p in l) p.Dispose(); return l.Length > 0; }

        public static void Calis()   // Rainmeter açık kaldıkça çalışır
        {
            if (!File.Exists(ayarYolu)) return;
            using (var kilit = new Mutex(false, @"Local\TDqBotKopru"))
            {
                // Tema değişince paneller yenilenir: eski köprü kapanırken başlayan yenisi kilidi kısa bir süre bekler, yoksa ortada köprü kalmazdı
                bool rm = RainmeterVar(), benim; try { benim = kilit.WaitOne(5000); } catch (AbandonedMutexException) { benim = true; } if (!benim) return;   // öteki panelin köprüsü zaten çalışıyor
                if (rm && !RainmeterVar()) { kilit.ReleaseMutex(); return; }   // beklerken Rainmeter kapandıysa arkada köprü bırakılmaz
                try { Dongu(); } finally { kilit.ReleaseMutex(); }
            }
        }
        static void Dongu()
        {
            AyarOku(); Bastan(); bool rm = RainmeterVar(); DateTime sonraki = DateTime.MinValue, rmBak = DateTime.MinValue;
            while (true)
            {
                var simdi = DateTime.UtcNow; if (rm && simdi >= rmBak) { rmBak = simdi.AddSeconds(20); if (!RainmeterVar()) return; }
                D.Bak();
                if (KomutlariIsle(bagli && engel == ""))
                {
                    // sonuç hemen görünsün: önce yazılır, ardından değişen her şey yeniden okunur
                    foreach (var k in new[] { "sinir", "sistem", "trafik", "test" }) son[k] = DateTime.MinValue; if (bagli && engel == "" && veri.ContainsKey("torrent")) Yayinla(); sonraki = DateTime.MinValue;
                }
                if (simdi >= sonraki)
                {
                    if (!File.Exists(ayarYolu)) return; if (File.GetLastWriteTimeUtc(ayarYolu) != ayarZamani) { AyarOku(); Bastan(); engel = renkGiden = ""; }
                    if (engel != "") { if (simdi >= engelSon) engel = ""; else { DurumYaz(engel, new string[0], engelEk); sonraki = simdi.AddSeconds(5); } }
                    if (engel == "") { double bekle; try { bekle = Tur(); } catch { hataSay++; bagli = false; DurumYaz("kopuk", new string[0], ""); bekle = Math.Min(30, 5 * hataSay); } sonraki = DateTime.UtcNow.AddSeconds(bekle); }
                }
                if (bagli && engel == "") RenkBildir();
                for (int i = 0; i < 8 && Directory.GetFiles(klasor, "komut_*.txt").Length == 0; i++) Thread.Sleep(25);
            }
        }

        // ---- kurulum: yazma ve sorma işleri qBotBridge.ps1'den gelir, yazılar her Windows dilinde doğru görünür
        static bool BaglaDene(Action<string, string> yaz)
        {
            try
            {
                string s = Giris().Split(':')[0];
                if (s != "ok") { yaz("  " + (s == "parola" ? D.T("Kullanıcı adı ya da parola yanlış.") : s == "adim" ? D.T("Bu hesapta iki adımlı giriş açık. Panel kod giremez: qBot'ta Rainmeter için ayrı bir hesap açın.") : s == "bekle" ? D.T("Çok fazla yanlış deneme oldu, qBot girişi bir süre kapattı. Biraz sonra yeniden deneyin.") : D.T("Bu adreste qBot WebUI yanıt vermedi. Adresi tarayıcıda açıp deneyin.")), "Yellow"); return false; }
                var t = Istek("GET", "status"); bool iyi = t.Kod == 200 && t.Veri != null;
                yaz("  " + (iyi ? D.F("Torrent verisi: tamam ({0} inen, {1} seed)", M(t.Veri, "counts.down"), M(t.Veri, "counts.seed")) : D.T("Giriş tamam, ama torrent verisi okunamadı (qBittorrent kapalı olabilir).")), iyi ? "Green" : "Yellow");
                var d = Istek("GET", "system"); iyi = d.Kod == 200 && d.Veri != null;
                yaz("  " + (iyi ? D.T("Sistem verisi : tamam") : D.T("Sistem verisi : yetki yok. Sistem paneli için bu hesaba qBot'ta Sistem bölümünü açın.")), iyi ? "Green" : "Yellow"); return true;
            }
            catch (Exception x) { while (x.InnerException != null) x = x.InnerException; yaz("  " + D.T("Bağlanılamadı:") + " " + x.Message, "Yellow"); return false; }
        }
        static void PanelleriAc(Action<string, string> yaz)
        {
            var p = Process.GetProcessesByName("Rainmeter").FirstOrDefault(); if (p == null) { yaz(D.T("Rainmeter çalışmıyor. Açıp Yönet penceresinden qBot altındaki panelleri yükleyin."), "Yellow"); return; }
            string exe = p.MainModule.FileName; Action<string> komut = k => { using (var c = Process.Start(new ProcessStartInfo(exe, k) { UseShellExecute = false })) c.WaitForExit(10000); Thread.Sleep(300); };
            komut("!RefreshApp"); Thread.Sleep(4000); foreach (var x in new[] { "Speed", "Network", "Torrents", "Server" }) komut("!ActivateConfig \"TheDarkRoot\\qBot\\" + x + "\" \"" + x + ".ini\"");   // yerlerini kendileri alır
            yaz(D.T("Paneller masaüstünde."), "Green");
        }
        public static bool Kur(Action<string, string> yaz, Func<string, string> sor, Func<string, SecureString> gizli, bool panelAcma)
        {
            yaz("", "Gray"); yaz("  " + D.T("qBot -> Rainmeter bağlantısı"), "Cyan"); yaz("", "Gray"); string eski = ""; if (File.Exists(ayarYolu)) try { eski = M(Ag.Json(File.ReadAllText(ayarYolu)), "adres"); } catch { }
            Directory.CreateDirectory(klasor);
            while (true)
            {
                string g = sor(D.T("qBot WebUI adresi") + " " + (eski != "" ? "[" + eski + "]" : D.T("(örn. http://192.168.1.1:7268)"))); if (string.IsNullOrEmpty(g)) g = eski; adres = AdresDuzelt(g);
                if (adres == "") { yaz("  " + D.T("Yalnız adresi ve portu yazın, örn. http://192.168.1.1:7268"), "Yellow"); continue; }
                var u = new Uri(adres); if (u.Scheme == "http" && !QBaglanti.EvAgi(u)) { yaz("  " + D.T("Bu adres ev ağınızda değil ve şifresiz (http); parola açık gider. https:// ile yazın."), "Yellow"); continue; }
                ad = (sor(D.T("WebUI kullanıcı adı")) ?? "").Trim(); var ss = gizli(D.T("WebUI parolası (görünür yazılmaz)")); if (ad == "" || ss == null || ss.Length == 0) { yaz("  " + D.T("Kullanıcı adı ve parola gerekli."), "Yellow"); continue; }
                parola = Kasa.Sifrele(ss); OturumOku();   // aynı adres ve kişiyse tanınan cihaz olarak girer
                yaz("", "Gray"); yaz(D.T("Deneniyor..."), "Gray"); if (BaglaDene(yaz)) break; yaz("", "Gray");
            }
            Yaz(ayarYolu, Ag.Yaz(G("adres", adres, "ad", ad, "parola", parola))); yaz("", "Gray"); yaz(D.F("Kaydedildi: {0} (parola şifreli)", klasor), "Gray");
            if (panelAcma) return true;   // TDRainmeter kurulumu panelleri kendisi açar
            if (!Regex.IsMatch(sor(D.T("Dört panel şimdi açılsın mı? Kendiniz açacaksanız h yazın [E/h]")) ?? "", @"^\s*[hHnN]")) PanelleriAc(yaz); return true;
        }
        public static bool Dene(Action<string, string> yaz) { if (!File.Exists(ayarYolu)) { yaz(D.T("Önce qBot Connect.cmd çalıştırın."), "Gray"); return false; } AyarOku(); return BaglaDene(yaz); }
    }
}
