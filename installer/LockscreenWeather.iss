; Installer of Lockscreen Weather. Built by build-installer.ps1, which passes every define below.
; Runs as the signed-in user: the MSIX package is per user. Only certutil (LocalMachine\TrustedPeople) asks for admin rights.
; Everything that can fail happens in PrepareToInstall, so a failure leaves nothing half installed.
#ifndef AppVersion
  #error Run build-installer.ps1
#endif
#define AppName "Lockscreen Weather"
#ifndef NetMajor
  #define NetMajor "10"
#endif
#ifndef RuntimeName
  #define RuntimeName "Microsoft.WindowsAppRuntime.2"
#endif
#define RuntimeMin "2.7.2.0"
#define NetUrl "https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe"
#define RuntimeUrl "https://aka.ms/windowsappsdk/2.7/latest/windowsappruntimeinstall-x64.exe"

[Setup]
AppId={{6B0E3C52-3D0B-4C0E-9A57-4C6B1B9E5D21}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Lockscreen Weather contributors
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
UninstallDisplayName={#AppName} (setup)
DefaultDirName={localappdata}\Programs\LockscreenWeather
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=no
; the Windows App SDK license requires that users agree to terms
LicenseFile=terms.txt
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.22000
OutputDir={#OutputDir}
OutputBaseFilename={#OutputName}
Compression={#Compression}
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes
CloseApplications=no
SetupLogging=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "vi"; MessagesFile: "languages\Vietnamese.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "zhs"; MessagesFile: "languages\ChineseSimplified.isl"
Name: "zht"; MessagesFile: "languages\ChineseTraditional.isl"

#include "messages.iss"

[Files]
Source: "{#MsixPath}"; DestName: "app.msix"; Flags: dontcopy
Source: "{#CerPath}"; DestName: "app.cer"; Flags: dontcopy
; kept for the uninstaller
Source: "setup-helper.ps1"; DestDir: "{app}"; Flags: ignoreversion

[Run]
Filename: "{win}\explorer.exe"; Parameters: "shell:AppsFolder\{#FamilyName}!Settings"; Description: "{cm:OpenApp}"; Flags: postinstall nowait skipifsilent

[Code]
const
  NoNet = 1; NoRuntime = 2; SideloadOff = 4; NewerInstalled = 8; CertTrusted = 16; CheckFailed = 512;
var
  PrereqPage: TWizardPage;
  CertPage: TInputOptionWizardPage;
  NetLabel, RuntimeLabel, NoteLabel: TNewStaticText;
  NetButton, RuntimeButton: TNewButton;
  State: Integer;
  Closing: Boolean;

{ ---- helper ---- }

function RunHelper(const Script, Action, Extra: String; var Detail: String): Integer;
var
  DetailFile: String;
  Raw: AnsiString;
begin
  DetailFile := ExpandConstant('{tmp}\detail.txt');
  DeleteFile(DetailFile);
  if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
      '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' + Script + '" -Action ' + Action + ' -Detail "' + DetailFile + '" ' + Extra,
      '', SW_HIDE, ewWaitUntilTerminated, Result) then
    Result := 14;
  Detail := '';
  if LoadStringFromFile(DetailFile, Raw) then Detail := UTF8Decode(Raw);
  StringChangeEx(Detail, #$FEFF, '', True);
  Detail := Trim(Detail);
  Log('helper ' + Action + ' -> ' + IntToStr(Result) + #13#10 + Detail);
end;

function HelperScript: String;
begin
  Result := ExpandConstant('{tmp}\setup-helper.ps1');
  if not FileExists(Result) then ExtractTemporaryFile('setup-helper.ps1');
end;

function Check: Boolean;
var
  Code: Integer;
  Detail: String;
begin
  Code := RunHelper(HelperScript, 'check', '-Version {#AppVersion} -Thumbprint {#Thumbprint} -NetMajor {#NetMajor} -RuntimeName {#RuntimeName} -RuntimeMin {#RuntimeMin}', Detail);
  { below 256: PowerShell itself failed, for example blocked by a policy }
  if Code >= 256 then State := Code - 256 else State := CheckFailed;
  Result := (State and (NoNet or NoRuntime or SideloadOff or NewerInstalled or CheckFailed)) = 0;
end;

function Blockers: String;
begin
  Result := '';
  if (State and NoNet) <> 0 then Result := Result + #13#10 + '- .NET {#NetMajor} Runtime (x64): {#NetUrl}';
  if (State and NoRuntime) <> 0 then Result := Result + #13#10 + '- Windows App Runtime 2.7 (x64): {#RuntimeUrl}';
  if Result <> '' then Result := CustomMessage('Missing') + Result;
  if (State and SideloadOff) <> 0 then Result := Result + #13#10#13#10 + CustomMessage('Sideload');
  if (State and NewerInstalled) <> 0 then Result := Result + #13#10#13#10 + CustomMessage('Newer');
  if (State and CheckFailed) <> 0 then Result := CustomMessage('CheckFailed');
  Result := Trim(Result);
end;

{ ---- certificate: LocalMachine\TrustedPeople only, never Root ---- }

function CertUtil(const Args: String): Boolean;
var
  Code: Integer;
begin
  Result := ShellExec('runas', ExpandConstant('{sys}\certutil.exe'), Args, '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
  Log('certutil ' + Args + ' -> ' + IntToStr(Code));
end;

{ ---- requirements page ---- }

procedure ShowState(ALabel: TNewStaticText; AButton: TNewButton; const Name: String; Missing: Boolean);
begin
  if Missing then ALabel.Caption := #$2717 + '  ' + Name + ' ' + #$2014 + ' ' + CustomMessage('NotFound')
  else ALabel.Caption := #$2713 + '  ' + Name + ' ' + #$2014 + ' ' + CustomMessage('Found');
  if Missing then ALabel.Font.Color := clRed else ALabel.Font.Color := clGreen;
  AButton.Visible := Missing;
end;

procedure RefreshPrereqs;
var
  Ok: Boolean;
begin
  WizardForm.NextButton.Enabled := False;
  Ok := Check;
  ShowState(NetLabel, NetButton, '.NET {#NetMajor} Runtime (x64)', (State and NoNet) <> 0);
  ShowState(RuntimeLabel, RuntimeButton, 'Windows App Runtime 2.7 (x64)', (State and NoRuntime) <> 0);
  NoteLabel.Caption := '';
  if (State and (NoNet or NoRuntime)) <> 0 then NoteLabel.Caption := CustomMessage('InstallFirst');
  if (State and SideloadOff) <> 0 then NoteLabel.Caption := Trim(NoteLabel.Caption + #13#10#13#10 + CustomMessage('Sideload'));
  if (State and NewerInstalled) <> 0 then NoteLabel.Caption := Trim(NoteLabel.Caption + #13#10#13#10 + CustomMessage('Newer'));
  if (State and CheckFailed) <> 0 then
  begin
    NetLabel.Caption := '';
    RuntimeLabel.Caption := '';
    NoteLabel.Caption := CustomMessage('CheckFailed');
  end;
  { silent: go on, PrepareToInstall stops and logs the reason }
  WizardForm.NextButton.Enabled := Ok or WizardSilent;
end;

procedure OpenUrl(const Url: String);
var
  Code: Integer;
begin
  ShellExec('open', Url, '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

procedure NetClick(Sender: TObject); begin OpenUrl('{#NetUrl}'); end;
procedure RuntimeClick(Sender: TObject); begin OpenUrl('{#RuntimeUrl}'); end;
procedure RecheckClick(Sender: TObject); begin RefreshPrereqs; end;

function AddText(Top, Height: Integer): TNewStaticText;
begin
  Result := TNewStaticText.Create(PrereqPage);
  Result.Parent := PrereqPage.Surface;
  Result.AutoSize := False;
  Result.WordWrap := True;
  Result.SetBounds(0, ScaleY(Top), PrereqPage.SurfaceWidth, ScaleY(Height));
end;

function AddButton(Left, Top: Integer; const Caption: String; Click: TNotifyEvent): TNewButton;
begin
  Result := TNewButton.Create(PrereqPage);
  Result.Parent := PrereqPage.Surface;
  Result.Caption := Caption;
  Result.SetBounds(Left, ScaleY(Top), WizardForm.CalculateButtonWidth([Caption]), WizardForm.NextButton.Height);
  Result.OnClick := Click;
end;

procedure InitializeWizard;
begin
  PrereqPage := CreateCustomPage(wpLicense, CustomMessage('PrereqTitle'), CustomMessage('PrereqSub'));
  NetLabel := AddText(0, 18);
  NetButton := AddButton(ScaleX(16), 20, CustomMessage('Download'), @NetClick);
  RuntimeLabel := AddText(56, 18);
  RuntimeButton := AddButton(ScaleX(16), 76, CustomMessage('Download'), @RuntimeClick);
  NoteLabel := AddText(112, 72);
  AddButton(0, 190, CustomMessage('Recheck'), @RecheckClick);

  CertPage := CreateInputOptionPage(PrereqPage.ID, CustomMessage('CertTitle'), CustomMessage('CertSub'),
    FmtMessage(CustomMessage('CertBody'), ['{#Thumbprint}']), True, False);
  CertPage.Add(CustomMessage('CertAgree'));
  CertPage.Add(CustomMessage('CertDecline'));
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = PrereqPage.ID then RefreshPrereqs;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = CertPage.ID) and ((State and CertTrusted) <> 0);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID <> CertPage.ID) or WizardSilent then Exit;
  Result := CertPage.SelectedValueIndex = 0;
  if CertPage.SelectedValueIndex = -1 then
    MsgBox(CustomMessage('CertChoose'), mbInformation, MB_OK)
  else if CertPage.SelectedValueIndex = 1 then
  begin
    Log('certificate declined');
    MsgBox(CustomMessage('CertDeclined'), mbInformation, MB_OK);
    Closing := True;
    WizardForm.Close;
  end;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  if Closing then Confirm := False;
end;

{ ---- the installation itself ---- }

function InstallError(Code: Integer; const Detail: String): String;
begin
  case Code of
    10: Result := CustomMessage('InUse');
    13: Result := CustomMessage('Newer');
  else
    Result := FmtMessage(CustomMessage('InstallFailed'), [IntToStr(Code)]);
  end;
  if Detail <> '' then Result := Result + #13#10#13#10 + Detail;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
  Detail: String;
  Added: Boolean;
begin
  Result := '';
  if not Check then
  begin
    Result := Blockers;
    Exit;
  end;
  Added := (State and CertTrusted) = 0;
  if Added then
  begin
    { a silent installation has no consent page: the consent must be given on the command line }
    if (CertPage.SelectedValueIndex <> 0) and (ExpandConstant('{param:TRUSTCERT|0}') <> '1') then
    begin
      Result := CustomMessage('CertDeclined');
      Exit;
    end;
    ExtractTemporaryFile('app.cer');
    CertUtil('-addstore TrustedPeople "' + ExpandConstant('{tmp}\app.cer') + '"');
    Check;
    if (State and CertTrusted) = 0 then
    begin
      Result := CustomMessage('CertFailed');
      Exit;
    end;
  end;
  ExtractTemporaryFile('app.msix');
  Code := RunHelper(HelperScript, 'install', '-Version {#AppVersion} -Msix "' + ExpandConstant('{tmp}\app.msix') + '"', Detail);
  if Code <> 0 then
  begin
    Result := InstallError(Code, Detail);
    { nothing half installed: take back the certificate added a moment ago }
    if Added then CertUtil('-delstore TrustedPeople {#Thumbprint}');
  end;
end;

{ ---- uninstall: package first, then the certificate ---- }

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
  Detail: String;
begin
  if CurUninstallStep <> usUninstall then Exit;
  Code := RunHelper(ExpandConstant('{app}\setup-helper.ps1'), 'uninstall', '', Detail);
  if Code <> 0 then
  begin
    SuppressibleMsgBox(FmtMessage(CustomMessage('UninstallFailed'), [Detail]), mbError, MB_OK, IDOK);
    Abort;
  end;
  Code := RunHelper(ExpandConstant('{app}\setup-helper.ps1'), 'check', '-Thumbprint {#Thumbprint}', Detail);
  if (Code >= 256) and ((Code - 256) and CertTrusted = 0) then Exit; { already gone }
  if not CertUtil('-delstore TrustedPeople {#Thumbprint}') then
    SuppressibleMsgBox(FmtMessage(CustomMessage('CertKept'), ['{#Thumbprint}']), mbInformation, MB_OK, IDOK);
end;
