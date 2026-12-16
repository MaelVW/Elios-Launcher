# Zeichnet das Elios-Icon: ein "biblisch akkurater" Engel (Seraph mit sechs Flügeln,
# zwei Ophanim-Ringe voller Augen, ein Auge in der Mitte), schwarz-weiss mit hohem Kontrast.
# Schreibt src\Elios.Desktop\Assets\elios.ico, src\Elios.Desktop\Assets\engel.png und docs\bilder\icon.png.
# Aufruf: pwsh -STA -File .\tools\make-icon.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$root = Split-Path $PSScriptRoot -Parent
$W = [System.Windows.Media.Brushes]::White
$B = [System.Windows.Media.Brushes]::Black
function Pen($brush, $t) { $p = New-Object System.Windows.Media.Pen $brush, $t; $p.LineJoin = 'Round'; $p.StartLineCap = 'Round'; $p.EndLineCap = 'Round'; $p }
function Pt($x, $y) { New-Object System.Windows.Point $x, $y }
function Rot($geo, $deg, $cx, $cy) { $geo.Transform = New-Object System.Windows.Media.RotateTransform $deg, $cx, $cy; $geo }

# Auge: Mandelform aus zwei Bögen, Iris, Pupille, Lichtpunkt
function Draw-Eye($dc, $cx, $cy, $ew, $h, $deg, $outline) {
    $g = New-Object System.Windows.Media.StreamGeometry
    $ctx = $g.Open()
    $ctx.BeginFigure((Pt ($cx - $ew / 2) $cy), $true, $true)
    $ctx.QuadraticBezierTo((Pt $cx ($cy - $h)), (Pt ($cx + $ew / 2) $cy), $true, $true)
    $ctx.QuadraticBezierTo((Pt $cx ($cy + $h)), (Pt ($cx - $ew / 2) $cy), $true, $true)
    $ctx.Close()
    $g = Rot $g $deg $cx $cy
    $dc.DrawGeometry($W, (Pen $B $outline), $g)
    $dc.DrawEllipse($B, $null, (Pt $cx $cy), ($h * 0.62), ($h * 0.62))
    $dc.DrawEllipse($W, $null, (Pt ($cx - $h * 0.2) ($cy - $h * 0.22)), ($h * 0.16), ($h * 0.16))
}

