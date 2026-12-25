param([switch]$Test)
$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot 'Client\build.ps1') -Test:$Test
