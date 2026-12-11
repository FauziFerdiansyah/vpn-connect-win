; VPN Connect for Windows. Build in CI: ISCC /DAppVersion=1.0.0 installer\VPNConnect.iss
; Installs the app and, when OpenVPN is missing, the matching official OpenVPN Community package:
; 2.7.10 on Windows 10 and 11 (x64, ARM64, x86), 2.6.23 on Windows 8 and 8.1 (x64, x86).

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#define AppExe "VPNConnect.exe"
#define Bin "..\src\VPNConnect\bin\Release\net45"

[Setup]
AppId={{6B0D8C2E-6E59-4C3B-9C1D-5A7E2F1B9D41}
AppName=VPN Connect
AppVersion={#AppVersion}
AppVerName=VPN Connect {#AppVersion}
AppPublisher=Fauzi Ferdiansyah
AppPublisherURL=https://github.com/FauziFerdiansyah/vpn-connect-win
DefaultDirName={autopf}\VPN Connect
DefaultGroupName=VPN Connect
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=VPN-Connect-Setup-{#AppVersion}
SetupIconFile=..\assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
MinVersion=6.2
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=force
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#Bin}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Bin}\{#AppExe}.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "THIRD-PARTY.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "deps\*.msi"; DestDir: "{tmp}"; Flags: dontcopy

[UninstallDelete]
Type: files; Name: "{app}\openvpn-install.log"

[Icons]
Name: "{autoprograms}\VPN Connect"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\VPN Connect"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,VPN Connect}"; Flags: nowait postinstall skipifsilent runasoriginaluser
; The in-app updater runs the setup silently with /RELAUNCH=1 and expects the app back afterwards.
Filename: "{app}\{#AppExe}"; Parameters: "--background"; Flags: nowait runasoriginaluser; Check: RelaunchRequested

[Code]
var
  RestartNeeded: Boolean;

function HasDotNet45: Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 378389);
end;

function OpenVpnInstalled: Boolean;
var
  Path: String;
begin
  Result := False;
  if IsWin64 and RegQueryStringValue(HKLM64, 'SOFTWARE\OpenVPN', 'exe_path', Path) and FileExists(Path) then Result := True
  else if RegQueryStringValue(HKLM32, 'SOFTWARE\OpenVPN', 'exe_path', Path) and FileExists(Path) then Result := True
  else if IsWin64 and FileExists(ExpandConstant('{commonpf64}\OpenVPN\bin\openvpn.exe')) then Result := True
  else if FileExists(ExpandConstant('{commonpf32}\OpenVPN\bin\openvpn.exe')) then Result := True;
end;

function OpenVpnMsi: String;
var
  Version: TWindowsVersion;
begin
  GetWindowsVersionEx(Version);
  if ProcessorArchitecture = paARM64 then
    Result := 'OpenVPN-2.7.10-I001-arm64.msi'
  else if Version.Major >= 10 then
  begin
    if ProcessorArchitecture = paX64 then Result := 'OpenVPN-2.7.10-I001-amd64.msi'
    else Result := 'OpenVPN-2.7.10-I001-x86.msi';
  end
  else
  begin
    { OpenVPN 2.7 needs Windows 10; 2.6 is the last line that still runs on Windows 8 and 8.1. }
    if ProcessorArchitecture = paX64 then Result := 'OpenVPN-2.6.23-I002-amd64.msi'
    else Result := 'OpenVPN-2.6.23-I002-x86.msi';
  end;
end;

function InitializeSetup: Boolean;
var
  ErrorCode: Integer;
begin
  Result := True;
  if not HasDotNet45 then
  begin
    if MsgBox('VPN Connect needs Microsoft .NET Framework 4.5 or newer, which is part of Windows 8 and later but is missing on this PC.' + #13#10#13#10 +
              'Open the Microsoft download page now?', mbError, MB_YESNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet-framework', '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
    Result := False;
  end;
end;

{ A running copy is asked to disconnect and close, so no tunnel outlives its app. }
procedure StopRunningApp;
var
  Code: Integer;
  Exe: String;
begin
  Exe := ExpandConstant('{app}\{#AppExe}');
  if FileExists(Exe) then
    ExecAsOriginalUser(Exe, '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunningApp;
  Result := '';
end;

function RunMsi(Msi, Extra: String): Integer;
var
  Code: Integer;
  Params: String;
begin
  Params := '/i "' + ExpandConstant('{tmp}\') + Msi + '" /passive /norestart ' + Extra + ' /l*v "' + ExpandConstant('{app}\openvpn-install.log') + '"';
  Log('msiexec ' + Params);
  if not Exec(ExpandConstant('{sys}\msiexec.exe'), Params, '', SW_SHOW, ewWaitUntilTerminated, Code) then
    Code := -1;
  Log('msiexec exit code ' + IntToStr(Code));
  Result := Code;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Msi: String;
  Code: Integer;
begin
  if (CurStep <> ssPostInstall) or OpenVpnInstalled then Exit;
  Msi := OpenVpnMsi;
  ExtractTemporaryFile(Msi);
  WizardForm.StatusLabel.Caption := 'Installing OpenVPN (' + Msi + ')...';
  { Only the engine, the interactive service, and the drivers: VPN Connect is the tray app, so the OpenVPN GUI
    is left out. Setting ADDLOCAL replaces the package's default selection, so every needed feature is listed. }
  if Pos('2.6.', Msi) > 0 then
    Code := RunMsi(Msi, 'ADDLOCAL=OpenVPN,OpenVPN.Service,Drivers,Drivers.TAPWindows6,Drivers.Wintun')
  else
    Code := RunMsi(Msi, 'ADDLOCAL=OpenVPN,OpenVPN.Service,Drivers,Drivers.TAPWindows6,Drivers.OvpnDco');
  if ((Code <> 0) and (Code <> 3010) and (Code <> 1641)) or not OpenVpnInstalled then
    Code := RunMsi(Msi, '');
  if ((Code = 0) or (Code = 3010) or (Code = 1641)) and not OpenVpnInstalled then
    Code := -2;
  if (Code = 3010) or (Code = 1641) then
    RestartNeeded := True
  else if Code <> 0 then
    SuppressibleMsgBox('OpenVPN could not be installed (msiexec code ' + IntToStr(Code) + ').' + #13#10 +
                       'Install OpenVPN Community from https://openvpn.net/community-downloads/ and then open VPN Connect.', mbError, MB_OK, IDOK);
end;

function RelaunchRequested: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;

function NeedRestart: Boolean;
begin
  Result := RestartNeeded;
end;

function InitializeUninstall: Boolean;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{app}\{#AppExe}'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'VPNConnect');
end;
