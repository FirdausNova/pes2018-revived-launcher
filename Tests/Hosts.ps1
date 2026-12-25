param([string]$Work)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\Client\HostsBackend.ps1"
$fixture=Join-Path $Work "hosts.sample"
$vault=Join-Path $Work "backups"
[IO.File]::WriteAllText($fixture,"127.0.0.1 localhost"+[Environment]::NewLine+"192.0.2.3 pes18-pc-gate.cs.konami.net example.test # keep"+[Environment]::NewLine)
$old=[IO.File]::ReadAllBytes($fixture)
$result=Invoke-HostsUpdate $fixture $vault
$new=[IO.File]::ReadAllBytes($fixture)
$plan=Get-HostsPatchPlan $new
if(!$result.Changed -or $plan.Correct -ne 8 -or $plan.Total -ne 8 -or $plan.Text -notlike '*example.test # keep*'){throw 'Invalid change'}
if((Invoke-HostsUpdate $fixture $vault).Changed){throw 'Second connect should be a no-op'}
[IO.File]::AppendAllText($fixture,'# manual')
try{Invoke-HostsRestore $fixture $vault;throw 'Conflict not detected'}catch{if($_.Exception.Message -notlike '*edited since connecting*'){throw}}
[IO.File]::WriteAllBytes($fixture,$new)
$null=Invoke-HostsRestore $fixture $vault
if((Get-BytesHash $old) -ne (Get-BytesHash ([IO.File]::ReadAllBytes($fixture)))){throw 'Restore failed'}
Write-Output 'HOSTS fixture passed: 8 domains, preserve, repeat, conflict, restore'
