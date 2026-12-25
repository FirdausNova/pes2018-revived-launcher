# End-to-end updater test with a throwaway signing identity. No real profile or game.
$ErrorActionPreference='Stop'
$compiler=(Get-ChildItem 'C:\Program Files*\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe'|Select-Object -Last 1).FullName
$root=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ('RevivedUpgrade-'+[guid]::NewGuid().ToString('N')))
$client=Join-Path (Split-Path -Parent $PSScriptRoot) Client
Push-Location $root.FullName
$rsa=[Security.Cryptography.RSA]::Create(3072)
try{
 $rsa.ToXmlString($false) | Set-Content Publisher.xml -NoNewline -Encoding utf8
 Copy-Item (Join-Path $client 'ReleaseUpdate.cs') .
 Copy-Item (Join-Path $client 'Network.cs') .
 Copy-Item (Join-Path $client 'WebApi.cs') .
 Copy-Item (Join-Path $client 'HostsBackend.ps1') .
 @'
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
[assembly:AssemblyVersion("1.3.0.0")]
[assembly:AssemblyFileVersion("1.3.0.0")]
namespace Revived {
static class PatchManager { public static void Atomic(string f,byte[] b)=>File.WriteAllBytes(f,b); }
static class Program {
 internal static JavaScriptSerializer Json=>new JavaScriptSerializer();
 internal static string Read(string key)=>File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,key));
 static int Main(string[] args){
    if(args.Length==2&&args[0]=="--updated"){
        ReleaseUpdate.Arrival=Guid.Parse(args[1]);
        ReleaseUpdate.Ready();Thread.Sleep(2500);return 0;
    }
    if(args.Length==3)return ReleaseUpdate.Apply(args);
    try{
        ReleaseUpdate.Prepare(Json.Deserialize<ReleaseInfo>(File.ReadAllText("plan.json")),new Progress<long>(),CancellationToken.None).GetAwaiter().GetResult();
        return 0;
    }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
}
'@ | Set-Content Harness.cs
 $opts=@('/nologo','/target:exe','/platform:x64','/langversion:latest','/reference:System.Web.Extensions.dll,System.Windows.Forms.dll,System.Net.Http.dll','/out:Revived.Connect.exe')
 & $compiler @opts *.cs
 if($LASTEXITCODE){throw 'Harness build failed'}
 $binary=Join-Path $root.FullName Revived.Connect.exe
 $old=(Get-FileHash $binary).Hash
 Copy-Item $binary 'start.bin'
 (Get-Content Harness.cs -Raw).Replace('1.3.0.0','1.3.1.0')|Set-Content Harness.cs
 & $compiler @opts *.cs
 if($LASTEXITCODE){throw 'Fixture build failed'}
 Copy-Item $binary release.bin
 $new=(Get-FileHash $binary).Hash
 Copy-Item start.bin $binary -Force
 $data=[IO.File]::ReadAllBytes((Join-Path $root.FullName 'release.bin'))
 $signature=$rsa.SignData($data,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
 $port=Get-Random -Minimum 25500 -Maximum 49500
 @{minimum_version='1.3.0';latest_version='1.3.1';download_url="http://127.0.0.1:$port/version";size=$data.Length;sha256=$new;signature=[Convert]::ToBase64String($signature)}|ConvertTo-Json|Set-Content plan.json
 "require('node:http').createServer((q,r)=>r.end(require('node:fs').readFileSync('release.bin'))).listen($port,'127.0.0.1')"|Set-Content test.cjs
 $fixture=Start-Process -FilePath node -ArgumentList test.cjs -WorkingDirectory $root.FullName -WindowStyle Hidden -PassThru
 Start-Sleep -Milliseconds 500
 if($fixture.HasExited){throw 'Fixture unavailable'}
 & $binary
 if($LASTEXITCODE){throw 'Updater stage failed'}
 Start-Sleep -Seconds 5
 $backup=Get-ChildItem -Filter 'Revived.Update-*.bak'|Select-Object -First 1
 if(!$backup -or (Get-FileHash -LiteralPath $backup.FullName).Hash -ne $old -or (Get-FileHash $binary).Hash -ne $new){throw 'EXE exchange failed'}
 Write-Output 'Passed: signed loopback release, real helper process, binary swap, launch acknowledgement and backup'
}finally{
 if($fixture -and !$fixture.HasExited){Stop-Process -Id $fixture.Id}
 $rsa.Dispose();Pop-Location
}
