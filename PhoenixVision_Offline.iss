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
AppPublisher=Karonxcx
DefaultDirName={autopf}\Phoenix Vision
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.17763
OutputBaseFilename=PhoenixVision_Setup_v7.2_Offline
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
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "startup"; Description: "Start Phoenix Vision when Windows starts"; GroupDescription: "Options:"
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Options:"
Name: "sources"; Description: "Also install Ghostscript source code"; GroupDescription: "Options:"; Flags: unchecked

[InstallDelete]
; Legacy command-line tools not used by Phoenix Vision.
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
; The .NET component is extracted only when required.
Source: "..\..\downloads\NDP48-x86-x64-AllOS-ENU.exe"; Flags: dontcopy solidbreak
#endif
Source: "bin\PhoenixVision.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\PhoenixThumbs.dll"; DestDir: "{app}"; Flags: ignoreversion restartreplace uninsrestartdelete
; Missing engine files must stop the build.
; Ghostscript engine files are bundled below.
Source: "engines\gs\*"; DestDir: "{app}\engines\gs"; Flags: ignoreversion recursesubdirs createallsubdirs
; ImageMagick engine files are bundled below.
Source: "engines\magick\*"; DestDir: "{app}\engines\magick"; Excludes: "compare.exe,composite.exe,conjure.exe,identify.exe,mogrify.exe,montage.exe,stream.exe,ChangeLog.md"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "licenses\*"; DestDir: "{app}\licenses"; Excludes: "ghostscript-10.08.1.tar.xz"; Flags: ignoreversion recursesubdirs createallsubdirs solidbreak
Source: "licenses\ghostscript-10.08.1.tar.xz"; DestDir: "{app}\licenses"; Flags: ignoreversion; Tasks: sources
Source: "INSTALLATION.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Vérifier les vignettes"; Filename: "{app}\{#MyAppExeName}"; Parameters: "/check-thumbs"
Name: "{group}\Désinstaller {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKLM; Subkey: "SOFTWARE\PhoenixVision"; ValueType: string; ValueName: "InstallDir"; ValueData: "{app}"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "PhoenixVision"; Flags: deletevalue
; Startup is configured with the original user privileges.

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "/startup-enable"; Flags: runasoriginaluser runhidden waituntilterminated; Tasks: startup
Filename: "{app}\{#MyAppExeName}"; Parameters: "/startup-disable"; Flags: runasoriginaluser runhidden waituntilterminated; Tasks: not startup
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName} now"; Flags: nowait postinstall skipifsilent runasoriginaluser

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
      Result := 'Unable to start the .NET Framework 4.8 installer.';
      Exit;
    end;
    if ResultCode = 3010 then
    begin
      NeedsRestart := True;
      Result := 'Restart Windows, then run this installer again.';
      Exit;
    end;
    if (ResultCode <> 0) or not FrameworkAvailable then
      Result := 'The .NET Framework 4.8 installation failed. Exit code: ' + IntToStr(ResultCode);
  except
    Result := 'Unable to prepare .NET Framework 4.8: ' + GetExceptionMessage;
  end;
#else
  Result := 'Microsoft .NET Framework 4.8 or later is required to install Phoenix Vision.';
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
      MsgBox('Explorer thumbnails could not be enabled. Use the verification command in the Start menu.', mbInformation, MB_OK)
    else if ResultCode <> 0 then
      MsgBox('Thumbnail registration failed. Use the verification command in the Start menu.', mbInformation, MB_OK);
  end;
end;
