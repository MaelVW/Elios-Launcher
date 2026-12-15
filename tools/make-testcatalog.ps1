# Baut den lokalen Testkatalog in testdata\katalog:
#   katalog.json     Dummy-Spiel 1.0.0 (+ Extras), optional Lost in Space
#   katalog-v2.json  dasselbe mit Dummy-Spiel 1.1.0 (zum Testen von Updates)
# Aufruf:  .\tools\make-testcatalog.ps1 [-MitLostInSpace]
param([switch]$MitLostInSpace)
$ErrorActionPreference = 'Stop'
$root  = Split-Path $PSScriptRoot -Parent
$out   = Join-Path $root 'testdata\out'
$kat   = Join-Path $root 'testdata\katalog'
$nexus = Join-Path $root 'src\Elios.Cli\bin\Debug\net10.0\elios.exe'
$lis   = 'C:\Users\mael\ki\Lost-in-Space\Build\LostInSpace'

dotnet build (Join-Path $root 'src\Elios.Cli') -c Debug --nologo -v q | Out-Null
Remove-Item $out, $kat -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$kat\pakete", "$kat\bilder" | Out-Null

function Invoke-Elios([string[]]$a) {
    $text = (& $nexus @a) -join "`n"
    if ($LASTEXITCODE -ne 0) { throw "elios $($a -join ' ') fehlgeschlagen" }
    $text.Substring($text.IndexOf('{')) | ConvertFrom-Json
}
function Pack($folder, $name, $ohne = $null, $in = $null) {
    $a = @('pack', $folder, "$kat\pakete\$name")
    if ($ohne) { $a += @('--ohne', $ohne) }
    if ($in)   { $a += @('--in', $in) }
    $p = Invoke-Elios $a
    $p.url = "pakete/$name"
    $p
}

# --- Dummy-Spiel in zwei Versionen -----------------------------------------
dotnet publish (Join-Path $root 'testdata\DummyGame') -c Release -o "$out\dummy" --nologo -v q | Out-Null
foreach ($v in '1.0.0', '1.1.0') {
    Copy-Item "$out\dummy" "$out\dummy-$v" -Recurse
    Set-Content "$out\dummy-$v\version.txt" $v
    if ($v -eq '1.1.0') { Set-Content "$out\dummy-$v\neu-in-1.1.txt" 'Neue Datei in Version 1.1.0' }
}
$p1 = Pack "$out\dummy-1.0.0" 'dummy-spiel-1.0.0.zip'
$p2 = Pack "$out\dummy-1.1.0" 'dummy-spiel-1.1.0.zip'

New-Item -ItemType Directory -Force "$out\bonus\levels" | Out-Null
1..5 | ForEach-Object { Set-Content "$out\bonus\levels\level-0$_.txt" "Bonus-Level $_" }
$bonus = Pack "$out\bonus" 'dummy-bonus-1.zip'

# 48 MB Zufallsdaten: gross genug, um den Fortschritt (mit Download-Limit) zu sehen
$bytes = New-Object byte[] (48MB); (New-Object Random 42).NextBytes($bytes)
[IO.File]::WriteAllBytes("$kat\pakete\hd-daten.bin", $bytes)
$hd = Invoke-Elios @('hash', "$kat\pakete\hd-daten.bin", '--ziel', 'daten/hd-daten.bin')
$hd.url = 'pakete/hd-daten.bin'

function Dummy($pkg, $version, $notes) {
    [ordered]@{
        id = 'dummy-spiel'; title = 'Dummy-Spiel'; developer = 'Elios Test'
        description = "Ein winziges Testspiel für den Launcher. Es schreibt beim Start die Datei letzter-start.txt in seinen Ordner und beendet sich nach vier Sekunden.`n`nDamit lassen sich Installieren, Starten, Updates (eigene Dateien bleiben erhalten) und Deinstallieren prüfen."
        tags = @('Test', 'Konsole'); version = $version; released = '2026-12-14'
        exe = 'DummyGame.exe'; notes = $notes; package = $pkg
        modding = [ordered]@{ folder = 'mods'; docs = 'https://github.com/MaelVW/Elios-Launcher/blob/main/docs/modding.md' }
        extras = @(
            [ordered]@{ id = 'bonus-level'; title = 'Bonus-Level'; description = 'Fünf zusätzliche Level (zip).'; optional = $true; recommended = $true; version = '1'; package = $bonus },
            [ordered]@{ id = 'hd-daten'; title = 'HD-Daten'; description = '48 MB Testdaten als einzelne Datei, gut zum Testen von Fortschritt und Download-Limit.'; optional = $true; recommended = $false; version = '1'; package = $hd }
        )
    }
}

