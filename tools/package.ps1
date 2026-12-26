$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
dotnet build Tests -c Release -m:1
if ($LASTEXITCODE) { throw 'Build failed' }
dotnet Tests/bin/Release/net10.0-windows/Tests.dll
if ($LASTEXITCODE) { throw 'Plugin tests failed' }
New-Item -ItemType Directory -Force -Path dist | Out-Null
function New-PluginPackage([string]$Name, [string]$Target) {
    $folder = "plugins/$Name/bin/Release/$Target"
    Compress-Archive -LiteralPath "$folder/$Name.dll","$folder/plugin.json" -DestinationPath "dist/PisaDeck.Plugin.$Name.zip" -Force
}
New-PluginPackage CeaselessCost net10.0
New-PluginPackage Zephrys net10.0-windows
