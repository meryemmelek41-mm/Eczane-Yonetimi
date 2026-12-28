; Eczane Yönetimi Otomasyonu — Inno Setup Kurulum Betiği (Windows)
; Kullanım (PowerShell, repo kök klasöründe):
;   1) dotnet publish src\Eczane.WinForms\Eczane.WinForms.csproj -c Release -r win-x64 --self-contained true -o publish\win-x64
;   2) Inno Setup Compiler ile bu dosyayı açıp Compile (Ctrl+F9) basın.
;   Çıktı: installer\output\EczaneYonetimi-Setup.exe

#define MyAppName "Eczane Yönetimi Otomasyonu"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Meryem Melek ŞİMŞEK"
#define MyAppURL "https://github.com/meryemmelek41-mm/Eczane-Yonetimi"
#define MyAppExeName "Eczane.WinForms.exe"

[Setup]
AppId={{8F6C3B42-4D9E-4B15-9A1D-7E2C5F0B19A1}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\EczaneYonetimi
DisableProgramGroupPage=yes
OutputDir=output
OutputBaseFilename=EczaneYonetimi-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\src\Eczane.WinForms\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