# --- Lost in Space (optional, aus dem echten Build) ------------------------
$lisEntry = $null
if ($MitLostInSpace) {
    Copy-Item 'C:\Users\mael\ki\Lost-in-Space\docs\bilder\m3-eisfeld.png' "$kat\bilder\lost-in-space-banner.png"
    Copy-Item 'C:\Users\mael\ki\Lost-in-Space\docs\bilder\m2-hangar.png' "$kat\bilder\lost-in-space-icon.png"
    $main   = Pack $lis 'lost-in-space-0.4.0.zip' 'engines,models'
    $engine = Pack "$lis\engines\llama.cpp" 'lost-in-space-ki-engine-b11960.zip' $null 'engines/llama.cpp'
    $small  = Invoke-Elios @('hash', "$lis\models\qwen3-0.6b-q8_0.gguf", '--ziel', 'models/qwen3-0.6b-q8_0.gguf')
    $large  = Invoke-Elios @('hash', "$lis\models\qwen3-1.7b-q8_0.gguf", '--ziel', 'models/qwen3-1.7b-q8_0.gguf')
    # Modelle nicht kopieren: der Testkatalog zeigt direkt auf die Dateien im Build (absoluter Pfad)
    $small.url = "$lis\models\qwen3-0.6b-q8_0.gguf"
    $large.url = "$lis\models\qwen3-1.7b-q8_0.gguf"
    $lisEntry = [ordered]@{
        id = 'lost-in-space'; title = 'Lost in Space'; developer = 'Xiruprojekts'
        description = "Ein Mech-Spiel: Du bist der Pilot, eine kleine lokale KI ist das Bordsystem deines Mechs. Sie hört auf Sprachbefehle, meldet Gegner und hilft im Gefecht, ganz ohne Internet.`n`nHangar im Träger Gotthard, Sternenkarte mit Rubin, Firn, Glut und Prisma, Abwurf in Kapseln, Einsätze gegen Gegner-KI."
        tags = @('Mech', 'Sci-Fi', 'Lokale KI'); version = '0.4.0'; released = '2026-12-13'
        banner = 'bilder/lost-in-space-banner.png'; icon = 'bilder/lost-in-space-icon.png'
        exe = 'Lost-in-Space.exe'
        notes = 'M4: neue Welten, Cockpit, Animationen, Sprachbefehle, Autopilot und Raumfahrt.'
        package = $main
        extras = @(
            [ordered]@{ id = 'ki-engine'; title = 'KI-Engine (llama.cpp)'; description = 'Lokaler Sprachmodell-Server für das Bordsystem (NVIDIA CUDA). Ohne Engine laufen nur die Notfallregeln.'; optional = $true; recommended = $true; version = 'b11960'; package = $engine },
            [ordered]@{ id = 'modell-klein'; title = 'Sprachmodell Qwen3 0.6B'; description = 'Kleines Bordsystem-Modell (Apache 2.0). Schnell, braucht wenig Grafikspeicher.'; optional = $true; recommended = $true; version = '1'; package = $small },
            [ordered]@{ id = 'modell-gross'; title = 'Sprachmodell Qwen3 1.7B'; description = 'Grösseres Bordsystem-Modell (Apache 2.0) mit besseren Antworten. Das Spiel nimmt es, wenn es vorhanden ist.'; optional = $true; recommended = $false; version = '1'; package = $large }
        )
    }
}

foreach ($f in @(@{ n = 'katalog.json'; g = (Dummy $p1 '1.0.0' 'Erste Version.') },
                 @{ n = 'katalog-v2.json'; g = (Dummy $p2 '1.1.0' 'Neue Datei neu-in-1.1.txt. Eigene Dateien im Spielordner bleiben beim Update erhalten.') })) {
    $games = @($f.g); if ($lisEntry) { $games += $lisEntry }
    $cat = [ordered]@{ format = 1; name = 'Elios Testkatalog'; games = $games }
    $cat | ConvertTo-Json -Depth 10 | Set-Content (Join-Path $kat $f.n) -Encoding utf8
}
Write-Host "Testkatalog fertig: $kat\katalog.json (und katalog-v2.json)"
