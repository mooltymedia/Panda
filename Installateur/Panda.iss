#ifndef AppVersion
  #error AppVersion is required
#endif
#ifndef SourceDir
  #error SourceDir is required
#endif

[Setup]
AppId={{0764C9CD-1033-41F5-AD8C-3F827E7DBBB5}
AppName=Panda
AppVersion={#AppVersion}
AppVerName=Panda {#AppVersion}
AppPublisher=MooltyMedia
AppPublisherURL=https://github.com/mooltymedia/Panda
AppSupportURL=https://github.com/mooltymedia/Panda
AppUpdatesURL=https://github.com/mooltymedia/Panda/releases/latest
AppMutex=MooltyMedia.Panda
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\MooltyMedia\Panda
DisableProgramGroupPage=yes
DisableDirPage=no
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputBaseFilename=Panda-{#AppVersion}-setup
SetupIconFile=..\Sources\Panda\Assets\panda.ico
UninstallDisplayIcon={app}\Panda.exe
UninstallDisplayName=Panda
WizardStyle=modern dynamic
ShowLanguageDialog=no
Compression=lzma2/max
SolidCompression=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"

[Messages]
en.UninstalledAll=%1 was removed. Your household is kept in AppData\Local\MooltyMedia\Panda.
fr.UninstalledAll=%1 a été désinstallé. Ton foyer est gardé dans AppData\Local\MooltyMedia\Panda.
es.UninstalledAll=%1 se ha desinstalado. Tu hogar se conserva en AppData\Local\MooltyMedia\Panda.
pt.UninstalledAll=%1 foi desinstalado. Os dados da sua casa continuam em AppData\Local\MooltyMedia\Panda.
de.UninstalledAll=%1 wurde entfernt. Dein Haushalt bleibt in AppData\Local\MooltyMedia\Panda erhalten.
it.UninstalledAll=%1 è stato disinstallato. I dati della tua casa restano in AppData\Local\MooltyMedia\Panda.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion
Source: "config.json"; DestDir: "{app}"; Flags: onlyifdoesntexist

[Icons]
Name: "{autoprograms}\Panda"; Filename: "{app}\Panda.exe"
Name: "{autodesktop}\Panda"; Filename: "{app}\Panda.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Panda.exe"; Description: "{cm:LaunchProgram,Panda}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\Panda.exe"; Flags: nowait runasoriginaluser skipifnotsilent; Check: MustRelaunch

[Code]
function MustRelaunch: Boolean;
begin
  Result := ExpandConstant('{param:RELAUNCH|0}') = '1';
end;
