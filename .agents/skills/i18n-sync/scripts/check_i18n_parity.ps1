# Checks 100% key parity between vi-VN and en-US Resources.resw, ErrorCodes coverage, and Zero-Emoji policy
param(
    [string]$ViResw = "src/OmniForge.App/Strings/vi-VN/Resources.resw",
    [string]$EnResw = "src/OmniForge.App/Strings/en-US/Resources.resw",
    [string]$ErrorCodesPath = "src/OmniForge.Core/Common/ErrorCodes.cs"
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $ViResw) -or -not (Test-Path $EnResw)) {
    Write-Host "[FAILED] Missing .resw file(s): $ViResw or $EnResw" -ForegroundColor Red
    exit 1
}

[xml]$vi = Get-Content $ViResw -Encoding UTF8
[xml]$en = Get-Content $EnResw -Encoding UTF8

$viKeys = @($vi.root.data | ForEach-Object { $_.name })
$enKeys = @($en.root.data | ForEach-Object { $_.name })

$diff = Compare-Object $viKeys $enKeys
if ($diff) {
    Write-Host "[FAILED] Key mismatch between vi-VN and en-US Resources.resw:" -ForegroundColor Red
    $diff | Format-Table -AutoSize
    exit 1
}

# Verify 1-to-1 ErrorCodes coverage
if (Test-Path $ErrorCodesPath) {
    $ecContent = Get-Content $ErrorCodesPath -Raw
    $ecMatches = [regex]::Matches($ecContent, 'public const string (\w+)\s*=\s*"([^"]+)"')
    $missingErrors = @()
    foreach ($m in $ecMatches) {
        $expectedKey = "Error_$($m.Groups[2].Value)"
        if ($viKeys -notcontains $expectedKey) {
            $missingErrors += $expectedKey
        }
    }
    if ($missingErrors.Count -gt 0) {
        Write-Host "[FAILED] Missing ErrorCodes localization keys in .resw:" -ForegroundColor Red
        $missingErrors | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
        exit 1
    }
}

# Verify Zero-Emoji policy in .resw values
$emojiPattern = '[\uD800-\uDBFF][\uDC00-\uDFFF]'
$viEmojis = @($vi.root.data | Where-Object { $_.value -match $emojiPattern })
$enEmojis = @($en.root.data | Where-Object { $_.value -match $emojiPattern })
if ($viEmojis.Count -gt 0 -or $enEmojis.Count -gt 0) {
    Write-Host "[FAILED] Unicode emoji detected in .resw values (Zero Emoji Policy violated)!" -ForegroundColor Red
    exit 1
}

Write-Host "[PASSED] i18n .resw parity verified ($($viKeys.Count) keys, 100% ErrorCodes coverage, 0 emojis)." -ForegroundColor Green
exit 0
