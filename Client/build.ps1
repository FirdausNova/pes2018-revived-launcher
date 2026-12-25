param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $compiler=(Get-ChildItem 'C:\Program Files*\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe' | Select-Object -Last 1).FullName
 if (!$compiler) {throw 'Install Visual Studio Build Tools with Roslyn.'}
 $dest=Join-Path (Split-Path -Parent $PSScriptRoot) 'Release\1.3.0'
 New-Item -ItemType Directory -Force $dest | Out-Null
 $resources=Get-ChildItem Assets\*,UI\*,SDK\*.dll,Publisher.xml,Revived.json,HostsBackend.ps1,Credits.txt -File | ForEach-Object {"/resource:$($_.FullName),$($_.Name)"}
 $common=@('/nologo','/platform:x64','/langversion:latest','/codepage:65001','/optimize+','/deterministic','/reference:SDK\Microsoft.Web.WebView2.Core.dll,SDK\Microsoft.Web.WebView2.WinForms.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Net.Http.dll')
 & $compiler @common @resources /target:winexe /win32icon:Assets\app.ico "/out:$dest\Revived.Connect.exe" *.cs
 if ($LASTEXITCODE) {throw 'Build failed'}
 Copy-Item Credits.txt $dest -Force
 if (!(Test-Path "$dest\Revived.json")){Copy-Item Revived.json $dest}
 if ($Test) {
   $work=Join-Path $env:TEMP ('R18Tests-'+[guid]::NewGuid().ToString('N'))
   New-Item -ItemType Directory $work | Out-Null
   & $compiler @common @resources /target:exe /define:TEST /main:Revived.Suite "/out:$work\Suite.exe" *.cs ..\Tests\Suite.cs ..\Tests\V13.cs
   if ($LASTEXITCODE) {throw 'Test compilation failed'}
   & "$work\Suite.exe"
   if ($LASTEXITCODE) {throw 'Tests failed'}
   & ..\Tests\Hosts.ps1 -Work $work
 }
} finally {Pop-Location}
