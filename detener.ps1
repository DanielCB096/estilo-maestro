$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$pidFile = Join-Path $root "estilo.pid"

$stopped = $false
if (Test-Path $pidFile) {
    $processId = Get-Content $pidFile | Select-Object -First 1
    $process = Get-Process -Id $processId -ErrorAction SilentlyContinue
    if ($process) {
        Stop-Process -Id $process.Id -Force
        Write-Host "Estilo Maestro detenido (PID $($process.Id))."
        $stopped = $true
    }
    Remove-Item $pidFile -Force -ErrorAction SilentlyContinue
}

if (-not $stopped) {
    $connection = Get-NetTCPConnection -LocalPort 5190 -State Listen -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($connection) {
        Stop-Process -Id $connection.OwningProcess -Force
        Write-Host "Estilo Maestro detenido (PID $($connection.OwningProcess))."
        $stopped = $true
    }
}

if (-not $stopped) {
    Write-Host "Estilo Maestro no esta corriendo."
}
