# Builds the release dll (no self-test) and makes the Thunderstore / Gale zip in dist\.
# Run from anywhere: powershell -File "tools\package.ps1"
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$manifest = Get-Content "$root\manifest.json" -Raw | ConvertFrom-Json
$name = "$($manifest.name)-$($manifest.version_number)"

dotnet build "$root\src\LanternKeeper" -c Release -p:AutoTest=false
if ($LASTEXITCODE -ne 0) { throw "build failed" }

$stage = "$root\dist\$name"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item "$root\src\LanternKeeper\bin\Release\LanternKeeper.dll", "$root\manifest.json", "$root\icon.png", "$root\README.md", "$root\CHANGELOG.md" $stage
$zip = "$root\dist\$name.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path "$stage\*" -DestinationPath $zip
Remove-Item $stage -Recurse -Force
Write-Host "Package: $zip"
