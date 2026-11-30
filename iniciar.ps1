param(
    [switch]$NoBrowser,
    [switch]$Rebuild
)

$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $root "artifacts\publish\EstiloService.exe"
$url = "http://127.0.0.1:5190"
$datos = Join-Path $root "datos"

function Test-Health {
    try {
        Invoke-RestMethod "$url/api/health" -TimeoutSec 2 | Out-Null
        return $true
    }
    catch {
        return $false
    }
}

if (Test-Health) {
    Write-Host "Estilo Maestro ya esta corriendo en $url"
    if (-not $NoBrowser) { Start-Process $url }
    exit 0
}

if ($Rebuild -or -not (Test-Path $exe)) {
    Write-Host "Compilando la aplicacion..."
    & (Join-Path $root "publicar.ps1")
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $exe)) {
        Write-Error "No se pudo compilar. Revisa los errores de arriba."
        exit 1
    }
}

New-Item -ItemType Directory -Force -Path $datos | Out-Null
$env:Estilo__DatabasePath = Join-Path $datos "estilo.db"

$process = Start-Process $exe -PassThru -WorkingDirectory (Split-Path -Parent $exe)
Set-Content -Path (Join-Path $root "estilo.pid") -Value $process.Id

Write-Host "Iniciando Estilo Maestro..."
$ready = $false
for ($i = 0; $i -lt 40; $i++) {
    Start-Sleep -Milliseconds 500
    if (Test-Health) { $ready = $true; break }
}

if (-not $ready) {
    Write-Error "El servicio no respondio. Revisa los registros."
    exit 1
}

Write-Host ""
Write-Host "Listo: $url"
Write-Host "Datos: $datos"
Write-Host "Para detener: .\detener.ps1"
if (-not $NoBrowser) { Start-Process $url }
