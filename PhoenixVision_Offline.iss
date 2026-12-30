#define MyAppName "Phoenix Vision"
#define MyAppVersion "7.2"
#define MyAppExeName "PhoenixVision.exe"
#if FileExists("..\..\downloads\NDP48-x86-x64-AllOS-ENU.exe")
#define IncludeDotNetOffline 1
#else
#define IncludeDotNetOffline 0
#endif

[Setup]
AppId={{E4F7A1B2-9C3D-4E5F-8A6B-1C2D3E4F5A6B}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher=AMRANI Hani
DefaultDirName={autopf}\Phoenix Vision
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.17763
OutputBaseFilename=Setup_PhoenixVision_v7.2_HorsLigne
SetupIconFile=assets\phoenix_eye.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
WizardImageFile=assets\wizard_banner.bmp
WizardSmallImageFile=assets\wizard_small.bmp
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
AppMutex=Global\PhoenixVision_SingleInstance_v6

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "startup"; Description: "Lancer Phoenix Vision au démarrage de Windows"; GroupDescription: "Options :"
Name: "desktopicon"; Description: "Créer un raccourci sur le Bureau"; GroupDescription: "Options :"
Name: "sources"; Description: "Installer aussi les sources de Ghostscript"; GroupDescription: "Options :"; Flags: unchecked

[InstallDelete]
; Anciens outils en ligne de commande inutilisés par Phoenix Vision.
Type: files; Name: "{app}\engines\magick\compare.exe"
Type: files; Name: "{app}\engines\magick\composite.exe"
Type: files; Name: "{app}\engines\magick\conjure.exe"
Type: files; Name: "{app}\engines\magick\identify.exe"
Type: files; Name: "{app}\engines\magick\mogrify.exe"
Type: files; Name: "{app}\engines\magick\montage.exe"
Type: files; Name: "{app}\engines\magick\stream.exe"
Type: files; Name: "{app}\engines\magick\ChangeLog.md"

[Files]
#if IncludeDotNetOffline
; Le composant .NET est extrait uniquement si nécessaire.
Source: "..\..\downloads\NDP48-x86-x64-AllOS-ENU.exe"; Flags: dontcopy solidbreak
#endif
Source: "bin\PhoenixVision.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\PhoenixThumbs.dll"; DestDir: "{app}"; Flags: ignoreversion restartreplace uninsrestartdelete
; L'absence d'un moteur doit arrêter la compilation.
; Les fichiers du moteur Ghostscript sont inclus ci-dessous.
Source: "engines\gs\*"; DestDir: "{app}\engines\gs"; Flags: ignoreversion recursesubdirs createallsubdirs
; Les fichiers du moteur ImageMagick sont inclus ci-dessous.
Source: "engines\magick\*"; DestDir: "{app}\engines\magick"; Excludes: "compare.exe,composite.exe,conjure.exe,identify.exe,mogrify.exe,montage.exe,stream.exe,ChangeLog.md"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "licenses\*"; DestDir: "{app}\licenses"; Excludes: "ghostscript-10.08.1.tar.xz"; Flags: ignoreversion recursesubdirs createallsubdirs solidbreak
Source: "licenses\ghostscript-10.08.1.tar.xz"; DestDir: "{app}\licenses"; Flags: ignoreversion; Tasks: sources
Source: "Lisez-moi.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Vérifier les vignettes"; Filename: "{app}\{#MyAppExeName}"; Parameters: "/check-thumbs"
Name: "{group}\Désinstaller {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKLM; Subkey: "SOFTWARE\PhoenixVision"; ValueType: string; ValueName: "InstallDir"; ValueData: "{app}"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "PhoenixVision"; Flags: deletevalue
; Le démarrage utilisateur est configuré avec les droits de l'utilisateur initial.

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "/startup-enable"; Flags: runasoriginaluser runhidden waituntilterminated; Tasks: startup
Filename: "{app}\{#MyAppExeName}"; Parameters: "/startup-disable"; Flags: runasoriginaluser runhidden waituntilterminated; Tasks: not startup
Filename: "{app}\{#MyAppExeName}"; Description: "Lancer {#MyAppName} maintenant"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
Filename: "{app}\{#MyAppExeName}"; Parameters: "/startup-disable"; Flags: runhidden waituntilterminated skipifdoesntexist; RunOnceId: "RemovePhoenixStartup"
Filename: "{app}\{#MyAppExeName}"; Parameters: "/remove-thumbs /silent"; Flags: runhidden waituntilterminated skipifdoesntexist; RunOnceId: "RemovePhoenixThumbnails"

[Code]
function FrameworkAvailable: Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release)
    and (Release >= 528040);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
#if IncludeDotNetOffline
var
  ResultCode: Integer;
#endif
begin
  Result := '';
  if FrameworkAvailable then Exit;
#if IncludeDotNetOffline
  try
    ExtractTemporaryFile('NDP48-x86-x64-AllOS-ENU.exe');
    if not Exec(ExpandConstant('{tmp}\NDP48-x86-x64-AllOS-ENU.exe'),
      '/passive /norestart', '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
    begin
      Result := 'Impossible de lancer l''installation de .NET Framework 4.8.';
      Exit;
    end;
    if ResultCode = 3010 then
    begin
      NeedsRestart := True;
      Result := 'Redémarrez Windows, puis relancez cet installateur.';
      Exit;
    end;
    if (ResultCode <> 0) or not FrameworkAvailable then
      Result := 'L''installation de .NET Framework 4.8 a échoué. Code : ' + IntToStr(ResultCode);
  except
    Result := 'Impossible de préparer .NET Framework 4.8 : ' + GetExceptionMessage;
  end;
#else
  Result := 'Microsoft .NET Framework 4.8 ou ultérieur est requis pour installer Phoenix Vision.';
#endif
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssPostInstall then
  begin
    if not Exec(ExpandConstant('{app}\{#MyAppExeName}'), '/repair-thumbs /silent',
      '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
      MsgBox('Les vignettes de l''Explorateur n''ont pas pu être activées. Utilisez la commande de vérification dans le menu Démarrer.', mbInformation, MB_OK)
    else if ResultCode <> 0 then
      MsgBox('L''activation des vignettes a échoué. Utilisez la commande de vérification dans le menu Démarrer.', mbInformation, MB_OK);
  end;
end;
