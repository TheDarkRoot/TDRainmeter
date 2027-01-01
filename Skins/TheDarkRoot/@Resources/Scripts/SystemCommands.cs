// Panellerin ve kısayolların araç istekleri (sis_*.txt) ile dakikalık işler
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace TDR
{
    public static partial class Sis
    {
        // başka sınıfların kullandığı kapılar
        public static bool PencereHazir { get { return arac != null && arac.IsHandleCreated; } }
        public static bool TamEkranVar() { return Oyun.Suruyor; }
        public static void PencereIs(Action f) { arac.Invoke(f); }
        public static T PencereIsF<T>(Func<T> f) { return Pencerede(f); }
        public static void Soyle(string s) { Soz(s); }
        public static void KoyD(string k, string v) { Koy(k, v); }
        public static void NotAl(string y, Exception x) { Not(y, x); }
        // Hotkeys.inc'teki ad -> araç
        static readonly Dictionary<string, string> Kisa = new Dictionary<string, string> { { "QuickSearch", "search" }, { "Clipboard", "clipboard" }, { "ScreenText", "ocr" }, { "ColorPicker", "pick" }, { "Focus", "focus" }, { "Translate", "translate" }, { "Terminal", "terminal" }, { "SaveLayout", "layoutsave" }, { "Layouts", "layouts" } };
        static string Kok { get { return Path.Combine(Skinler, "TheDarkRoot"); } }
        static string DuzenK { get { return Path.Combine(Klasor, "duzenler"); } }
        static void Ac(Func<Form> f) { arac.BeginInvoke((Action)(() => { try { var k = f(); k.Show(); k.Activate(); } catch (Exception x) { Not("pencere", x); Soz(D.T("YAPILAMADI")); } })); }
        static void Pencere(Action f) { arac.BeginInvoke((Action)(() => { try { f(); } catch (Exception x) { Not("pencere", x); Soz(D.T("YAPILAMADI")); } })); }

        static void Araclar(string k, string a)
        {
            string kisayol = Ayar("Shortcuts.inc"); int n;
            switch (k)
            {
                case "settings": Bang("!ActivateConfig \"TheDarkRoot\\Settings\" \"Settings.ini\""); break;
                case "report": SorunRaporu(); break;
                case "repair": Onar(a); break;
                case "layoutsave": DuzenKaydet(); break;
                case "layouts": Ac(() => new DuzenKutu(DuzenK, y => Ekle("layoutload " + y))); break;
                case "layoutload": DuzenYukle(a); break;
                case "shortcuts": int.TryParse(a, out n); Pencere(() => KisayolKutu.Ac(kisayol, Math.Max(0, Math.Min(3, n)))); break;
                case "boot": AcilisGoster(); break;
                case "saver": Thread.Sleep(700); Koru(); break;
                case "lights": if (Davranis("IsikUyumu") != "1") Soz(D.T("IŞIK UYUMU KAPALI")); else Isik.Guncelle(true); break;
                case "terminal": Pencere(TerminalKutu.Ac); break;
                case "secret": Pencere(() => GizliKutu.Ac(Path.Combine(Notlar, "Secret.dat"))); break;
                case "notesearch": Pencere(() => NotAra.Ac(Notlar)); break;
                case "search": Pencere(() => AraKutu.Ac(kisayol)); break;
                case "clipboard": Pencere(PanoKutu.Ac); break;
                case "ocr": Pencere(() => EkranSec.Ac(false, (b, r, c) => YaziOku(b))); break;
                case "pick": Pencere(() => EkranSec.Ac(true, (b, r, c) => { string h = EkranSec.Onalti(c); if (Pano.Koy(h)) Bildirim.Goster(D.F("{0} kopyalandı", h), "RGB " + c.R + ", " + c.G + ", " + c.B); })); break;
                case "focus": Odak.Degis(); break;
                case "translate": Secim.Ac(); break;
                case "startup": Ac(() => new AcilisKutu()); break;
                case "usb": Pencere(UsbKutu.Ac); break;
                case "netuse": Ac(() => new AgKutu()); break;
                case "duplicates": Ac(() => new KopyaKutu()); break;
                case "folderbackup": Ac(() => new YedekKutu(Path.Combine(Klasor, "yedek.txt"))); break;
                case "week": HaftaAc(); break;
                default: Not("komut", new Exception(D.T("bilinmeyen istek: ") + k)); break;
            }
        }

        // ---- sorun raporu ve onarma
        static void SorunRaporu()
        {
            Soz(D.T("RAPOR HAZIRLANIYOR")); string z = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), D.T("TDRainmeter Sorun Raporu.zip")); var ek = new List<string>(); lock (hatalar) foreach (var h in hatalar) ek.Add(D.T("Yardımcı hatası, ") + h.Key + ": " + h.Value); try { using (var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"SOFTWARE\HWiNFO64\VSB")) ek.Add(D.T("HWiNFO Gadget satırları: ") + (r == null ? D.T("yok") : string.Join(", ", r.GetValueNames().Where(q => q.StartsWith("Label")).Select(q => Convert.ToString(r.GetValue(q)))))); } catch { }
            string s = Rapor.Uret(z, Kok, Klasor, RmIni, RmExe, ek); Soz(D.T("RAPOR MASAÜSTÜNDE")); Bildir(D.T("Sorun raporu hazır"), s + " " + D.T("Masaüstündeki TDRainmeter Sorun Raporu.zip dosyasını gönderin."));
        }
        static void Onar(string a)   // boş: bütün paket; "System\Drives": yalnız o panel
        {
            string p = a.Replace('\\', '/').Trim(); if (p != "" && !Regex.IsMatch(p, @"^[\w ]+(/[\w ]+)?$")) return; Soz(D.T("ONARILIYOR")); List<string> kalan; int n = Onarim.Onar(Kok, p, out kalan); int ay = Koruma.Bak(Path.Combine(Kaynak, "Settings"), Notlar, Path.Combine(Klasor, "ayar-kopyasi")); if (p != "") Bang("!Refresh \"TheDarkRoot\\" + p.Replace('/', '\\') + "\""); else if (n + ay > 0) Bang(Yenile);
            Soz(p != "" ? D.T("PANEL ONARILDI") : n + ay == 0 && kalan.Count == 0 ? D.T("PAKET SAĞLAM") : D.F("{0} DOSYA ONARILDI", n + ay)); if (kalan.Count > 0) Bildir(D.T("Kurulum gerekli"), D.F("{0} dosya ({1} gibi) buradan onarılamıyor. Paketi yeniden kurun; ayarlarınız korunur.", kalan.Count, Path.GetFileName(kalan[0])));
        }

        // ---- adlı düzenler
        static void DuzenKaydet()
        {
            string ad = Duzen.AdTemizle(Pencerede(() => Kutu.Yaz(D.T("DÜZENİ KAYDET"), D.T("Panellerin yerini, boyunu, rengini ve açık olanları hangi adla kaydedelim?"), ""))); if (ad == "") return; string y = Path.Combine(DuzenK, ad + ".txt"); if (File.Exists(y) && !Pencerede(() => Kutu.Sor(D.T("DÜZEN VAR"), D.F("{0} adlı düzen var. Üstüne yazılsın mı?", ad), D.T("YAZ")))) return; Duzen.Kaydet(y, Path.Combine(Kaynak, "Settings"), RmIni); Soz(D.T("DÜZEN KAYDEDİLDİ"));
        }
        static void DuzenYukle(string y)
        {
            if (!File.Exists(y) || !Path.GetFullPath(y).StartsWith(Path.GetFullPath(DuzenK), StringComparison.OrdinalIgnoreCase)) { Soz(D.T("DÜZEN BULUNAMADI")); return; } string ay = Path.Combine(Kaynak, "Settings"); var once = Inc.Oku(Ayar("Layout.inc"));
            Gecis.Yap(() =>
            {
                var yer = Duzen.Yukle(y, ay); var t = Inc.Oku(Ayar("Theme.inc")); string r; if (t.TryGetValue("Renk", out r) && !File.Exists(Path.Combine(Kaynak, "Themes", r + ".inc"))) { Inc.Yaz(Ayar("Theme.inc"), "Renk", "Blue"); if (Hazir.ContainsKey(r)) Ekle("theme " + r); } var son = Inc.Oku(Ayar("Layout.inc")); var b = new StringBuilder();
                foreach (var p in Paneller()) { string e, s, an = "Acik_" + p.Key; once.TryGetValue(an, out e); son.TryGetValue(an, out s); if (e == s) continue; if (s == "0") b.Append("[!DeactivateConfig \"").Append(p.Value).Append("\"]"); else if (!(p.Value.StartsWith(@"TheDarkRoot\qBot") && son.ContainsKey("qBotAcik") && son["qBotAcik"] == "0")) b.Append("[!ActivateConfig \"").Append(p.Value).Append("\" \"").Append(p.Value.Substring(p.Value.LastIndexOf('\\') + 1)).Append(".ini\"]"); }
                Tema.Oku(Kaynak); Bang(b + "[" + Yenile + "]"); if (yer.Count > 0) { Thread.Sleep(1200); Bang(string.Concat(yer.Select(q => "[!Move " + q.Value.X + " " + q.Value.Y + " \"" + q.Key + "\"]"))); }
            }); Isik.Guncelle(); Soz(D.T("DÜZEN UYGULANDI"));
        }
        public static IEnumerable<KeyValuePair<string, string>> Paneller()   // "Drives" -> "TheDarkRoot\System\Drives"
        {
            foreach (var f in Directory.GetFiles(Kok, "*.ini", SearchOption.AllDirectories)) { string d = Path.GetDirectoryName(f), ad = Path.GetFileName(d); if (Path.GetFileNameWithoutExtension(f) != ad || ad == "Settings" || ad == "Setup" || d.Contains("@Resources")) continue; yield return new KeyValuePair<string, string>(ad.Replace(" ", ""), "TheDarkRoot" + d.Substring(Kok.Length).Replace('/', '\\')); }
        }

        // ---- açılış sahnesi ve ekran koruyucu
        // Rainmeter'ın kendi kurucusuyla (.rmskin) kurulduktan sonraki ilk açılış. Paket @Resources\Package.txt bırakır; kurucu eski klasörü Skins\@Backup'a taşır.
        // Notlar, şifreli not ve bütün seçimler oradan ya da ayar-kopyasi klasöründen (hangisi yeniyse) geri gelir. Dosyada 2 yazıyorsa kullanıcı pencerede seçim yapmaya başlamıştır: rengine, diline ve yerleşimine dokunulmaz.
        public static bool PaketTasi(string kaynak, string skinler, string ayna, string notlar, bool turkce)
        {
            string im = Path.Combine(kaynak, "Package.txt"); if (!File.Exists(im)) return false; bool gec = File.ReadAllText(im).Trim() == "2"; string eski = Path.Combine(skinler, "@Backup", "TheDarkRoot");
            Func<string, string, string> bul = (yer, ad) => new[] { Path.Combine(eski, yer, ad), Path.Combine(ayna, ad) }.Where(q => { try { return File.Exists(q) && !Koruma.Bozuk(q); } catch { return false; } }).OrderByDescending(q => File.GetLastWriteTimeUtc(q)).FirstOrDefault();
            string ny = Path.Combine("Desktop", "Notes"); Directory.CreateDirectory(notlar);
            foreach (var ad in new[] { "Notes.txt", "Notes 2.txt", "Notes 3.txt", "Notes 4.txt", "Secret.dat" }) { string e = bul(ny, ad), h = Path.Combine(notlar, ad); if (e != null && (ad != "Secret.dat" || !File.Exists(h))) { File.Copy(e, h, true); Inc.Diske(h); } }
            {
                string ayar = Path.Combine(kaynak, "Settings"), ay = Path.Combine("@Resources", "Settings"); bool dilVar = false;
                foreach (var yol in Directory.GetFiles(ayar, "*.inc"))
                {
                    string ad = Path.GetFileName(yol), e = bul(ay, ad); if (e == null || gec && ad != "Theme.inc" && ad != "Behavior.inc") continue; if (ad == "Language.inc") dilVar = true; var o = Inc.Oku(e); var y = Inc.Oku(yol); var l = new List<KeyValuePair<string, string>>(); Action<string, string> koy = (k, v) => l.Add(new KeyValuePair<string, string>(k, v)); string t;
                    if (ad == "Theme.inc")   // ek ve özel renklerin resimleri pakette yok: hazır renkle açılır, seçilen renk hemen ardından üretilir
                    {
                        foreach (var k in new[] { "OzelRenk", "DuvarRenk" }) if (o.TryGetValue(k, out t) && Regex.IsMatch(t, @"^\d+,\d+,\d+$")) koy(k, t); if (o.TryGetValue("EkranSecimi", out t) && t == "elle") { koy("EkranSecimi", t); if (o.TryGetValue("Ekran", out t) && File.Exists(Path.Combine(kaynak, "Scales", t + " M.inc"))) koy("Ekran", t); }
                        string r = ""; if (gec) { } else if (!o.TryGetValue("Istenen", out r) || r == "") o.TryGetValue("Renk", out r); if (Renkler.Contains(r ?? "")) koy("Renk", r); else if (!string.IsNullOrEmpty(r) && (Hazir.ContainsKey(r) || (r == "Custom" || r == "Wallpaper") && l.Any(q => q.Key == RenkAdi(r)))) koy("Istenen", r);
                    }
                    else foreach (var q in o) { if (!y.ContainsKey(q.Key) || y[q.Key] == q.Value || q.Key == "Surum" || q.Key == "GunduzTema" || q.Key == "GeceTema" && (q.Value == "Custom" || q.Value == "Wallpaper")) continue; koy(q.Key, q.Value); }
                    if (ad == "Layout.inc" && o.TryGetValue("Acik_SideLeft", out t) && t != "0") { l.RemoveAll(q => q.Key == "Acik_MusicBar"); koy("Acik_MusicBar", "1"); }
                    Inc.YazCok(yol, l);
                }
                if (!dilVar && !turkce && !gec) Inc.Yaz(Path.Combine(ayar, "Language.inc"), "Dil", "English");   // ilk kurulumda Windows'un dili
            }
            // hazır klasörler: Windows'ta taşınmış olabilir (OneDrive), gerçek yeri yazılır
            string kis = Path.Combine(kaynak, "Settings", "Shortcuts.inc"), ev = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var yer2 = new Dictionary<string, Environment.SpecialFolder> { { "Desktop", Environment.SpecialFolder.DesktopDirectory }, { "Documents", Environment.SpecialFolder.MyDocuments }, { "Pictures", Environment.SpecialFolder.MyPictures }, { "Music", Environment.SpecialFolder.MyMusic }, { "Videos", Environment.SpecialFolder.MyVideos } };
            if (ev != "") Inc.YazCok(kis, Inc.Oku(kis).Where(q => q.Value.IndexOf("%USERPROFILE%", StringComparison.OrdinalIgnoreCase) >= 0).Select(q => { string v = Regex.Replace(q.Value, "%USERPROFILE%", _ => ev, RegexOptions.IgnoreCase), son = q.Value.Substring(q.Value.LastIndexOf('\\') + 1), p = ""; if (yer2.ContainsKey(son) && q.Value.Equals("%USERPROFILE%\\" + son, StringComparison.OrdinalIgnoreCase)) p = Environment.GetFolderPath(yer2[son]); return new KeyValuePair<string, string>(q.Key, p != "" ? p : v); }).ToList());
            File.Delete(im); return true;
        }
        static bool paketAcilisi;   // o açılışta sahne gösterilmez, Kurulum penceresinin üstünü örter
        static void PaketKur()
        {
            if (!PaketTasi(Kaynak, Skinler, Path.Combine(Klasor, "ayar-kopyasi"), Notlar, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr")) return; paketAcilisi = true; D.Bak(); BosAd(); OrnekNot(); for (int i = 0; i < 100 && !PencereHazir; i++) Thread.Sleep(100); if (PencereHazir) Yeniden(); Bang(Yenile);
        }
        static void OrnekNot()   // değiştirilmemiş örnek not seçilen dilde durur
        {
            string n = Path.Combine(Notlar, "Notes.txt"), y = Path.Combine(Kaynak, "Languages"), b = Path.Combine(y, D.En ? "Notes Turkish.txt" : "Notes English.txt"), h = Path.Combine(y, D.En ? "Notes English.txt" : "Notes Turkish.txt"); if (File.Exists(n) && File.Exists(b) && File.Exists(h) && File.ReadAllText(n).Trim() == File.ReadAllText(b).Trim()) File.Copy(h, n, true);
        }
        static void Ilk() { for (int i = 0; i < 100 && !PencereHazir; i++) Thread.Sleep(100); if (!PencereHazir) return; UsbHazir(); if (Davranis("Animasyon") != "0" && Davranis("AcilisSahnesi") != "0" && Acilis.Gerekli(Klasor) && !paketAcilisi) AcilisGoster(); Isik.Guncelle(); }
        static void UsbHazir() { Pencere(UsbKutu.Bak); }
        static void AcilisGoster()
        {
            var l = new List<string[]>(); Func<string, string, string> reg = (y, k) => { try { using (var r = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(y)) return r == null ? "" : Regex.Replace(Convert.ToString(r.GetValue(k)), @"\s+", " ").Trim(); } catch { return ""; } }; string c = Regex.Replace(reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString"), @"\s*(\d+-Core )?Processor.*$|\(R\)|\(TM\)", ""); l.Add(new[] { D.T("işlemci"), c == "" ? D.F("{0} çekirdek", Environment.ProcessorCount) : c }); l.Add(new[] { D.T("bellek"), Teshis.Bellek_() }); foreach (var d in DriveInfo.GetDrives()) try { if (d.IsReady && d.DriveType == DriveType.Fixed && l.Count < 6) l.Add(new[] { D.T("disk ") + d.Name.Substring(0, 2), D.F("{0} boş", Dosyalar.Yazi(d.TotalFreeSpace)) }); } catch { }
            AgBilgi(); string ip; lock (kilit) d_("ip", out ip); l.Add(new[] { D.T("ağ"), ip == "" ? D.T("bağlantı yok") : ip }); l.Add(new[] { D.T("paneller"), D.F("{0} hazır", Paneller().Count()) }); l.Add(new[] { "root@TheDarkRoot", D.T("HOŞ GELDİNİZ") }); Pencere(() => Acilis.Goster(l));
        }
        static bool d_(string k, out string v) { if (d.TryGetValue(k, out v)) return true; v = ""; return false; }
        
        static void Koru() { string r = Renk; Pencere(() => Koruyucu.Goster(Kaynak, r, Calan)); }
        static Dictionary<string, string> medya = new Dictionary<string, string>(); static DateTime medyaAn;
        static Dictionary<string, string> Medya_() { string y = Path.Combine(Klasor, "media.txt"); try { var an = File.GetLastWriteTimeUtc(y); if (an != medyaAn) { medyaAn = an; medya = Inc.Oku(y); } if ((DateTime.UtcNow - an).TotalSeconds > 30) return new Dictionary<string, string>(); } catch { } return medya; }
        static string M(string k) { string v; return Medya_().TryGetValue(k, out v) ? v : ""; }
        static bool Caliyor { get { return M("state").ToUpperInvariant() == "PLAYING"; } }
        static string Calan() { if (!Caliyor) return ""; string a = M("artist"); return M("title") + (a == "" ? "" : "  ·  " + a); }

        // ---- saniyelik ve yarım dakikalık işler
        static void Saniye()
        {
            if (D.Bak()) Ekle("language");   // Language.inc elle değiştirilince
            Odak.Bak(); int n; if (!int.TryParse(Davranis("EkranKoruyucu"), out n) || n < 1 || Koruyucu.Acik || Oyun.Suruyor) return; if (Koruyucu.Bosta() < n * 60) return; if (Caliyor && M("kind") == "video") return; if (TamEkranPencere()) return; Koru();
        }
        static bool TamEkranPencere() { var h = W.GetForegroundWindow(); if (h == IntPtr.Zero || h == W.GetShellWindow()) return false; string c = W.Sinif(h); if (c == "WorkerW" || c == "Progman" || c == "RainmeterMeterWindow") return false; W.RECT r; W.GetWindowRect(h, out r); var e = Screen.FromHandle(h).Bounds; return r.L <= e.Left && r.T <= e.Top && r.R >= e.Right && r.B >= e.Bottom; }
        static DateTime dakikaAn = DateTime.MinValue, diskAn = DateTime.MinValue, acilisAn = DateTime.MinValue;
        static void Dakika()
        {
            var simdi = DateTime.UtcNow; double dk = dakikaAn == DateTime.MinValue ? 0 : Math.Min(2, (simdi - dakikaAn).TotalMinutes); dakikaAn = simdi; var ag = Hafta.Ag(); double c = 0, g = 0; try { string f = Path.Combine(Klasor, "temp.txt"); if ((simdi - File.GetLastWriteTimeUtc(f)).TotalSeconds < 60) { var p = File.ReadAllText(f).Trim().Split(' '); c = double.Parse(p[0], CultureInfo.InvariantCulture); g = double.Parse(p[1], CultureInfo.InvariantCulture); } } catch { }
            lock (Hafta.K) { if (dk > 0) Hafta.Ekle(Path.Combine(Klasor, "gunler.txt"), DateTime.Now, dk, ag[0], ag[1], c, g); if (dk > 0 && Caliyor && M("kind") != "video" && M("title") != "") Hafta.Dinle(Path.Combine(Klasor, "dinleme.txt"), DateTime.Now, Calan(), dk); }
            if ((simdi - diskAn).TotalMinutes > 60) { diskAn = simdi; var l = new List<KeyValuePair<string, long>>(); foreach (var x in DriveInfo.GetDrives()) try { if (x.IsReady && x.DriveType == DriveType.Fixed) l.Add(new KeyValuePair<string, long>(x.Name.Substring(0, 1), x.TotalFreeSpace)); } catch { } foreach (var t in DiskTahmin.Yaz(Path.Combine(Klasor, "diskler.txt"), DateTime.Now, l)) Koy("fill_" + t.Key, t.Value > 0 ? t.Value.ToString() : ""); }
            if ((simdi - acilisAn).TotalSeconds > 60) { acilisAn = simdi; foreach (var o in Acilislar.Yeniler(Path.Combine(Klasor, "acilislar.txt"))) { string ad = o.Ad; Pencere(() => Bildirim.Goster(D.T("Açılışa yeni program eklendi"), D.F("{0} artık Windows ile birlikte başlayacak. İncelemek için tıklayın.", ad), 15, () => { var k = new AcilisKutu(); k.Show(); k.Activate(); })); } }
            string yd = Path.Combine(Klasor, "yedek.txt"); if (File.Exists(yd)) { var y = YedekAyar.Oku(yd); if (y.Zamani(DateTime.Now) && !KlasorYedek.Suruyor && KlasorYedek.Denetle(y) == "") new Thread(() => { try { string s = KlasorYedek.Yap(y, q => { }); y = YedekAyar.Oku(yd); y.Son = DateTime.Now.ToString("yyyyMMdd"); y.Yaz(yd); Bildir(D.T("Klasör yedeği"), s); } catch (Exception x) { Not("yedek", x); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start(); }
            if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour >= 20) { string h = Path.Combine(Klasor, "hafta.txt"), b = DateTime.Now.ToString("yyyyMMdd"); if (!File.Exists(h) || File.ReadAllText(h) != b) { File.WriteAllText(h, b); Pencere(() => { if (Davranis("Bildirim") != "0") Bildirim.Goster(D.T("Haftalık rapor hazır"), D.T("Bilgisayarın bu haftaki özetini görmek için tıklayın."), 15, HaftaAc); }); } }
        }
        static void HaftaAc()
        {
            List<Hafta.Gun> g; List<KeyValuePair<string, double>> m; lock (Hafta.K) { g = Hafta.Oku(Path.Combine(Klasor, "gunler.txt")); m = Hafta.EnCok(Path.Combine(Klasor, "dinleme.txt"), DateTime.Now, 5); } int k = 0; string y = Path.Combine(Klasor, "outages.txt"); if (File.Exists(y)) { var gun = new HashSet<string>(Enumerable.Range(0, 7).Select(i => DateTime.Today.AddDays(-i).ToString("dd.MM", CultureInfo.InvariantCulture))); k = File.ReadAllLines(y).Count(q => q.Length > 5 && gun.Contains(q.Substring(0, 5))); } Ac(() => new HaftaKutu(g, m, k));
        }
        public static List<string[]> EnCok()   // ad, işlemci %, bellek
        {
            if (!surekli) { Surecler(); Thread.Sleep(2100); Surecler(); } var o = new List<string[]>(); lock (kilit) for (int i = 1; i <= 5; i++) { string v; if (d.TryGetValue("p" + i, out v)) { var p = v.Split('|'); if (p.Length >= 3) o.Add(p); } } return o;
        }
        static void YaziOku(Bitmap b)
        {
            Soz(D.T("YAZI OKUNUYOR")); new Thread(() => { string t = null, h = ""; try { t = Okuyucu.Oku(b); if (t == null) h = D.T("Windows'ta yazı tanıma dili yok. Ayarlar > Zaman ve dil > Dil bölümünden Türkçe için optik karakter tanımayı ekleyin."); } catch (Exception x) { h = D.T("Yazı okunamadı: ") + x.Message; } b.Dispose(); Pencere(() => { if (string.IsNullOrWhiteSpace(t)) { Bildirim.Goster(D.T("Yazı bulunamadı"), h == "" ? D.T("Seçilen alanda okunabilir yazı yok.") : h, 10); return; } Pano.Koy(t); var k = new MetinKutu(D.T("EKRANDAKİ YAZI"), t).Kopyala(); k.Alt.Text = D.T("Metin panoya kopyalandı. Düzeltip yeniden kopyalayabilirsiniz."); k.Show(); k.Activate(); }); }) { IsBackground = true }.Start();
        }
    }
}
