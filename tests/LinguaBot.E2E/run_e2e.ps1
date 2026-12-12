param(
    [string]$Filter = "",
    [switch]$BuildApp = $false
)

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$appProject = Join-Path $repoRoot "WebApplication1\WebApplication1\WebApplication1.csproj"
$appDll = Join-Path $repoRoot "WebApplication1\WebApplication1\bin\Debug\net8.0\WebApplication1.dll"
$testProject = Join-Path $PSScriptRoot "LinguaBot.E2E.csproj"
$storePath = Join-Path $repoRoot "WebApplication1\WebApplication1\App_Data\linguabot_store.json"

function Get-StoreHash {
    param([string]$Path)
    if (Test-Path $Path) {
        return (Get-FileHash -Path $Path -Algorithm SHA256).Hash
    }
    return "MISSING"
}

$hashBefore = Get-StoreHash -Path $storePath
Write-Host "[E2E] Store SHA-256 before: $hashBefore"

try {
    if ($BuildApp -or -not (Test-Path $appDll)) {
        Write-Host "[E2E] Building WebApplication1..."
        dotnet build $appProject -c Debug --nologo
        if ($LASTEXITCODE -ne 0) {
            throw "WebApplication1 build failed with exit code $LASTEXITCODE"
        }
    }

    $assetsFile = Join-Path $PSScriptRoot "obj\project.assets.json"
    if (-not (Test-Path $assetsFile)) {
        $localCache = Join-Path $env:USERPROFILE ".nuget\packages"
        Write-Host "[E2E] Restoring LinguaBot.E2E from local cache ($localCache)..."
        dotnet restore $testProject --source $localCache --nologo
        if ($LASTEXITCODE -ne 0) {
            throw "LinguaBot.E2E restore failed with exit code $LASTEXITCODE"
        }
    }

    Write-Host "[E2E] Building LinguaBot.E2E..."
    dotnet build $testProject -c Debug --no-restore --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "LinguaBot.E2E build failed with exit code $LASTEXITCODE"
    }

    $testArgs = @("test", $testProject, "-c", "Debug", "--no-build", "--nologo")
    if (-not [string]::IsNullOrWhiteSpace($Filter)) {
        $testArgs += @("--filter", $Filter)
    }

    Write-Host "[E2E] Running: dotnet $($testArgs -join ' ')"
    & dotnet @testArgs
    $testExitCode = $LASTEXITCODE
}
finally {
    $hashAfter = Get-StoreHash -Path $storePath
    Write-Host "[E2E] Store SHA-256 after:  $hashAfter"
    if ($hashBefore -ne $hashAfter) {
        Write-Error "[E2E] INTEGRITY VIOLATION: App_Data/linguabot_store.json was modified! Before=$hashBefore After=$hashAfter"
        exit 99
    }
    Write-Host "[E2E] Store integrity verified (SHA-256 identical)."
}

exit $testExitCode
