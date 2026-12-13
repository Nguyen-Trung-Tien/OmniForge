<#
.SYNOPSIS
    Single-command verification pipeline for AI Agents and CI/CD.
.DESCRIPTION
    Executes static architectural checks, builds the entire solution with WarningsAsErrors,
    audits vulnerable NuGet packages, and runs all Unit, Integration, and Architecture Governance tests.
#>
$ErrorActionPreference = "Stop"
$solutionRoot = Resolve-Path "$PSScriptRoot\..\.."

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "   OmniForge Production & Agentic Verification Pipeline   " -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

# Step 1: Static Architecture Scan
Write-Host "`n>>> Step 1: Running Static Architecture Guardrails..." -ForegroundColor Yellow
& "$PSScriptRoot\check-architecture.ps1"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# Step 2: Build Solution (x64 Debug)
Write-Host "`n>>> Step 2: Building Solution (TreatWarningsAsErrors=true)..." -ForegroundColor Yellow
dotnet build "$solutionRoot\OmniForge.sln" -c Debug -p:Platform=x64 -p:NuGetAudit=true --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "[FAILED] Solution build failed." -ForegroundColor Red
    exit $LASTEXITCODE
}

# Step 3: Dependency Vulnerability Audit
Write-Host "`n>>> Step 3: Checking Transitive NuGet Package Vulnerabilities..." -ForegroundColor Yellow
$vulnOutput = dotnet list "$solutionRoot\OmniForge.sln" package --vulnerable --include-transitive 2>&1 | Out-String
Write-Host $vulnOutput
if ($vulnOutput -match "(?i)has the following vulnerable packages|Critical|High|Moderate") {
    Write-Host "[FAILED] Vulnerable NuGet packages detected!" -ForegroundColor Red
    exit 1
}
if ($LASTEXITCODE -ne 0) {
    if ($vulnOutput -match "NU1301|NU1900|Unable to load the service index") {
        Write-Host "[WARN] Offline/sandboxed NuGet feed unreachable (NU1301/NU1900); skipping online advisory fetch." -ForegroundColor Yellow
    } else {
        Write-Host "[FAILED] Vulnerability audit command failed." -ForegroundColor Red
        exit $LASTEXITCODE
    }
}

# Step 4: i18n .resw Parity & ErrorCodes Coverage Check
Write-Host "`n>>> Step 4: Running i18n:check Parity Gate..." -ForegroundColor Yellow
& "$solutionRoot\.agents\skills\i18n-sync\scripts\check_i18n_parity.ps1" `
    -ViResw "$solutionRoot\src\OmniForge.App\Strings\vi-VN\Resources.resw" `
    -EnResw "$solutionRoot\src\OmniForge.App\Strings\en-US\Resources.resw" `
    -ErrorCodesPath "$solutionRoot\src\OmniForge.Core\Common\ErrorCodes.cs"
if ($LASTEXITCODE -ne 0) {
    Write-Host "[FAILED] i18n:check parity gate failed." -ForegroundColor Red
    exit $LASTEXITCODE
}

# Step 5: Run Automated Test Suite (Unit + Integration + NetArchTest + App ViewModel Tests)
Write-Host "`n>>> Step 5: Running xUnit & NetArchTest Verification Suite..." -ForegroundColor Yellow
dotnet test "$solutionRoot\tests\OmniForge.Tests\OmniForge.Tests.csproj" -c Debug --no-build --nologo --verbosity normal
if ($LASTEXITCODE -ne 0) {
    Write-Host "[FAILED] OmniForge.Tests suite failed." -ForegroundColor Red
    exit $LASTEXITCODE
}

dotnet test "$solutionRoot\tests\OmniForge.App.Tests\OmniForge.App.Tests.csproj" -c Debug -p:Platform=x64 --no-build --nologo --verbosity normal
if ($LASTEXITCODE -ne 0) {
    Write-Host "[FAILED] OmniForge.App.Tests suite failed." -ForegroundColor Red
    exit $LASTEXITCODE
}

Write-Host "`n==========================================================" -ForegroundColor Green
Write-Host "   ALL CHECKS PASSED: Build, Audit, Tests & Arch Rules OK " -ForegroundColor Green
Write-Host "==========================================================" -ForegroundColor Green
exit 0
