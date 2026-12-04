; Script de instalador oficial para TakiOne POS (Inno Setup 6)
; Compilar mediante Installer\build-installer.ps1 o:
; ISCC.exe /DMyAppVersion=1.0.0 /DPublishDir="..." Installer\TakiOne_Setup.iss

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#ifndef PublishDir
  #define PublishDir "..\TakiOneWUI\bin\Release\net10.0-windows10.0.26100.0\win-x64\publish"
#endif

#define MyAppName "TakiOne POS"
#define MyAppPublisher "TakiOne"
#define MyAppExeName "TakiOne.exe"

[Setup]
; GUID fijo y permanente: permite actualizaciones oficiales sobre instalaciones existentes sin duplicar entrada
AppId={{8F3D2A91-4C6B-4E19-9A2D-7B5E10C4F821}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\TakiOne
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
CloseApplications=force
RestartApplications=yes
CloseApplicationsFilter=*.exe
PrivilegesRequired=admin
OutputDir=..\Releases
OutputBaseFilename=TakiOne_Setup_v{#MyAppVersion}
SetupIconFile=..\TakiOneWUI\Assets\AppIcon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/normal
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el Escritorio"; GroupDescription: "Opciones adicionales:"; Flags: checkedonce
Name: "autostart"; Description: "Iniciar {#MyAppName} automáticamente al encender Windows"; GroupDescription: "Opciones adicionales:"; Flags: unchecked

[Files]
; Binarios self-contained (.NET 10 + WinAppSDK + TakiOne.pri + Assets + database\ + appsettings.json base)
; NOTA: nunca sobreescribe %LocalAppData%\TakiOne\appsettings.json ni la BD TakiOneBD.
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "TakiOnePOS"; ValueData: """{app}\{#MyAppExeName}"""; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Iniciar {#MyAppName} ahora"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

; IMPORTANTE: No existe [UninstallDelete] sobre %LocalAppData%\TakiOne ni acciones sobre TakiOneBD
; para preservar siempre la configuración del cliente, logos locales y la base de datos.

[Code]
function IsSqlServerOrLocalDbInstalled(): Boolean;
var
  Names: TArrayOfString;
begin
  Result := False;

  if RegGetSubkeyNames(HKEY_LOCAL_MACHINE, 'SOFTWARE\Microsoft\Microsoft SQL Server Local DB\Installed Versions', Names) then
  begin
    if GetArrayLength(Names) > 0 then
    begin
      Result := True;
      Exit;
    end;
  end;

  if RegGetValueNames(HKEY_LOCAL_MACHINE, 'SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL', Names) then
  begin
    if GetArrayLength(Names) > 0 then
    begin
      Result := True;
      Exit;
    end;
  end;

  if RegGetValueNames(HKEY_LOCAL_MACHINE, 'SOFTWARE\WOW6432Node\Microsoft\Microsoft SQL Server\Instance Names\SQL', Names) then
  begin
    if GetArrayLength(Names) > 0 then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

procedure InstallLocalDbIfNeeded();
var
  LocalDbMsi: String;
  ResultCode: Integer;
begin
  if IsSqlServerOrLocalDbInstalled() then
    Exit;

  LocalDbMsi := ExpandConstant('{src}\Prerequisites\SqlLocalDB.msi');
  if not FileExists(LocalDbMsi) then
    Exit;

  Log('SQL Server / LocalDB no detectado. Instalando SqlLocalDB.msi de forma silenciosa...');
  if not Exec('msiexec.exe', '/i "' + LocalDbMsi + '" /qn IACCEPTSQLLOCALDBLICENSETERMS=YES', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    Log('No se pudo iniciar msiexec para SqlLocalDB.msi. Código: ' + IntToStr(ResultCode));
  end
  else
  begin
    Log('SqlLocalDB.msi finalizado con código: ' + IntToStr(ResultCode));
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
  begin
    InstallLocalDbIfNeeded();
  end;
end;
