; Installer NumDeck (Inno Setup 6)
; Dibuat otomatis oleh GitHub Actions: ISCC /DVersiApp=0.1.0 /DSumber=<folder publish> installer\numdeck.iss

#ifndef VersiApp
  #define VersiApp "0.1.0"
#endif
#ifndef Sumber
  #define Sumber "..\publish"
#endif

[Setup]
AppId={{95AE721D-9BCB-4196-8E93-B42F7BC375D4}
AppName=NumDeck
AppVersion={#VersiApp}
AppVerName=NumDeck {#VersiApp}
AppPublisher=Bengkel SuS (@SuS_X_x)
AppPublisherURL=https://github.com/mikotos59-dotcom/numdeck
DefaultDirName={localappdata}\Programs\NumDeck
DefaultGroupName=NumDeck
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
OutputDir=..\dist
OutputBaseFilename=NumDeck-{#VersiApp}-setup
SetupIconFile=..\aset\numdeck.ico
UninstallDisplayIcon={app}\NumDeck.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=force
RestartApplications=no

[Tasks]
Name: "desktop"; Description: "Buat ikon di Desktop"; GroupDescription: "Ikon tambahan:"; Flags: unchecked

[InstallDelete]
; versi lama dibersihkan dulu supaya tidak ada file sisa yang bentrok
Type: filesandordirs; Name: "{app}\*.dll"

[Files]
Source: "{#Sumber}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\NumDeck"; Filename: "{app}\NumDeck.exe"
Name: "{autodesktop}\NumDeck"; Filename: "{app}\NumDeck.exe"; Tasks: desktop

[Registry]
; NumDeck sendiri yang menulis "jalan saat Windows menyala"; dihapus saat uninstall
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "NumDeck"; Flags: uninsdeletevalue dontcreatekey

[Run]
Filename: "{app}\NumDeck.exe"; Description: "Jalankan NumDeck"; Flags: nowait postinstall skipifsilent
; pembaruan otomatis (mode senyap): langsung jalankan lagi
Filename: "{app}\NumDeck.exe"; Flags: nowait; Check: WizardSilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM NumDeck.exe"; Flags: runhidden; RunOnceId: "TutupNumDeck"
