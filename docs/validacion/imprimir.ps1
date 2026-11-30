$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$guion = Join-Path $root "guion-entrevista.html"
$preventa = Join-Path $root "hoja-preventa.html"

if (-not (Test-Path $guion) -or -not (Test-Path $preventa)) {
    Write-Error "No se encontraron las hojas imprimibles."
    exit 1
}

Start-Process $guion
Start-Process $preventa
Write-Host "Se abrieron las dos hojas. Usa Ctrl+P en cada una para imprimir."
