<#
.SYNOPSIS
Publica TakiOne.exe (win-x64, Self-Contained, Unpackaged) y compila el instalador Inno Setup 6.
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$RuntimeIdentifier = "win-x64",
    [switch]$SkipPublish
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptDir
$csprojPath = Join-Path $repoRoot "TakiOneWUI\TakiOneWUI.csproj"
$issPath = Join-Path $scriptDir "TakiOne_Setup.iss"
$publishDir = Join-Path $repoRoot "TakiOneWUI\bin\$Configuration\net10.0-windows10.0.26100.0\$RuntimeIdentifier\publish"
$releasesDir = Join-Path $repoRoot "Releases"

if (-not (Test-Path $csprojPath)) {
    throw "No se encontró el proyecto: $csprojPath"
}

[xml]$projXml = Get-Content -Path $csprojPath -Raw
$versionNode = $projXml.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -First 1
$appVersion = if ([string]::IsNullOrWhiteSpace($versionNode)) { "1.0.0" } else { $versionNode.Trim() }

Write-Host "=== TakiOne POS Build & Installer (v$appVersion) ===" -ForegroundColor Cyan

if (-not $SkipPublish) {
    if (Test-Path $publishDir) {
        Write-Host "Limpiando carpeta de publicación: $publishDir"
        Remove-Item -Recurse -Force $publishDir
    }

    Write-Host "Publicando TakiOne.exe ($Configuration | $RuntimeIdentifier | self-contained)..."
    dotnet publish $csprojPath -c $Configuration -r $RuntimeIdentifier --self-contained true -p:Platform=x64
    if ($LASTEXITCODE -ne 0) {
        throw "Falló dotnet publish con código $LASTEXITCODE."
    }
}

$exePath = Join-Path $publishDir "TakiOne.exe"
$priPath = Join-Path $publishDir "TakiOne.pri"
$appSettingsPath = Join-Path $publishDir "appsettings.json"
$masterSqlPath = Join-Path $publishDir "database\TakiOneBD.sql"
$migrationsDir = Join-Path $publishDir "database\migrations"

foreach ($required in @($exePath, $priPath, $appSettingsPath, $masterSqlPath)) {
    if (-not (Test-Path $required)) {
        throw "Falta archivo requerido en la publicación: $required"
    }
}

$migrationCount = if (Test-Path $migrationsDir) { (Get-ChildItem -Path $migrationsDir -Filter *.sql).Count } else { 0 }
Write-Host "Publicación verificada: TakiOne.exe, TakiOne.pri, appsettings.json, database\TakiOneBD.sql y $migrationCount migración(es)." -ForegroundColor Green

$isccCandidates = @(
    (Get-Command "ISCC.exe" -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -ErrorAction SilentlyContinue),
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe"
) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) -and (Test-Path $_) }

$isccExe = $isccCandidates | Select-Object -First 1
if ([string]::IsNullOrWhiteSpace($isccExe)) {
    Write-Warning "Inno Setup 6 (ISCC.exe) no está instalado en este equipo."
    Write-Host "Instala Inno Setup 6 desde https://jrsoftware.org/isinfo.php y luego ejecuta:" -ForegroundColor Yellow
    Write-Host "  `"<ruta>\ISCC.exe`" /DMyAppVersion=$appVersion /DPublishDir=`"$publishDir`" `"$issPath`""
    exit 0
}

New-Item -ItemType Directory -Path $releasesDir -Force | Out-Null
Write-Host "Compilando instalador con $isccExe ..."
& $isccExe "/DMyAppVersion=$appVersion" "/DPublishDir=$publishDir" "$issPath"
if ($LASTEXITCODE -ne 0) {
    throw "Falló ISCC.exe con código $LASTEXITCODE."
}

$outputInstaller = Join-Path $releasesDir "TakiOne_Setup_v$appVersion.exe"
Write-Host "Instalador generado exitosamente: $outputInstaller" -ForegroundColor Green
