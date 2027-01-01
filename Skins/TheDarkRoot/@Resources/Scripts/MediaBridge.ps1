# Tarayıcıdaki TDRainmeter Media (ya da WebNowPlaying) uzantısı ve bilgisayardaki oynatıcılar -> oynatıcı paneli (Windows PowerShell 5.1)
# Bilgisayardaki oynatıcıları, film görüntüsünü ve panelde açılan dosyaları TDRHost.dll yönetir (kaynağı: MediaHost.cs ve MediaExtra.cs).
# Uzantı bu bilgisayardaki 8974 kapısına bağlanır; dışarıdan bağlantı kabul edilmez.
# Çalan parçanın bilgisi %LOCALAPPDATA%\TDRainmeter\media.txt dosyasına, kapağı aynı klasöre yazılır.
# Paneldeki düğmeler cmd_*.txt dosyası bırakır; izin verilen komutlar Komutlar işlevinde sayılıdır.
param([int]$Kapi = 8974, [switch]$Deneme, [string]$Yardimci = (Join-Path $PSScriptRoot 'TDRHost.dll'))
$ErrorActionPreference = 'Stop'
$inv = [Globalization.CultureInfo]::InvariantCulture
[Threading.Thread]::CurrentThread.CurrentCulture = $inv
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor 3072
$klasor = Join-Path $env:LOCALAPPDATA 'TDRainmeter'
[void][IO.Directory]::CreateDirectory($klasor)
$dosya = Join-Path $klasor 'media.txt'
$utf8 = New-Object Text.UTF8Encoding($false)
$kilit = New-Object Threading.Mutex($false, 'Local\TDRainmeterMedia')
try { $benim = $kilit.WaitOne(0) } catch [Threading.AbandonedMutexException] { $benim = $true }
if (-not $benim) { return }

# İki uzantı aynı anda bağlı olabilir. Her birinin bağlantısı ve bilgisi ayrı tutulur; TDRainmeter Media önceliklidir.
$script:yuva = @{}
foreach ($k in 'tdr', 'wnp') { $script:yuva[$k] = @{ ad = $k; ist = $null; akis = $null; d = @{}; parca = (New-Object IO.MemoryStream) } }
$script:kapakAdres = ''; $script:kapak = ''; $script:yedek = ''

$script:elle = ''; $script:an = @{}; $script:son = ''; $script:sira = @()
$script:hazir = $false; $script:Medya = $null; $script:yHata = ''
try { $p = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($Yardimci)); $script:Medya = $p.GetType('TDR.Medya', $true); $script:AdT = $p.GetType('TDR.Ad', $true); $script:Medya::Ayarlar = Join-Path (Split-Path -Parent $PSScriptRoot) 'Settings'; $script:Medya::Baslat($klasor); $script:hazir = $true } catch { $script:yHata = "$($_.Exception.Message)" }   # yüklenemezse yalnız tarayıcı uzantısı çalışır

