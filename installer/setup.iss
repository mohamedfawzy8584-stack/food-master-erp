; Inno Setup 6 script - FOOD MASTER ERP
; يبني مُثبّت Setup.exe من مجلد publish الناتج عن dotnet publish
; الاستخدام: ISCC.exe /DMyAppVersion=1.0.63 installer\setup.iss
;
; ملاحظة مهمة عن البيانات:
; قاعدة البيانات بتاعة البرنامج بتتخزن في %LOCALAPPDATA%\FoodMasterERP\foodmaster.db
; (نفس المسار في النسخة المحمولة والنسخة المثبتة، فالبيانات بتنتقل معاك).
; عشان كده البرنامج نفسه بيتثبت في مجلد فرعي %LOCALAPPDATA%\FoodMasterERP\app
; وإلغاء التثبيت بيمسح مجلد البرنامج بس، ومش بيلمس قاعدة البيانات ولا النسخ الاحتياطية.

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif
#define MyAppName "FOOD MASTER ERP"
#define MyAppPublisher "FOOD MASTER"
#define MyAppExeName "FoodMasterERP.exe"

[Setup]
AppId={{8D3C1B22-4E52-4F0B-9E4C-F00DMASTER0001}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\FoodMasterERP\app
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
DisableDirPage=yes
DisableWelcomePage=no
AllowNoIcons=yes
OutputDir=..\dist
OutputBaseFilename=FOOD_MASTER_ERP_setup_v{#MyAppVersion}
SetupIconFile=app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
CloseApplications=yes
RestartApplications=no
UsePreviousAppDir=yes
UsePreviousGroup=yes
UsePreviousTasks=yes

[Languages]
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#MyAppExeName}"; Comment: "{#MyAppName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon; Comment: "{#MyAppName}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; مجلد البرنامج فقط. قاعدة البيانات (%LOCALAPPDATA%\FoodMasterERP\foodmaster.db) مش جواه ومش بتتمسح.
Type: filesandordirs; Name: "{app}"
