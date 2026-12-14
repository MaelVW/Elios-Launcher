# Legt auf dem Desktop eine Verknüpfung "Nexus" zum fertigen Launcher an (dist\Nexus\NexusLauncher.exe).
# Fehlt der Build, wird er zuerst mit publish.ps1 erstellt.
# Aufruf: .\tools\desktop-verknuepfung.ps1 [-Katalog <url|datei>]
param([string]$Katalog)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe  = Join-Path $root 'dist\Nexus\NexusLauncher.exe'
if (-not (Test-Path $exe)) { & (Join-Path $PSScriptRoot 'publish.ps1') | Out-Host }

$lnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Nexus.lnk'
$sh = New-Object -ComObject WScript.Shell
$s = $sh.CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = Split-Path $exe -Parent
$s.IconLocation = "$exe,0"
$s.Description = 'Nexus Spiele-Launcher'
$s.Save()
Write-Host "Verknüpfung: $lnk"

# Optional gleich einen Katalog einstellen (z.B. den lokalen Testkatalog)
if ($Katalog) {
    & (Join-Path (Split-Path $exe -Parent) 'nexus.exe') config catalog $Katalog | Out-Host
}