function Draw-Angel($dc, [bool]$simple) {
    $c = 128
    $dc.DrawEllipse($B, $null, (Pt $c $c), 127, 127)
    $dc.DrawEllipse($null, (Pen $W 2.5), (Pt $c $c), 119, 119)
    if (-not $simple) {
        # Strahlenkranz
        for ($i = 0; $i -lt 48; $i++) {
            $a = $i * [Math]::PI * 2 / 48
            $r1 = if ($i % 2) { 108 } else { 102 }
            $dc.DrawLine((Pen $W 1.6), (Pt ($c + [Math]::Cos($a) * $r1) ($c + [Math]::Sin($a) * $r1)), (Pt ($c + [Math]::Cos($a) * 114) ($c + [Math]::Sin($a) * 114)))
        }
        # Sechs Flügel (drei Paare, wie beim Seraph): lange Schwungfedern, darüber kurze Deckfedern
        foreach ($wing in @(@{ a = -128; s = -1 }, @{ a = -52; s = 1 }, @{ a = 188; s = -1 }, @{ a = -8; s = 1 }, @{ a = 128; s = -1 }, @{ a = 52; s = 1 })) {
            foreach ($layer in @(@{ n = 6; span = 34; r0 = 34; l0 = 62; l1 = 92; w = 6.5 }, @{ n = 5; span = 28; r0 = 36; l0 = 30; l1 = 40; w = 6 })) {
                for ($f = 0; $f -lt $layer.n; $f++) {
                    $k = $f / ($layer.n - 1)
                    $ang = $wing.a - $layer.span / 2 + $k * $layer.span
                    $outer = if ($wing.s -gt 0) { 1 - $k } else { $k }   # aussen liegende Federn länger
                    $len = $layer.l0 + ($layer.l1 - $layer.l0) * [Math]::Pow(1 - [Math]::Abs($k - 0.35 - 0.3 * (1 - $outer)), 1.5)
                    $th = $ang * [Math]::PI / 180
                    $tt = ($ang + 7 * $wing.s * -1) * [Math]::PI / 180
                    $bx = $c + [Math]::Cos($th) * $layer.r0; $by = $c + [Math]::Sin($th) * $layer.r0
                    $tx = $c + [Math]::Cos($tt) * ($layer.r0 + $len); $ty = $c + [Math]::Sin($tt) * ($layer.r0 + $len)
                    $dx = $tx - $bx; $dy = $ty - $by; $dl = [Math]::Sqrt($dx * $dx + $dy * $dy)
                    $nx = -$dy / $dl * $layer.w * 2; $ny = $dx / $dl * $layer.w * 2
                    $mx = $bx + 0.45 * $dx; $my = $by + 0.45 * $dy
                    $g = New-Object System.Windows.Media.StreamGeometry
                    $ctx = $g.Open()
                    $ctx.BeginFigure((Pt $bx $by), $true, $true)
                    $ctx.QuadraticBezierTo((Pt ($mx + $nx) ($my + $ny)), (Pt $tx $ty), $true, $true)
                    $ctx.QuadraticBezierTo((Pt ($mx - $nx) ($my - $ny)), (Pt $bx $by), $true, $true)
                    $ctx.Close()
                    $dc.DrawGeometry($W, (Pen $B 2.2), $g)
                    $dc.DrawLine((Pen $B 1.1), (Pt ($bx + 0.25 * $dx) ($by + 0.25 * $dy)), (Pt ($bx + 0.85 * $dx) ($by + 0.85 * $dy)))
                }
            }
        }
    }
    # Zwei Ringe (Ophanim), die sich kreuzen, besetzt mit Augen
    $rings = if ($simple) { @(@{ a = -25 }) } else { @(@{ a = 28 }, @{ a = -28 }) }
    foreach ($ring in $rings) {
        $rx = 84; $ry = 30
        $geo = New-Object System.Windows.Media.EllipseGeometry (Pt $c $c), $rx, $ry
        $geo = Rot $geo $ring.a $c $c
        $dc.DrawGeometry($null, (Pen $B 13), $geo)
        $dc.DrawGeometry($null, (Pen $W 7), $geo)
        if (-not $simple) {
            $ra = $ring.a * [Math]::PI / 180
            foreach ($t in @(0, 0.75, 1.35, 1.95, 2.6, 3.14, 3.9, 4.5, 5.1, 5.6)) {
                $x = [Math]::Cos($t) * $rx; $y = [Math]::Sin($t) * $ry
                $px = $c + $x * [Math]::Cos($ra) - $y * [Math]::Sin($ra)
                $py = $c + $x * [Math]::Sin($ra) + $y * [Math]::Cos($ra)
                Draw-Eye $dc $px $py 15 7 $ring.a 1.6
            }
        }
    }
    # Mitte: dunkle Scheibe, heller Ring, grosses Auge
    $dc.DrawEllipse($B, (Pen $W 3), (Pt $c $c), 38, 38)
    Draw-Eye $dc $c $c 62 26 0 2.5
}

function Render-Png([int]$size, [bool]$simple) {
    $dv = New-Object System.Windows.Media.DrawingVisual
    $dc = $dv.RenderOpen()
    $dc.PushTransform((New-Object System.Windows.Media.ScaleTransform ($size / 256), ($size / 256)))
    Draw-Angel $dc $simple
    $dc.Pop(); $dc.Close()
    $bmp = New-Object System.Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($dv)
    $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $ms = New-Object System.IO.MemoryStream
    $enc.Save($ms)
    , $ms.ToArray()
}

# ICO mit PNG-Bildern (Windows Vista und neuer)
$sizes = 256, 128, 64, 48, 32, 24, 16
$pngs = foreach ($s in $sizes) { , (Render-Png $s ($s -le 32)) }
$ico = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $ico
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $pngs[$i].Length
    $bw.Write([byte]($s % 256)); $bw.Write([byte]($s % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$len); $bw.Write([UInt32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Flush()
New-Item -ItemType Directory -Force "$root\src\Elios.Desktop\Assets", "$root\docs\bilder" | Out-Null
[IO.File]::WriteAllBytes("$root\src\Elios.Desktop\Assets\elios.ico", $ico.ToArray())
[IO.File]::WriteAllBytes("$root\src\Elios.Desktop\Assets\engel.png", $pngs[0])
[IO.File]::WriteAllBytes("$root\docs\bilder\icon.png", (Render-Png 512 $false))
Write-Host "Icon geschrieben: src\Elios.Desktop\Assets\elios.ico"
