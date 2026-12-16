; Setup für den Elios Launcher (Inno Setup 6).
; Bauen: .\tools\make-setup.ps1   (baut vorher dist\Elios mit publish.ps1)
; Installiert ohne Adminrechte nach %LOCALAPPDATA%\Programs\Elios, mit Startmenü,
; optional Desktop-Verknüpfung und "elios" in der Kommandozeile (PATH des Benutzers).

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#define AppName "Elios Launcher"
#define AppExe "EliosLauncher.exe"

[Setup]
AppId={{6D3B1E0A-7C42-4E8B-9A51-E1105E1A0001}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Xiruprojekts
AppPublisherURL=https://github.com/MaelVW/Elios-Launcher
AppSupportURL=https://github.com/MaelVW/Elios-Launcher/issues
AppCopyright=(c) 2026 Xiruprojekts
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\Elios
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=EliosSetup-{#AppVersion}
SetupIconFile=..\src\Elios.Desktop\Assets\elios.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
DisableWelcomePage=no
WizardImageFile=..\dist\setup-bilder\gross.bmp
WizardSmallImageFile=..\dist\setup-bilder\klein.bmp
; Datenschutz während der Installation zeigen (verlangt SignPath für Programme mit Konto-Server)
InfoBeforeFile=..\dist\setup-bilder\datenschutz.txt
Compression=lzma2/max
SolidCompression=yes
ChangesEnvironment=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[Messages]
de.WelcomeLabel2=Elios wird jetzt auf deinem Computer eingerichtet.%n%nDanach holst, installierst und startest du die Spiele von Xiruprojekts direkt in Elios, ohne weitere Installer.

[Tasks]
Name: "desktopicon"; Description: "Verknüpfung auf dem Desktop anlegen"; GroupDescription: "Zusätzlich:"
Name: "path"; Description: "Kommandozeile «elios» in jedem Terminal verfügbar machen (ändert den PATH deines Benutzers)"; GroupDescription: "Zusätzlich:"
Name: "shareplaying"; Description: "Meinen Gefährten zeigen, welches Spiel ich gerade spiele (später in den Einstellungen änderbar)"; GroupDescription: "Privatsphäre:"; Flags: unchecked

[Files]
Source: "..\dist\Elios\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Elios"; ValueType: dword; ValueName: "SharePlaying"; ValueData: 1; Tasks: shareplaying; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Elios"; ValueType: dword; ValueName: "SharePlaying"; ValueData: 0; Tasks: not shareplaying; Flags: uninsdeletekey
Root: HKCU; Subkey: "Environment"; ValueType: expandsz; ValueName: "Path"; ValueData: "{olddata};{app}"; Tasks: path; Check: NeedsAddPath(ExpandConstant('{app}'))

[Run]
Filename: "{app}\{#AppExe}"; Description: "Elios jetzt starten"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Nur was Elios im Programmordner selbst anlegt. Einstellungen, Konto und Spiele in %LOCALAPPDATA%\Elios bleiben.
Type: filesandordirs; Name: "{app}"

[Code]
const EnvKey = 'Environment';

function NeedsAddPath(Dir: string): Boolean;
var Path: string;
begin
  if not RegQueryStringValue(HKCU, EnvKey, 'Path', Path) then
  begin
    Result := True;
    exit;
  end;
  Result := Pos(';' + Uppercase(Dir) + ';', ';' + Uppercase(Path) + ';') = 0;
end;

{ Beim Deinstallieren nur den eigenen Eintrag aus dem PATH entfernen, alles andere unverändert lassen }
procedure RemoveFromPath(Dir: string);
var Path, Rest, Part, NewPath: string; P: Integer; First, Found: Boolean;
begin
  if not RegQueryStringValue(HKCU, EnvKey, 'Path', Path) then exit;
  NewPath := ''; Rest := Path; First := True; Found := False;
  repeat
    P := Pos(';', Rest);
    if P = 0 then begin Part := Rest; Rest := ''; end
    else begin Part := Copy(Rest, 1, P - 1); Rest := Copy(Rest, P + 1, Length(Rest)); end;
    if (Part <> '') and (CompareText(RemoveBackslashUnlessRoot(Part), RemoveBackslashUnlessRoot(Dir)) = 0) then
      Found := True
    else
    begin
      if not First then NewPath := NewPath + ';';
      NewPath := NewPath + Part;
      First := False;
    end;
  until P = 0;
  { Das beim Installieren angehängte Trennzeichen wieder weglassen }
  if Found and (Length(NewPath) > 0) and (NewPath[Length(NewPath)] = ';') then
    NewPath := Copy(NewPath, 1, Length(NewPath) - 1);
  if Found then RegWriteExpandStringValue(HKCU, EnvKey, 'Path', NewPath);
end;
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then RemoveFromPath(ExpandConstant('{app}'));
end;
