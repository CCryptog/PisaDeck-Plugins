$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
dotnet build Tests -c Release -m:1
if ($LASTEXITCODE) { throw 'Build failed' }
dotnet Tests/bin/Release/net10.0/Tests.dll
if ($LASTEXITCODE) { throw 'Plugin tests failed' }
New-Item -ItemType Directory -Force -Path dist | Out-Null
$folder = 'plugins/CardHighlight/bin/Release/net10.0'
Compress-Archive -LiteralPath "$folder/CardHighlight.dll","$folder/plugin.json" -DestinationPath 'dist/PisaDeck.Plugin.CardHighlight.zip' -Force
