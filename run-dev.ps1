$ErrorActionPreference = 'Stop'
$env:PATH = "C:\Program Files\dotnet;" + $env:PATH
& "C:\Program Files\dotnet\dotnet.exe" run --project (Join-Path $PSScriptRoot 'CodexSkinStudio.csproj') -c Debug -p:Platform=x64 -r win-x64 --no-restore
