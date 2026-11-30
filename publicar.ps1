param(
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$front = Join-Path $root "EstiloFront"
$output = Join-Path $root "artifacts\publish"

Push-Location $front
try {
    if (-not (Test-Path (Join-Path $front "node_modules"))) {
        npm install
        if ($LASTEXITCODE -ne 0) { throw "No se pudieron instalar las dependencias del front." }
    }
    npm run build
    if ($LASTEXITCODE -ne 0) { throw "No se pudo compilar el front." }
}
finally {
    Pop-Location
}

if (Test-Path $output) { Remove-Item $output -Recurse -Force }

dotnet publish (Join-Path $root "src\EstiloService\EstiloService.csproj") `
    -c Release -r $Runtime --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $output

if ($LASTEXITCODE -ne 0) { throw "No se pudo publicar el servicio." }

Write-Host "Listo: $output\EstiloService.exe"
