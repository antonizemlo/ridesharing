param(
    [string]$MapFile = "",
    [ValidateSet("car", "bicycle", "foot")]
    [string]$Profile = "car",
    [ValidateSet("mld", "ch")]
    [string]$Algorithm = "mld",
    [int]$Port = 5000,
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"

$Image = "ghcr.io/project-osrm/osrm-backend"
$DataDir = $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($MapFile)) {
    $PbfFiles = @(Get-ChildItem -Path $DataDir -Filter "*.osm.pbf" -File)
    if ($PbfFiles.Count -eq 0) {
        throw "No .osm.pbf file found in $DataDir"
    }
    if ($PbfFiles.Count -gt 1) {
        $Names = ($PbfFiles | ForEach-Object { $_.Name }) -join ", "
        throw "Multiple .osm.pbf files found ($Names). Specify one with -MapFile."
    }
    $PbfName = $PbfFiles[0].Name
} else {
    $PbfName = Split-Path $MapFile -Leaf
    $PbfPath = Join-Path $DataDir $PbfName
    if (-not (Test-Path $PbfPath)) {
        throw "File not found: $PbfPath"
    }
}

$BaseName = $PbfName -replace '\.osm\.pbf$', ''

function Invoke-OsrmDocker {
    param([string[]]$ArgsList)
    & docker run --rm -v "${DataDir}:/data" $Image @ArgsList
    if ($LASTEXITCODE -ne 0) {
        throw "Docker command failed with exit code $LASTEXITCODE"
    }
}

# Check that Docker Desktop is running
& docker info --format "{{.ServerVersion}}" 2>$null | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "Docker is not running. Start Docker Desktop first."
}

Write-Host "Using map: $PbfName" -ForegroundColor Yellow

if (-not $SkipBuild) {
    $TotalSteps = if ($Algorithm -eq "mld") { 3 } else { 2 }

    Write-Host "[1/$TotalSteps] Running osrm-extract (profile: $Profile)..." -ForegroundColor Cyan
    Invoke-OsrmDocker @("osrm-extract", "-p", "/opt/$Profile.lua", "/data/$PbfName")

    if ($Algorithm -eq "mld") {
        Write-Host "[2/3] Running osrm-partition..." -ForegroundColor Cyan
        Invoke-OsrmDocker @("osrm-partition", "/data/$BaseName.osrm")

        Write-Host "[3/3] Running osrm-customize..." -ForegroundColor Cyan
        Invoke-OsrmDocker @("osrm-customize", "/data/$BaseName.osrm")
    } else {
        Write-Host "[2/2] Running osrm-contract (CH)..." -ForegroundColor Cyan
        Invoke-OsrmDocker @("osrm-contract", "/data/$BaseName.osrm")
    }
}

Write-Host "Starting osrm-routed on http://127.0.0.1:$Port (Ctrl+C to stop)..." -ForegroundColor Green
& docker run --rm -it -p "${Port}:5000" -v "${DataDir}:/data" $Image `
    osrm-routed --algorithm $Algorithm "/data/$BaseName.osrm"