# Speichert ein Bild des Nexus-Fensters (auch wenn es verdeckt ist).
# Aufruf: .\tools\screenshot.ps1 docs\bilder\bibliothek.png
param([Parameter(Mandatory)][string]$Out, [string]$Process = 'NexusLauncher')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System; using System.Runtime.InteropServices;
public static class NexusWin {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int size);
}
"@
[NexusWin]::SetProcessDPIAware() | Out-Null
$h = (Get-Process $Process | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1).MainWindowHandle
$w = New-Object NexusWin+RECT; $f = New-Object NexusWin+RECT
[NexusWin]::GetWindowRect($h, [ref]$w) | Out-Null
if ([NexusWin]::DwmGetWindowAttribute($h, 9, [ref]$f, 16) -ne 0) { $f = $w }
$full = New-Object System.Drawing.Bitmap ($w.R - $w.L), ($w.B - $w.T)
$g = [System.Drawing.Graphics]::FromImage($full)
$hdc = $g.GetHdc(); [NexusWin]::PrintWindow($h, $hdc, 2) | Out-Null; $g.ReleaseHdc($hdc); $g.Dispose()
$crop = New-Object System.Drawing.Rectangle ($f.L - $w.L), ($f.T - $w.T), ($f.R - $f.L), ($f.B - $f.T)
$part = $full.Clone($crop, $full.PixelFormat)
$path = [IO.Path]::GetFullPath($Out)
New-Item -ItemType Directory -Force (Split-Path $path -Parent) | Out-Null
$part.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
$part.Dispose(); $full.Dispose()
Write-Host "gespeichert: $Out"
