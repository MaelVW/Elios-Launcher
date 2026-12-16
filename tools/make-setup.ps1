# Baut das Setup dist\EliosSetup-<version>.exe mit Inno Setup 6.
# Aufruf: .\tools\make-setup.ps1 [-OhnePublish]
param([switch]$OhnePublish)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $OhnePublish) { & (Join-Path $PSScriptRoot 'publish.ps1') | Out-Host }
$ver = (Select-Xml -Path (Join-Path $root 'Directory.Build.props') -XPath '//Version').Node.InnerText

# Bilder für den Assistenten: der Engel auf Schwarz (Schwarz-Weiss wie Elios)
Add-Type -AssemblyName System.Drawing
$bilder = Join-Path $root 'dist\setup-bilder'
New-Item -ItemType Directory -Force $bilder | Out-Null
$engel = [System.Drawing.Image]::FromFile((Join-Path $root 'src\Elios.Desktop\Assets\engel.png'))
function New-Bild($w, $h, $size, $top, $file, [switch]$Titel) {
    $bmp = New-Object System.Drawing.Bitmap $w, $h, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'HighQuality'; $g.InterpolationMode = 'HighQualityBicubic'; $g.TextRenderingHint = 'AntiAliasGridFit'
    $g.Clear([System.Drawing.Color]::FromArgb(10, 10, 10))
    $g.DrawImage($engel, [int](($w - $size) / 2), $top, $size, $size)
    if ($Titel) {
        $fmt = New-Object System.Drawing.StringFormat; $fmt.Alignment = 'Center'
        $paper = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(236, 233, 226))
        $muted = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(134, 131, 125))
        $g.DrawString('E L I O S', (New-Object System.Drawing.Font 'Book Antiqua', 30), $paper, (New-Object System.Drawing.RectangleF 0, ($top + $size + 30), $w, 60), $fmt)
        $g.DrawString('L A U N C H E R', (New-Object System.Drawing.Font 'Book Antiqua', 11), $muted, (New-Object System.Drawing.RectangleF 0, ($top + $size + 104), $w, 30), $fmt)
    }
    $g.Dispose(); $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Bmp); $bmp.Dispose()
}
New-Bild 328 628 240 120 (Join-Path $bilder 'gross.bmp') -Titel
New-Bild 110 110 96 7 (Join-Path $bilder 'klein.bmp')
$engel.Dispose()

# Datenschutz als Text für die Seite im Setup (aus legal\datenschutz.md, ohne Markdown-Zeichen)
$text = (Get-Content (Join-Path $root 'legal\datenschutz.md') -Raw -Encoding utf8) -replace '(?m)^#+\s*', '' -replace '\*\*', '' -replace '`', ''
$text += "`r`nNutzungsbedingungen und Datenschutz kannst du in Elios jederzeit unten im Fenster nachlesen.`r`n"
[IO.File]::WriteAllText((Join-Path $bilder 'datenschutz.txt'), $text, [Text.Encoding]::UTF8)

$iscc = @((Get-Command iscc -ErrorAction SilentlyContinue).Source, "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
          "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) nicht gefunden.' }
& $iscc /Q "/DAppVersion=$ver" (Join-Path $root 'installer\Elios.iss')
if ($LASTEXITCODE) { throw "Inno Setup meldet Fehler $LASTEXITCODE" }
$setup = Join-Path $root "dist\EliosSetup-$ver.exe"
"fertig: $setup ($([math]::Round((Get-Item $setup).Length / 1MB)) MB)"
