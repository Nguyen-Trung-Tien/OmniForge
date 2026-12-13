# Checks key parity between vi-VN and en-US Resources.resw
param(
    [string]$ViResw = "src/OmniForge.App/Strings/vi-VN/Resources.resw",
    [string]$EnResw = "src/OmniForge.App/Strings/en-US/Resources.resw"
)
if (-not (Test-Path $ViResw) -or -not (Test-Path $EnResw)) {
    Write-Host "[WARN] .resw files not yet created (expected in Phase 2)." -ForegroundColor Yellow
    exit 0
}
[xml]$vi = Get-Content $ViResw
[xml]$en = Get-Content $EnResw
$viKeys = $vi.root.data.name
$enKeys = $en.root.data.name
$diff = Compare-Object $viKeys $enKeys
if ($diff) { $diff | Format-Table; exit 1 }
Write-Host "[PASSED] i18n .resw parity verified ($($viKeys.Count) keys)." -ForegroundColor Green
