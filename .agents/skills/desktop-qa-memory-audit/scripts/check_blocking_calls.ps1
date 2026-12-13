# Quick static check for blocking calls (.Result / .Wait) in src/
$hits = Select-String -Path "src/**/*.cs" -Pattern "\.Result\b|\.Wait\(" -ErrorAction SilentlyContinue
if ($hits) { $hits | Format-Table Path, LineNumber, Line; exit 1 }
Write-Host "[PASSED] No .Result or .Wait() calls found." -ForegroundColor Green
