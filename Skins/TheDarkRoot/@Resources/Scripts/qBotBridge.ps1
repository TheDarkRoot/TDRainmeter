# qBot -> Rainmeter köprüsü (Windows PowerShell 5.1). Paneller gizli olarak başlatır, Rainmeter kapanınca kapanır.
# Asıl işler TDRHost.dll içindedir (kaynağı: QBot.cs). Burada yalnız yükleme ve kurulumun ekran soruları vardır.
#   qBot Connect.cmd       bağlantıyı kurar ve dener
#   qBotBridge.ps1 -Dene   kayıtlı bağlantıyla bir kez okur ve sonucu ekrana yazar
param([switch]$Kur, [switch]$Dene, [switch]$PanelAcma)
$ErrorActionPreference = 'Stop'
$p = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'TDRHost.dll'))); $qbot = $p.GetType('TDR.QBot', $true)
$qbot::Hazirla((Join-Path (Split-Path -Parent $PSScriptRoot) 'Settings'))
$yaz = [Action[string, string]] { param($s, $renk) Write-Host $s -ForegroundColor $renk }
if ($Kur) { [void]$qbot::Kur($yaz, [Func[string, string]] { param($s) Read-Host $s }, [Func[string, Security.SecureString]] { param($s) Read-Host $s -AsSecureString }, [bool]$PanelAcma) }
elseif ($Dene) { if (-not $qbot::Dene($yaz)) { exit 1 } }
else { $qbot::Calis() }
