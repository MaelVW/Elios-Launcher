# Legt auf dem Desktop die Verknüpfung "Elios Launcher" (mit dem Engel-Icon) zum fertigen Launcher an (dist\Elios\EliosLauncher.exe).
# Fehlt der Build, wird er zuerst mit publish.ps1 erstellt.
# Aufruf: .\tools\desktop-verknuepfung.ps1 [-Katalog <url|datei>]
param([string]$Katalog)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe  = Join-Path $root 'dist\Elios\EliosLauncher.exe'
if (-not (Test-Path $exe)) { & (Join-Path $PSScriptRoot 'publish.ps1') | Out-Host }

$desk = [Environment]::GetFolderPath('Desktop')
# Alte Verknüpfung aus der Zeit, als der Launcher noch Nexus hiess
Remove-Item (Join-Path $desk 'Nexus.lnk') -ErrorAction SilentlyContinue
$lnk = Join-Path $desk 'Elios Launcher.lnk'
$sh = New-Object -ComObject WScript.Shell
$s = $sh.CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = Split-Path $exe -Parent
$s.IconLocation = "$exe,0"
$s.Description = 'Elios Launcher'
$s.Save()
Write-Host "Verknüpfung: $lnk"

# Optional gleich einen Katalog einstellen (z.B. den lokalen Testkatalog)
if ($Katalog) {
    & (Join-Path (Split-Path $exe -Parent) 'elios.exe') config catalog $Katalog | Out-Host
}
