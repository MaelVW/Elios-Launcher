# Baut Elios zum Weitergeben: dist\Elios (eigenständig, Spieler brauchen kein .NET)
# und dist\Elios-<version>-win-x64.zip. Aufruf: .\tools\publish.ps1
param([string]$Runtime = 'win-x64')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out  = Join-Path $root 'dist\Elios'
$offen = Get-Process EliosLauncher, elios -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$out*" }
if ($offen) { throw "Elios läuft noch aus $out. Bitte zuerst schliessen, dann nochmals starten." }
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
foreach ($p in 'src\Elios.Desktop', 'src\Elios.Cli') {
    dotnet publish (Join-Path $root $p) -c Release -r $Runtime --self-contained true -o $out --nologo -v q
    if ($LASTEXITCODE) { throw "publish $p fehlgeschlagen" }
}
Get-ChildItem $out -Filter *.pdb | Remove-Item
$ver = (Select-Xml -Path (Join-Path $root 'Directory.Build.props') -XPath '//Version').Node.InnerText
$zip = Join-Path $root "dist\Elios-$ver-$Runtime.zip"
Compress-Archive "$out\*" $zip -Force
$mb = [math]::Round((Get-ChildItem $out -Recurse | Measure-Object Length -Sum).Sum / 1MB)
"fertig: $out ($mb MB), $zip ($([math]::Round((Get-Item $zip).Length / 1MB)) MB)"
