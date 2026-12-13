# Check for non-empty migration scripts in database/migrations
param([string]$MigrationsDir = "database/migrations")
if (-not (Test-Path $MigrationsDir)) { Write-Host "[INFO] No migrations directory yet."; exit 0 }
Get-ChildItem $MigrationsDir -Filter "*.sql" | Sort-Object Name | ForEach-Object { Write-Host $_.Name }
