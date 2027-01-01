# Oynatıcı panelinin zincirini adım adım denetler. Hiçbir şeyi değiştirmez.
$ErrorActionPreference = 'SilentlyContinue'
$k = Join-Path $env:LOCALAPPDATA 'TDRainmeter'; $m = Join-Path $k 'media.txt'
# ---------- dil: yazılar kodda Türkçe durur, İngilizceleri aşağıdaki listededir (Settings\Language.inc: Dil=Turkish ya da English)
$script:Dil = ''; $script:DilAn = [DateTime]::MinValue; $script:DilYol = Join-Path (Split-Path -Parent $PSScriptRoot) 'Settings/Language.inc'
$script:CEV = New-Object 'Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
foreach ($s in @'
Bir müzik, film ya da YouTube sekmesi açıkken çalıştırın.=>Run this while music, a movie or a YouTube tab is open.
Film görüntüsü=>Movie picture
Kapı 8974=>Port 8974
Köprü=>Bridge
SORUN=>PROBLEM
Son uyarılar=>Last warnings
Sorun varsa bu pencerenin ekran görüntüsünü gönderin.=>If there is a problem, send a screenshot of this window.
TAMAM=>OK
TDRainmeter oynatıcı denetimi=>TDRainmeter player check
Video kimliği=>Video ID
Video penceresi=>Video window
WebView2 eklentisi=>WebView2 plugin
WebView2 çalışmıyor (yalnız video açıkken çalışır)=>WebView2 is not running (it runs only while a video is open)
WebView2 çalışıyor=>WebView2 is running
Yerel oynatıcılar=>Local players
bağlı=>connected
bağlı değil=>not connected
bilgi=>info
bulunamadı=>not found
dinleyen yok=>nobody is listening
dinliyor:=>listening:
hiç çalışmamış=>has never run
indirilemedi ya da yok=>could not be downloaded or missing
kurulu görünmüyor=>does not seem to be installed
oynatıcının penceresi bulunamadı=>the player window was not found
oynatıcının penceresi küçültülmüş=>the player window is minimized
panele yansıtılıyor=>mirrored to the panel
parça bilgisi gelmiyor=>no track information
yardımcı açılmadı=>helper did not start
yardımcı çalışıyor, {0} kaynak, seçili: {1}=>helper running, {0} source[s], selected: {1}
yok=>none
{0} saniyedir yazmıyor=>no update for {0} seconds
Çalan=>Playing
çalışıyor=>running
'@ -split "`r?`n") { $i = $s.IndexOf('=>'); if ($i -gt 0) { $script:CEV[$s.Substring(0, $i)] = $s.Substring($i + 2) } }
function Dil-Bak {
    try { $an = [IO.File]::GetLastWriteTimeUtc($script:DilYol); if ($an -ne $script:DilAn) { if ([IO.File]::ReadAllText($script:DilYol) -match '(?m)^Dil=(\w+)') { $script:DilAn = $an; $script:Dil = $matches[1] } } } catch { }
}
function T([string]$s) {
    if ($script:Dil -ne 'English') { return $s }
    $k = $s.Trim(); $o = $null; if ($k -and $script:CEV.TryGetValue($k, [ref]$o)) { $i = $s.IndexOf($k, [StringComparison]::Ordinal); return $s.Substring(0, $i) + $o + $s.Substring($i + $k.Length) }
    $s
}
function F([string]$f, [object[]]$a) {   # {0} yerine değer; [S] İngilizce çoğul eki, ilk değer 1 ise düşer
    $t = [regex]::Replace((T $f), '\[([sS])\]', $(if ("$($a[0])" -eq '1') { '' } else { '$1' })); [string]::Format([Globalization.CultureInfo]::InvariantCulture, $t, $a)
}
Dil-Bak
function Yaz([bool]$iyi, [string]$ad, [string]$soz) { Write-Host ('  {0}  {1,-22} {2}' -f $(if ($iyi) { (T 'TAMAM') } else { (T 'SORUN') }), $ad, $soz) -ForegroundColor $(if ($iyi) { 'Green' } else { 'Yellow' }) }
Write-Host ''; Write-Host (T '  TDRainmeter oynatıcı denetimi') -ForegroundColor Cyan; Write-Host (T '  Bir müzik, film ya da YouTube sekmesi açıkken çalıştırın.'); Write-Host ''
$d = @{}; if (Test-Path -LiteralPath $m) { foreach ($s in [IO.File]::ReadAllLines($m)) { if ($s -match '^(\w+)=(.*)$') { $d[$matches[1]] = $matches[2] } } }
$yas = if ($d.t) { [int]([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() - [long]$d.t) } else { -1 }
$kopru = $yas -ge 0 -and $yas -lt 20
Yaz $kopru (T 'Köprü') $(if ($kopru) { (T 'çalışıyor') } elseif ($yas -ge 0) { (F '{0} saniyedir yazmıyor' $yas) } else { (T 'hiç çalışmamış') })
$b = Get-NetTCPConnection -LocalPort 8974 -State Listen | Select-Object -First 1
Yaz ([bool]$b) (T 'Kapı 8974') $(if ($b) { (T 'dinliyor: ') + (Get-Process -Id $b.OwningProcess).ProcessName } else { (T 'dinleyen yok') })
Yaz ($d.source -match 'tdr') 'TDRainmeter Media' $(if ($d.source -match 'tdr') { (T 'bağlı') } else { (T 'bağlı değil') })
Write-Host (((T '  bilgi') + '  {0,-22} {1}') -f 'WebNowPlaying', $(if ($d.source -match 'wnp') { (T 'bağlı') } else { (T 'bağlı değil') }))
Yaz ($d.host -eq '1') (T 'Yerel oynatıcılar') $(if ($d.host -eq '1') { (F 'yardımcı çalışıyor, {0} kaynak, seçili: {1}' $d.count, $d.id) } else { (T 'yardımcı açılmadı') })
if ($d.kind -eq 'video' -and $d.id -match '^(sys|win):') { Yaz ($d.view -eq 'ayna') (T 'Film görüntüsü') $(switch ($d.view) { 'ayna' { (T 'panele yansıtılıyor') } 'kucuk' { (T 'oynatıcının penceresi küçültülmüş') } default { (T 'oynatıcının penceresi bulunamadı') } }) }
if ($d.error) { Write-Host (((T '  bilgi') + '  {0,-22} {1}') -f (T 'Son uyarılar'), $d.error) }
Yaz ([bool]$d.title) (T 'Çalan') $(if ($d.title) { "$($d.player_name): $($d.title) ($($d.state))" } else { (T 'parça bilgisi gelmiyor') })
Yaz ($d.cover -and (Test-Path -LiteralPath $d.cover)) 'Kapak' $(if ($d.cover) { $d.cover } else { (T 'indirilemedi ya da yok') })
Write-Host (((T '  bilgi') + '  {0,-22} {1}') -f (T 'Video kimliği'), $(if ($d.video) { $d.video } else { (T 'yok') }))
$w = $null; foreach ($y in 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'HKLM:\SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'HKCU:\Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}') { if (-not $w) { $w = (Get-ItemProperty $y).pv } }
Yaz ([bool]$w) 'WebView2 (Windows)' $(if ($w) { $w } else { (T 'kurulu görünmüyor') })
$r = Get-Process Rainmeter | Select-Object -First 1; $yer = @(Join-Path $env:APPDATA 'Rainmeter\Plugins\WebView2.dll'); if ($r.Path) { $yer += Join-Path (Split-Path -Parent $r.Path) 'Plugins\WebView2.dll' }
$dll = $yer | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
Yaz ([bool]$dll) (T 'WebView2 eklentisi') $(if ($dll) { $dll } else { (T 'bulunamadı') })
Yaz ([bool](Get-Process msedgewebview2)) (T 'Video penceresi') $(if (Get-Process msedgewebview2) { (T 'WebView2 çalışıyor') } else { (T 'WebView2 çalışmıyor (yalnız video açıkken çalışır)') })
Write-Host ''; Write-Host (T '  Sorun varsa bu pencerenin ekran görüntüsünü gönderin.')
