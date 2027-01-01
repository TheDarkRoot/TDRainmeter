# TDRainmeter arka plan yardımcısı (Windows PowerShell 5.1). Paneller gizli olarak başlatır, Rainmeter kapanınca kapanır.
# Asıl işler TDRHost.dll içindedir (kaynağı: SystemHost.cs). Burada yalnız yükleme ve disk sağlığı vardır.
# Veri %LOCALAPPDATA%\TDRainmeter\system.txt dosyasına yazılır; panellerin istekleri sis_*.txt dosyalarıyla gelir.
$ErrorActionPreference = 'Stop'
$klasor = Join-Path $env:LOCALAPPDATA 'TDRainmeter'; [void][IO.Directory]::CreateDirectory($klasor)
$kilit = New-Object Threading.Mutex($false, 'Local\TDRainmeterSistem')
try { $benim = $kilit.WaitOne(0) } catch [Threading.AbandonedMutexException] { $benim = $true }
if (-not $benim) { return }
$kaynak = Split-Path -Parent $PSScriptRoot; $skinler = Split-Path -Parent (Split-Path -Parent $kaynak)
$rm = Get-Process Rainmeter -ErrorAction SilentlyContinue | Select-Object -First 1
$exe = if ($rm) { [string]$rm.Path } else { '' }; $ini = Join-Path $env:APPDATA 'Rainmeter\Rainmeter.ini'
if ($exe) { $y = Join-Path (Split-Path -Parent $exe) 'Rainmeter.ini'; if (Test-Path -LiteralPath $y) { $ini = $y } }   # taşınabilir kurulum
try {
    $p = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'TDRHost.dll'))); $sis = $p.GetType('TDR.Sis', $true)
    $sis::Baslat($klasor, $kaynak, $skinler, $exe, $ini)
} catch { [IO.File]::WriteAllText((Join-Path $klasor 'system.txt'), "t=$([DateTimeOffset]::UtcNow.ToUnixTimeSeconds())`nerror=$($_.Exception.Message -replace '\s+', ' ')`n"); return }

$script:hal = @{}; $script:harfler = @{}
function Diskler {   # sürücü harfi -> diskin modeli ve Windows'ta görünen sağlığı
    try {
        foreach ($d in Get-PhysicalDisk) { $script:hal["$($d.DeviceId)"] = @{ ad = "$($d.FriendlyName)".Trim(); saglik = $(switch ("$($d.HealthStatus)") { 'Healthy' { 'SAĞLAM' } 'Warning' { 'UYARI' } 'Unhealthy' { 'ARIZALI' } default { '' } }) } }
        foreach ($b in Get-Partition | Where-Object { $_.DriveLetter }) { $script:harfler["$($b.DriveLetter)"] = "$($b.DiskNumber)" }
    } catch { }
}
function Disk-Isi([string]$ad, $v) {   # HWiNFO Gadget çıktısında bu modelin sıcaklığı; yoksa boş
    if (-not $ad -or -not $v) { return '' }
    foreach ($q in $v.PSObject.Properties) {
        if ($q.Name -notmatch '^Sensor(\d+)$' -or "$($q.Value)".IndexOf($ad, [StringComparison]::OrdinalIgnoreCase) -lt 0) { continue }
        $n = $matches[1]; if ("$($v."Label$n")" -match 'warn|crit|uyar|kritik|max' -or "$($v."Value$n")" -notmatch '^\s*(\d{1,3})(?:[.,]\d+)?\s*\S?C\s*$') { continue }
        if ([int]$matches[1] -gt 4 -and [int]$matches[1] -lt 110) { return "  $($matches[1])°" }
    }
    ''
}
function Disk-Yaz {
    $v = Get-ItemProperty -Path 'HKCU:\SOFTWARE\HWiNFO64\VSB' -ErrorAction SilentlyContinue
    foreach ($h in @($script:harfler.Keys)) { $d = $script:hal[$script:harfler[$h]]; if ($d -and $d.saglik) { $sis::Disk($h, $d.saglik + (Disk-Isi $d.ad $v)) } }
}
$disk = [DateTime]::MinValue
try {
    while ($true) {
        if ($rm -and -not (Get-Process Rainmeter -ErrorAction SilentlyContinue)) { break }
        if ([DateTime]::UtcNow -gt $disk) { $disk = [DateTime]::UtcNow.AddMinutes(30); Diskler }
        try { Disk-Yaz } catch { }
        Start-Sleep -Seconds 5
    }
} finally { $sis::Bitir() }