function Kaynaklar {   # çalan ya da duran her oynatıcı; en önemlisi başta
    $l = @()
    foreach ($k in 'tdr', 'wnp') {
        $y = $script:yuva[$k]; if (-not $y.ist -or -not $y.d['TITLE'] -or 'PLAYING', 'PAUSED' -notcontains $y.d['STATE']) { continue }
        if ($k -eq 'wnp' -and @($l | Where-Object { $_.d['TITLE'] -eq $y.d['TITLE'] }).Count) { continue }
        $l += @{ id = $k; y = $y; d = $y.d; surec = 'tarayici'; tur = $(if ($y.d['VIDEO'] -and $y.d['PLAYER_NAME'] -eq 'YouTube') { 'video' } else { 'music' }) }
    }
    if ($script:hazir) {
        foreach ($c in $script:Medya::Liste()) {
            if ('PLAYING', 'PAUSED' -notcontains $c.Durum) { continue }
            $tarayici = $script:AdT::TarayiciMi($c.Surec)
            if ($tarayici -and @($l | Where-Object { $_.d['TITLE'] -eq $c.Baslik }).Count) { continue }   # uzantıdan zaten geliyor
            $l += @{ id = $c.Id; y = $null; surec = $(if ($tarayici) { 'tarayici' } else { $c.Surec }); tur = $c.Tur; k = $c
                d = @{ PLAYER_NAME = Temiz $c.Ad; TITLE = Temiz $c.Baslik; ARTIST = Temiz $c.Sanatci; ALBUM = Temiz $c.Album; STATE = $c.Durum; VIDEO = ''
                    POSITION_SECONDS = [string][Math]::Floor($c.Konum); DURATION_SECONDS = [string][Math]::Floor($c.Sure) } }
        }
    }
    $simdi = [DateTime]::UtcNow; $var = @{}
    foreach ($x in $l) {   # en son çalmaya başlayan öne geçer
        $var[$x.id] = 1; $c = $x.d['STATE'] -eq 'PLAYING'
        if (-not $script:an.ContainsKey($x.id)) { $script:an[$x.id] = @{ c = $false; an = [DateTime]::MinValue } }
        $a = $script:an[$x.id]; if ($c -and -not $a.c) { $a.an = $simdi }; $a.c = $c
        $x.puan = $a.an.Ticks + $(if ($c) { 4000000000000000000 } else { 0 })
    }
    foreach ($k in @($script:an.Keys)) { if (-not $var[$k]) { $script:an.Remove($k) } }
    $script:sira = @($l | Sort-Object { $_.puan } -Descending)
}
function Secili {   # elle seçilen kaynak; yoksa en son çalan
    if ($script:elle) { foreach ($x in $script:sira) { if ($x.id -eq $script:elle) { return $x } }; $script:elle = '' }
    if ($script:sira.Count) { return $script:sira[0] }
    return @{ id = ''; y = $null; surec = ''; tur = 'music'; d = @{}; k = $null }
}
function Yaz-Dosya([bool]$zorla) {
    $x = Secili; $d = $x.d; $c = $x.k; $gorunum = 'yok'; $duzey = -1; $kapak = $script:kapak; $sar = $false; $kar = ''; $yin = ''
    if ($script:hazir) { $script:Medya::Sec($x.id); if ($x.id) { $gorunum = $script:Medya::Gorunum; $duzey = $script:Medya::SesDuzeyi($x.surec) } }
    if ($c) { $kapak = $c.Kapak; $sar = $c.Sarar; $kar = $(if ($c.Karistir) { 1 } else { 0 }); $yin = $c.Yinele } elseif ($x.id) { $sar = $true }
    $l = @("connected=$(if ($script:yuva.tdr.ist -or $script:yuva.wnp.ist) { 1 } else { 0 })", "host=$(if ($script:hazir) { 1 } else { 0 })", "source=$(@('tdr', 'wnp' | Where-Object { $script:yuva[$_].ist }) -join '+')", "cover=$(if ($d['TITLE']) { $kapak })",
        "id=$($x.id)", "kind=$($x.tur)", "view=$gorunum", "volume=$duzey", "seekable=$(if ($sar) { 1 } else { 0 })", "shuffle=$kar", "repeat=$yin", "count=$($script:sira.Count)", "manual=$(if ($script:elle) { 1 } else { 0 })",
        "color=$(if ($script:hazir) { $script:Medya::KapakRengi })", "sleep=$(if ($script:hazir) { $script:Medya::UykuKalan })", "favorite=$(if ($script:hazir -and $script:Medya::Favori) { 1 } else { 0 })", "cinema=$(if ($script:hazir -and $script:Medya::Sinema) { 1 } else { 0 })",
        "error=$(Temiz $(if ($script:hazir) { $script:Medya::Hata } else { $script:yHata }))")
    foreach ($k in 'PLAYER_NAME', 'TITLE', 'ARTIST', 'ALBUM', 'STATE', 'POSITION_SECONDS', 'DURATION_SECONDS', 'VIDEO') { $l += ($k.ToLowerInvariant() + '=' + $d[$k]) }
    $t = $l -join "`n"; if (-not $zorla -and $t -eq $script:son) { return }
    $script:son = $t; $sn = [int][Math]::Floor([DateTimeOffset]::UtcNow.ToUnixTimeSeconds()); $g = "$dosya.tmp"
    for ($i = 0; $i -lt 5; $i++) {
        try {
            [IO.File]::WriteAllText($g, "t=$sn`n$t`n", $utf8)
            if ([IO.File]::Exists($dosya)) { [IO.File]::Replace($g, $dosya, [NullString]::Value) } else { [IO.File]::Move($g, $dosya) }
            break
        } catch { Start-Sleep -Milliseconds 40 }   # panel tam o sırada okuyor
    }
}
function Kapat($y) { if ($y.ist) { try { $y.ist.Close() } catch { } }; $y.ist = $null; $y.akis = $null; $y.d = @{}; $y.parca.SetLength(0) }
function Gonder($y, [byte[]]$veri, [int]$tur) {
    $b = New-Object IO.MemoryStream; $b.WriteByte(0x80 -bor $tur)
    if ($veri.Length -lt 126) { $b.WriteByte($veri.Length) } else { $b.WriteByte(126); $b.WriteByte($veri.Length -shr 8); $b.WriteByte($veri.Length -band 255) }
    $b.Write($veri, 0, $veri.Length); $a = $b.ToArray(); $y.akis.Write($a, 0, $a.Length); $y.akis.Flush()
}
function Soyle($y, [string]$s) { Gonder $y $utf8.GetBytes($s) 1 }
function Oku($y, [int]$n) {   # tam n bayt okur
    $b = New-Object byte[] $n; $i = 0
    while ($i -lt $n) { $k = $y.akis.Read($b, $i, $n - $i); if ($k -le 0) { throw 'kapandı' }; $i += $k }
    return , $b
}
function Karsila($yeni) {
    # WebSocket el sıkışması. Yalnızca tarayıcı uzantısı bağlanabilir; web siteleri geri çevrilir.
    $yeni.NoDelay = $true; $a = $yeni.GetStream(); $a.ReadTimeout = 2000; $a.WriteTimeout = 2000
    try {
        $s = New-Object Text.StringBuilder; $b = New-Object byte[] 1
        while (-not $s.ToString().EndsWith("`r`n`r`n")) { if ($s.Length -gt 8192 -or $a.Read($b, 0, 1) -le 0) { throw 'başlık' }; [void]$s.Append([char]$b[0]) }
        $h = $s.ToString()
        if ($h -notmatch '(?im)^Origin:\s*(chrome|moz|safari-web)-extension://' -or $h -notmatch '(?im)^Sec-WebSocket-Key:\s*(\S+)') { throw 'yabancı' }
        $anahtar = [regex]::Match($h, '(?im)^Sec-WebSocket-Key:\s*(\S+)').Groups[1].Value
        $o = [Convert]::ToBase64String([Security.Cryptography.SHA1]::Create().ComputeHash([Text.Encoding]::ASCII.GetBytes($anahtar + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11')))
        $yanit = [Text.Encoding]::ASCII.GetBytes("HTTP/1.1 101 Switching Protocols`r`nUpgrade: websocket`r`nConnection: Upgrade`r`nSec-WebSocket-Accept: $o`r`n`r`n")
        $a.Write($yanit, 0, $yanit.Length)
    } catch { $yeni.Close(); return }
    $y = if ($h -match '^GET /tdr ') { $script:yuva.tdr } else { $script:yuva.wnp }
    Kapat $y; $y.ist = $yeni; $y.akis = $a
    if ($y.ad -eq 'wnp') { Soyle $y 'ADAPTER_VERSION 2.0.7;WNPLIB_REVISION 2' }
}
$SAYI = 'POSITION_SECONDS', 'DURATION_SECONDS'; $METIN = 'PLAYER_NAME', 'TITLE', 'ARTIST', 'ALBUM', 'STATE'
function Temiz([string]$v) { $v = ($v -replace '[\x00-\x1f]', ' ').Trim(); if ($v.Length -gt 300) { $v = $v.Substring(0, 300) }; $v }
function Tam([string]$v) { $x = 0.0; if ([double]::TryParse($v, [Globalization.NumberStyles]::Float, $inv, [ref]$x)) { [string][Math]::Floor($x) } else { '0' } }
function Isle($y, [string]$m) {
    if ($y.ad -eq 'tdr') {   # TDRainmeter Media: her iletide bütün bilgi, JSON
        try { $j = ConvertFrom-Json $m } catch { return }
        $d = @{ SURUM = Tam $j.surum; PLAYER_NAME = Temiz $j.player_name; TITLE = Temiz $j.title; ARTIST = Temiz $j.artist; STATE = Temiz $j.state; POSITION_SECONDS = Tam $j.position; DURATION_SECONDS = Tam $j.duration; COVER_URL = Temiz $j.cover; VIDEO = '' }
        if ($j.video -match '^[\w-]{11}$') { $d.VIDEO = $j.video }
        $y.d = $d
    } else {
        $i = $m.IndexOf(' '); if ($i -lt 1) { return }
        $k = $m.Substring(0, $i); $v = $m.Substring($i + 1)
        if ($SAYI -contains $k) { $y.d[$k] = Tam $v }
        elseif ($METIN -contains $k) { $y.d[$k] = Temiz $v }
        elseif ($k -eq 'COVER_URL') { $y.d[$k] = $v; $y.d['VIDEO'] = if ($v -match '^https://i\d*\.ytimg\.com/vi[^/]*/([\w-]{11})/') { $matches[1] } else { '' } } else { return }
    }
}
function Kapak-Bak {   # gösterilen parçanın kapağı değiştiyse indirir
    $x = Secili; if (-not $x.y) { return }; $d = $x.d; $u = [string]$d['COVER_URL']
    if ($d['VIDEO'] -and ($u -match '^https://i\d*\.ytimg\.com/' -or ($d['PLAYER_NAME'] -eq 'YouTube'))) { $u = "ytimg:$($d['VIDEO'])" }
    if (-not $d['TITLE'] -or $u -eq $script:kapakAdres) { return }
    $script:kapakAdres = $u; $script:yedek = ''; $script:kapak = ''
    if ($u -match '^ytimg:(.+)$') { $id = $matches[1]; $u = "https://i.ytimg.com/vi/$id/maxresdefault.jpg"; $script:yedek = "https://i.ytimg.com/vi/$id/hqdefault.jpg" }
    if ($script:Medya) { $script:Medya::KapakIste($klasor, $u, $script:yedek) }
}
function Indirme-Bak { if ($script:Medya) { $script:kapak = [string]$script:Medya::KapakYolu } }   # indirme yardımcıdadır (MediaExtra.cs)
function Gelenler($y) {
    while ($y.ist -and $y.akis.DataAvailable) {
        $b = Oku $y 2; $son = $b[0] -band 0x80; $tur = $b[0] -band 15; $n = [long]($b[1] -band 127)
        if (-not ($b[1] -band 0x80)) { throw 'maskesiz' }
        if ($n -eq 126) { $u = Oku $y 2; $n = $u[0] * 256 + $u[1] } elseif ($n -eq 127) { $u = Oku $y 8; $n = 0; foreach ($x in $u) { $n = $n * 256 + $x } }
        if ($n -gt 1MB) { throw 'çok uzun' }
        $ms = Oku $y 4; $v = New-Object byte[] 0
        if ($n) { $v = Oku $y ([int]$n); for ($i = 0; $i -lt $n; $i++) { $v[$i] = $v[$i] -bxor $ms[$i % 4] } }
        if ($tur -eq 8) { throw 'kapandı' } elseif ($tur -eq 9) { Gonder $y $v 10; continue } elseif ($tur -eq 10) { continue }
        $y.parca.Write($v, 0, $v.Length)
        if ($son) { $t = $utf8.GetString($y.parca.ToArray()); $y.parca.SetLength(0); if ($tur -ne 2) { Isle $y $t } }
    }
}
function Izle {   # sözler, film bilgisi, geçmiş ve uyku zamanlayıcısı çalan parçayı buradan öğrenir
    if (-not $script:hazir) { return }
    $x = Secili; $d = $x.d; $u = ''
    if ($x.y -and $d['VIDEO']) { $u = "https://$(if ($d['PLAYER_NAME'] -like '*Music*') { 'music' } else { 'www' }).youtube.com/watch?v=$($d['VIDEO'])" }
    $sure = 0.0; [void][double]::TryParse([string]$d['DURATION_SECONDS'], [Globalization.NumberStyles]::Float, $inv, [ref]$sure)
    $k = $script:Medya::Izle([string]$x.id, [string]$d['PLAYER_NAME'], [string]$d['TITLE'], [string]$d['ARTIST'], [string]$d['ALBUM'], [string]$d['STATE'], $sure, [string]$x.tur, $(if ($x.k) { [string]$x.k.Kapak } else { [string]$script:kapak }), $u)
    if ($k) { Komut-Isle $k }
}
function Komutlar {
    foreach ($f in [IO.Directory]::GetFiles($klasor, 'cmd_*.txt')) {
        try { $k = [IO.File]::ReadAllText($f).Trim(); [IO.File]::Delete($f) } catch { continue }
        Komut-Isle $k; $script:tara = [DateTime]::UtcNow.AddMilliseconds(60)   # sonuç panelde hemen görünsün
    }
}
function Komut-Isle([string]$k) {
    if ($k -match '^file (.+)$') {   # qBot panelinden: biten torrentin videosu
        $dosya = $matches[1]; if ($script:hazir -and $dosya -match '\.(mkv|mp4|avi|mov|wmv|m4v|webm|ts|m2ts|mpg|mpeg|mp3|flac|m4a|wav|ogg)$' -and (Test-Path -LiteralPath $dosya -PathType Leaf)) { $script:elle = ''; $script:Medya::Komut('', '', "file $dosya") }; return
    }
    if ($k -notmatch '^(playpause|previous|next|shuffle|repeat|source|auto|open|close|full|hide|seek \d{1,3}|skip -?\d{1,4}|vol -?\d{1,3}|fav|cinema|subs|radio load|sleeptimer \d{1,3}|list (history|favorites|radio) \d{1,2})$') { return }
    $x = Secili; $y = $x.y; $d = $x.d
    if ($k -eq 'auto') { $script:elle = ''; return }
    if ($k -eq 'source') {   # sıradaki kaynağa geçer; sıralama, seçim değişince oynamasın diye ada göredir
        $l = @($script:sira | ForEach-Object { $_.id } | Sort-Object); if ($l.Count -gt 1) { $script:elle = $l[([Array]::IndexOf($l, $x.id) + 1) % $l.Count] }; return
    }
    if ('open', 'close', 'full', 'fav', 'cinema', 'subs' -contains $k -or $k -match '^(vol|radio|sleeptimer|list) ') { if ($script:hazir) { if ($k -match '^(open|list)') { $script:elle = '' }; $script:Medya::Komut($x.id, $x.surec, $k) }; return }
    if (-not $x.id) { return }
    if ($k -match '^(seek|skip) (-?\d+)$') {   # yüzde ya da saniye: ikisi de saniyeye çevrilir
        $sure = [double]$d['DURATION_SECONDS']; if ($sure -le 0) { return }; $n = [double]$matches[2]
        $hedef = [Math]::Max(0, [Math]::Min($sure - 1, $(if ($matches[1] -eq 'seek') { $sure * [Math]::Min(100, $n) / 100 } else { [double]$d['POSITION_SECONDS'] + $n })))
        $k = 'to ' + [Math]::Floor($hedef); $yuzde = [Math]::Floor($hedef * 100 / $sure)
    }
    if (-not $y) { $script:Medya::Komut($x.id, $x.surec, $k); return }
    try {
        if ($y.ad -eq 'tdr') { if ($k -match '^to ' -and [int]$d['SURUM'] -lt 2) { $k = "seek $yuzde" }; if ($k -match '^(playpause|previous|next|to \d+|seek \d+)$') { Soyle $y $k } }
        elseif ($k -eq 'playpause') { Soyle $y ('TRY_SET_STATE ' + $(if ($d['STATE'] -eq 'PLAYING') { 'PAUSED' } else { 'PLAYING' })) }
        elseif ($k -eq 'previous') { Soyle $y 'TRY_SKIP_PREVIOUS' } elseif ($k -eq 'next') { Soyle $y 'TRY_SKIP_NEXT' }
        elseif ($k -match '^to (\d+)$') { Soyle $y "TRY_SET_POSITION $($matches[1]):$yuzde" }
    } catch { Kapat $y }
}

$rm = [bool](Get-Process Rainmeter -ErrorAction SilentlyContinue)
$dinle = $null; $bak = [DateTime]::MinValue; $kalp = [DateTime]::MinValue; $tara = [DateTime]::MinValue
Get-ChildItem -Path $klasor -Filter 'cmd_*.txt' -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
try {
    while ($true) {
        $simdi = [DateTime]::UtcNow
        if ($simdi -ge $bak) {
            $bak = $simdi.AddSeconds(10)
            if ($rm -and -not (Get-Process Rainmeter -ErrorAction SilentlyContinue)) { return }
            if (-not $dinle) { try { $dinle = New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback, $Kapi); $dinle.Start() } catch { $dinle = $null } }   # kapı doluysa 10 saniye sonra yeniden
        }
        if ($dinle -and $dinle.Pending()) { Karsila $dinle.AcceptTcpClient() }
        foreach ($y in @($script:yuva.Values)) {
            if (-not $y.ist) { continue }
            try { Gelenler $y; if ($y.ist.Client.Poll(0, [Net.Sockets.SelectMode]::SelectRead) -and $y.ist.Client.Available -eq 0) { throw 'kapandı' } } catch { Kapat $y }
        }
        Komutlar; Indirme-Bak
        if ($simdi -lt $tara) { for ($i = 0; $i -lt 6 -and [IO.Directory]::GetFiles($klasor, 'cmd_*.txt').Length -eq 0; $i++) { Start-Sleep -Milliseconds 15 }; continue }
        $tara = $simdi.AddMilliseconds(280); Kaynaklar; Kapak-Bak; Izle
        if ($simdi -ge $kalp) { $kalp = $simdi.AddSeconds(5); Yaz-Dosya $true } else { Yaz-Dosya $false }
    }
} finally { foreach ($y in @($script:yuva.Values)) { Kapat $y }; if ($dinle) { $dinle.Stop() }; if ($script:hazir) { $script:Medya::Bitir() } }
