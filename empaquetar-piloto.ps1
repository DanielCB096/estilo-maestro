param(
    [switch]$NoBuild
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$publish = Join-Path $root "artifacts\publish"

if (-not $NoBuild) {
    & (Join-Path $root "publicar.ps1")
    if ($LASTEXITCODE -ne 0) { throw "No se pudo publicar el ejecutable." }
}

$exe = Join-Path $publish "EstiloService.exe"
if (-not (Test-Path $exe)) {
    throw "Falta el ejecutable publicado. Corre .\publicar.ps1 primero."
}

$project = Get-Content (Join-Path $root "src\EstiloService\EstiloService.csproj") -Raw
if ($project -notmatch "<Version>([^<]+)</Version>") { throw "No se encontró la versión del proyecto." }
$version = $Matches[1]

$name = "EstiloMaestro-$version-win-x64"
$target = Join-Path $root "artifacts\piloto\$name"
$zip = "$target.zip"

if (Test-Path $target) { Remove-Item $target -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }
New-Item -ItemType Directory -Force -Path $target | Out-Null

Copy-Item $exe (Join-Path $target "EstiloMaestro.exe")
Copy-Item (Join-Path $publish "wwwroot") (Join-Path $target "wwwroot") -Recurse
Copy-Item (Join-Path $publish "licencia-publica.pem") $target
Copy-Item (Join-Path $publish "EstiloService.staticwebassets.endpoints.json") $target

$docs = Join-Path $root "docs\piloto"
Copy-Item (Join-Path $docs "INSTALAR.txt") $target
Copy-Item (Join-Path $docs "GUIA-RAPIDA.html") $target
Copy-Item (Join-Path $docs "REGISTRO-PILOTO.csv") $target

$hash = (Get-FileHash (Join-Path $target "EstiloMaestro.exe") -Algorithm SHA256).Hash
Set-Content -Path (Join-Path $target "SHA256.txt") -Value "$hash  EstiloMaestro.exe" -Encoding ASCII

Compress-Archive -Path (Join-Path $target "*") -DestinationPath $zip -CompressionLevel Optimal
$zipHash = (Get-FileHash $zip -Algorithm SHA256).Hash
$size = [math]::Round((Get-Item $zip).Length / 1MB, 1)

Write-Host ""
Write-Host "Paquete de piloto: $zip"
Write-Host "Tamaño: $size MB"
Write-Host "SHA-256 exe: $hash"
Write-Host "SHA-256 zip: $zipHash"
Write-Host ""
Write-Host "Cópialo a USB. No lo publiques en GitHub todavía."
