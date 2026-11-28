param(
    [string]$ConnectionString = "Server=(localdb)\MSSQLLocalDB;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;"
)

$ErrorActionPreference = "Stop"
$projectDir = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$projectFile = Join-Path $projectDir "TakiOneWUI.csproj"

Write-Host "Regenerando entidades Database-First desde SQL Server hacia Data\Generated..." -ForegroundColor Cyan

dotnet ef dbcontext scaffold `
    "$ConnectionString" `
    Microsoft.EntityFrameworkCore.SqlServer `
    --project "$projectFile" `
    --startup-project "$projectFile" `
    --context "TakiOneDbContext" `
    --context-dir "Data\Generated\Context" `
    --context-namespace "TakiOneWUI.Data.Generated.Context" `
    --output-dir "Data\Generated\Entities" `
    --namespace "TakiOneWUI.Data.Generated.Entities" `
    --no-onconfiguring `
    --no-pluralize `
    --use-database-names `
    --force

Write-Host "Scaffold completado. El código manual en Data\Partials\ permanece intacto." -ForegroundColor Green
