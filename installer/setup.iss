; GunlukArsiv Windows kurulum betiği (Inno Setup 6.3+)
; Derleme: scripts\build-installer.ps1  (veya: ISCC.exe /DAppVersion=1.3.0 /DPublishDir=..\artifacts\publish installer\setup.iss)

#ifndef AppVersion
  #define AppVersion "1.3.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\installer"
#endif

#define AppName "GunlukArsiv"
#define AppExe "GunlukArsiv.exe"
#define AppUrl "https://github.com/omurbektass/gunlukarsiv"

[Setup]
; AppId sürümler arasında DEĞİŞMEMELİDİR; yükseltmeler buna göre tanınır.
AppId={{6B0E2C4A-8F7D-4E1B-9C3A-2D5F7A9B1E40}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=GunlukArsiv contributors
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
AppUpdatesURL={#AppUrl}/releases
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
OutputDir={#OutputDir}
OutputBaseFilename=GunlukArsiv-Setup-v{#AppVersion}
SetupIconFile=..\src\GunlukArsiv\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog commandline
CloseApplications=yes
RestartApplications=no
UsePreviousAppDir=yes
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} Kurulumu

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
turkish.JournalPageTitle=Günlüklerin kayıt konumu
turkish.JournalPageDesc=Günlükleriniz nereye kaydedilsin?
turkish.JournalPageInfo=Günlükler bu klasörde standart TXT dosyaları olarak (YYYY\AA\YYYY-AA-GG.txt) saklanır. Program Files içinde olmayan, yazma izniniz olan bir klasör seçin. Bu konumu daha sonra uygulamanın ayarlarından değiştirebilirsiniz.
turkish.JournalInProgramFiles=Günlükler Program Files klasörüne kaydedilemez. Lütfen başka bir klasör seçin.
turkish.LaunchApp=GunlukArsiv'i başlat
english.JournalPageTitle=Journal location
english.JournalPageDesc=Where should your journal entries be stored?
english.JournalPageInfo=Entries are stored in this folder as standard TXT files (YYYY\MM\YYYY-MM-DD.txt). Choose a folder you can write to, outside Program Files. You can change this later in the app settings.
english.JournalInProgramFiles=Journal entries cannot be stored in Program Files. Please choose another folder.
english.LaunchApp=Launch GunlukArsiv

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent
; Uygulamanın kendi başlattığı otomatik güncellemeden sonra (/AUTOUPDATE=1) uygulama yeniden açılır. Kurulum yönetici
; olarak çalıştığı için explorer üzerinden açılır: uygulama yönetici değil, normal kullanıcı olarak çalışır.
Filename: "{win}\explorer.exe"; Parameters: """{app}\{#AppExe}"""; Flags: nowait skipifnotsilent; Check: IsAutoUpdate

[UninstallDelete]
; Yalnızca kurulumun oluşturduğu dosya silinir. Günlükler ve %APPDATA%\GunlukArsiv içindeki ayarlar ASLA silinmez.
Type: files; Name: "{app}\defaults.ini"

[Code]
var
  JournalPage: TInputDirWizardPage;

function IsAutoUpdate(): Boolean;
begin
  Result := ExpandConstant('{param:AUTOUPDATE|0}') = '1';
end;

function DefaultJournalDir(): String;
begin
  Result := ExpandConstant('{userdocs}\GunlukArsiv\Gunlukler');
end;

procedure InitializeWizard();
begin
  JournalPage := CreateInputDirPage(wpSelectDir,
    CustomMessage('JournalPageTitle'), CustomMessage('JournalPageDesc'),
    CustomMessage('JournalPageInfo'), False, '');
  JournalPage.Add('');
  { Sessiz kurulumda /JOURNALDIR="..." parametresiyle de verilebilir. }
  JournalPage.Values[0] := ExpandConstant('{param:JOURNALDIR|}');
  if JournalPage.Values[0] = '' then
    JournalPage.Values[0] := GetPreviousData('JournalDir', DefaultJournalDir());
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  SetPreviousData(PreviousDataKey, 'JournalDir', JournalPage.Values[0]);
end;

function IsInside(const Path, Root: String): Boolean;
var
  P, R: String;
begin
  P := AddBackslash(Lowercase(Path));
  R := AddBackslash(Lowercase(Root));
  Result := (R <> '\') and (Copy(P, 1, Length(R)) = R);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = JournalPage.ID) then
  begin
    if IsInside(JournalPage.Values[0], ExpandConstant('{commonpf}'))
      or IsInside(JournalPage.Values[0], ExpandConstant('{commonpf32}'))
      or IsInside(JournalPage.Values[0], ExpandConstant('{app}')) then
    begin
      MsgBox(CustomMessage('JournalInProgramFiles'), mbError, MB_OK);
      Result := False;
    end;
  end;
end;

function GetJournalDir(Param: String): String;
begin
  Result := JournalPage.Values[0];
  if Result = '' then
    Result := DefaultJournalDir();
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    ForceDirectories(GetJournalDir(''));
    { Uygulama ilk açılışta (henüz ayarı yoksa) bu klasörü kullanır; mevcut kullanıcı ayarları her zaman önceliklidir.
      Türkçe karakterli yolların bozulmaması için dosya UTF-8 olarak yazılır ([INI] bölümü ANSI yazar). }
    SaveStringsToUTF8File(ExpandConstant('{app}\defaults.ini'), ['[Storage]', 'JournalFolder=' + GetJournalDir('')], False);
  end;
end;
