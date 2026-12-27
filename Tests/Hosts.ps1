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

$history=@($result.Backup)
$foreign=Join-Path $vault 'hosts_20000101T010101000Z_abcdef12.bak'
[IO.File]::WriteAllText($foreign,'not a launcher backup')
[IO.File]::WriteAllText($foreign+'.json','{}')
foreach($i in 1..4){
    $history+=(Invoke-HostsUpdate $fixture $vault).Backup
    $null=Invoke-HostsRestore $fixture $vault
}
$locked=[IO.File]::Open($history[1],'Open','Read','Read')
try {
    $history+=(Invoke-HostsUpdate $fixture $vault).Backup
    if(!$history[-1] -or ![IO.File]::Exists($history[1]+'.json')){throw 'Locked pair broke update'}
} finally { $locked.Dispose() }
[IO.File]::AppendAllText($fixture,'# manual')
try {Invoke-HostsRestore $fixture $vault;throw 'Expected restore rejection'} catch {if($_.Exception.Message -notlike '*edited since connecting*'){throw}}
if(![IO.File]::Exists($history[1])){throw 'Pruned after failed restore'}
[IO.File]::WriteAllBytes($fixture,$new)
$null=Invoke-HostsRestore $fixture $vault
foreach($i in 1..3){
    $history+=(Invoke-HostsUpdate $fixture $vault).Backup
    $null=Invoke-HostsRestore $fixture $vault
}
foreach($i in 0..($history.Count-1)){
    $keep=$i -eq 0 -or $i -ge $history.Count-4
    if([IO.File]::Exists($history[$i]) -ne $keep -or [IO.File]::Exists($history[$i]+'.json') -ne $keep){throw "HOSTS retention failed at $i"}
}
if(![IO.File]::Exists($foreign) -or ![IO.File]::Exists($foreign+'.json')){throw 'Foreign files removed'}
if((Get-BytesHash ([IO.File]::ReadAllBytes($history[0]))) -ne (Get-BytesHash $old)){throw 'Original lost'}
# Exercise a LastChange pointer older than the normal retention window.
$last=Join-Path $vault 'LastChange.json'
$pinned=$history[-4]
$locked=[IO.File]::Open($pinned+'.json','Open','Read','Read')
try { $null=Invoke-HostsUpdate $fixture $vault } finally { $locked.Dispose() }
if(![IO.File]::Exists($pinned)){throw 'Deleted backup while its JSON was locked'}
[IO.File]::Copy($pinned+'.json',$last,$true)
$null=Invoke-HostsRestore $fixture $vault
if(![IO.File]::Exists($pinned) -or ![IO.File]::Exists($pinned+'.json')){throw 'LastChange pair removed'}
Write-Output 'HOSTS retention passed: original, LastChange, latest pairs, locked files, failed restore and unrelated files'
