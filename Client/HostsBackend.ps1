$ErrorActionPreference='Stop'
$script:ServerIP='127.0.0.1'
$script:PesDomains=@('pes18-pc-gate.cs.konami.net','pes18-pc-stun.cs.konami.net','ntl.service.konami.net','ntljp.service.konami.net','ntleu.service.konami.net','ntlus.service.konami.net','info.service.konami.net','pes18-trial.cs.konami.net')
$script:SystemHosts=Join-Path ([Environment]::SystemDirectory) 'drivers\etc\hosts'
$script:BackupRoot=Join-Path (Split-Path -Parent $script:SystemHosts) 'R18Connect-backups'
function Test-ConnectorAdmin {
    $principal=New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}
function Get-BytesHash([byte[]]$Bytes) {
    $hash = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($hash.ComputeHash($Bytes)).Replace('-', '').ToLowerInvariant() }
    finally { $hash.Dispose() }
}
function Read-HostsDocument([byte[]]$Bytes) {
    $offset = 0; [byte[]]$bom = @(); $encoding = $null
    if ($Bytes.Length -ge 4 -and (
        ($Bytes[0] -eq 255 -and $Bytes[1] -eq 254 -and $Bytes[2] -eq 0 -and $Bytes[3] -eq 0) -or
        ($Bytes[0] -eq 0 -and $Bytes[1] -eq 0 -and $Bytes[2] -eq 254 -and $Bytes[3] -eq 255))) {
        throw 'UTF-32 HOSTS files are not supported. The file was not changed.'
    }
    if ($Bytes.Length -ge 3 -and $Bytes[0] -eq 239 -and $Bytes[1] -eq 187 -and $Bytes[2] -eq 191) {
        $encoding = New-Object Text.UTF8Encoding($false, $true); $offset = 3; $bom = @(239,187,191)
    } elseif ($Bytes.Length -ge 2 -and $Bytes[0] -eq 255 -and $Bytes[1] -eq 254) {
        $encoding = [Text.Encoding]::Unicode; $offset = 2; $bom = @(255,254)
    } elseif ($Bytes.Length -ge 2 -and $Bytes[0] -eq 254 -and $Bytes[1] -eq 255) {
        $encoding = [Text.Encoding]::BigEndianUnicode; $offset = 2; $bom = @(254,255)
    } else {
        $encoding = New-Object Text.UTF8Encoding($false, $true)
        try { $null = $encoding.GetString($Bytes) } catch { $encoding = [Text.Encoding]::Default }
    }
    $text = $encoding.GetString($Bytes, $offset, $Bytes.Length-$offset)
    if ($text.IndexOf([char]0) -ge 0) {
        throw 'HOSTS contains NUL characters or an unsupported encoding. The file was not changed.'
    }
    $newline = [regex]::Match($text, '\r\n|\n|\r').Value
    if (-not $newline) { $newline = "`r`n" }
    return [pscustomobject]@{ Text=$text; Encoding=$encoding; BOM=$bom; Newline=$newline }
}
function Convert-DocumentBytes($Document, [string]$Text) {
    [byte[]]$encoded = $Document.Encoding.GetBytes($Text)
    [byte[]]$result = @($Document.BOM) + @($encoded)
    return ,$result
}
function Get-HostsPatchPlan([byte[]]$Bytes, [string]$IP=$script:ServerIP) {
    $address = $null
    if (-not [Net.IPAddress]::TryParse($IP, [ref]$address) -or
        $address.AddressFamily -ne [Net.Sockets.AddressFamily]::InterNetwork) { throw 'Invalid IPv4.' }
    $document = Read-HostsDocument $Bytes
    if ((Get-BytesHash (Convert-DocumentBytes $document $document.Text)) -ne (Get-BytesHash $Bytes)) {
        throw 'The HOSTS encoding cannot be preserved without data loss. The file was not changed.'
    }
    $wanted = @{}; $seen = @{}; $occurrences = @{}; $addresses = @{}
    foreach ($domain in $script:PesDomains) { $wanted[$domain]=$true; $occurrences[$domain]=0; $addresses[$domain]=@() }
    $output = New-Object Text.StringBuilder
    $duplicates = 0
    foreach ($line in [regex]::Matches($document.Text, '(?<body>[^\r\n]*)(?<end>\r\n|\n|\r|$)')) {
        if ($line.Length -eq 0) { continue }
        $body=$line.Groups['body'].Value; $ending=$line.Groups['end'].Value
        $comment=''; $content=$body; $hash=$body.IndexOf('#')
        if ($hash -ge 0) { $comment=$body.Substring($hash); $content=$body.Substring(0,$hash) }
        $parts=@($content.Trim() -split '\s+' | Where-Object { $_ })
        $parsed=$null
        if ($parts.Count -lt 2 -or -not [Net.IPAddress]::TryParse($parts[0],[ref]$parsed)) {
            $null=$output.Append($line.Value); continue
        }
        $fresh=New-Object 'Collections.Generic.List[string]'
        $other=New-Object 'Collections.Generic.List[string]'
        $managed=0
        for ($i=1; $i -lt $parts.Count; $i++) {
            $key=$parts[$i].TrimEnd('.').ToLowerInvariant()
            if ($wanted.ContainsKey($key)) {
                $managed++; $occurrences[$key]++; $addresses[$key]+= $parts[0]
                if (-not $seen.ContainsKey($key)) { $seen[$key]=$true; $fresh.Add($parts[$i]) }
                else { $duplicates++ }
            } else { $other.Add($parts[$i]) }
        }
        if ($managed -eq 0) { $null=$output.Append($line.Value); continue }
        if ($other.Count -eq 0 -and $fresh.Count -eq $managed) {
            # Replace just the address, preserving whitespace, aliases and comments.
            $prefix=[regex]::Match($body,'^\s*').Value
            $oldToken=[regex]::Match($body,'^\s*(\S+)')
            $replacement=$prefix+$IP+$body.Substring($oldToken.Length)
            $null=$output.Append($replacement+$ending)
        } else {
            $rebuilt=New-Object 'Collections.Generic.List[string]'
            if ($other.Count -gt 0) {
                $keep=$parts[0]+"`t"+($other -join ' ')
                if ($comment) { $keep+=' '+$comment }
                $rebuilt.Add($keep)
            }
            if ($fresh.Count -gt 0) {
                $keep=$IP+"`t"+($fresh -join ' ')
                if ($comment -and $other.Count -eq 0) { $keep+=' '+$comment }
                $rebuilt.Add($keep)
            }
            if ($rebuilt.Count -eq 0 -and $comment) { $rebuilt.Add($comment) }
            if ($rebuilt.Count -gt 0) { $null=$output.Append(($rebuilt -join $document.Newline)+$ending) }
        }
    }
    $missing=@($script:PesDomains | Where-Object { -not $seen.ContainsKey($_) })
    if ($missing.Count -gt 0) {
        if ($output.Length -gt 0 -and $output.ToString() -notmatch '[\r\n]$') { $null=$output.Append($document.Newline) }
        if ($document.Text -notmatch '(?m)^# Revived PES2018 HOSTS CONNECTOR\s*$') {
            $null=$output.Append('# Revived PES2018 HOSTS CONNECTOR'+$document.Newline)
        }
        foreach ($domain in $missing) { $null=$output.Append($IP+"`t"+$domain+$document.Newline) }
    }
    $rows=@(); $correct=0
    foreach ($domain in $script:PesDomains) {
        $ok=($occurrences[$domain] -eq 1 -and $addresses[$domain][0] -eq $IP)
        if ($ok) { $correct++ }
        $current=if ($occurrences[$domain]) { $addresses[$domain] -join ', ' } else { 'No entry' }
        $rows += [pscustomobject]@{ Domain=$domain; Current=$current; Correct=$ok }
    }
    $newText=$output.ToString(); [byte[]]$newBytes=Convert-DocumentBytes $document $newText
    return [pscustomobject]@{ Changed=($newText -cne $document.Text); BeforeHash=(Get-BytesHash $Bytes)
        AfterHash=(Get-BytesHash $newBytes); Bytes=$newBytes; Text=$newText; Correct=$correct
        Total=$script:PesDomains.Count; Missing=$missing.Count; Duplicates=$duplicates; Rows=$rows }
}
function Read-LockedBytes($Stream) {
    $Stream.Position=0; $memory=New-Object IO.MemoryStream
    try { $Stream.CopyTo($memory); return ,$memory.ToArray() } finally { $memory.Dispose() }
}
function Write-StreamBytes($Stream, [byte[]]$Bytes) {
    $Stream.Position=0; $Stream.Write($Bytes,0,$Bytes.Length); $Stream.SetLength($Bytes.Length); $Stream.Flush($true)
}
function Remove-OldHostsBackups([string]$Path,[string]$BackupDirectory) {
    # Cleanup is deliberately outside the HOSTS transaction.
    try {
        $link=[IO.FileAttributes]::ReparsePoint
        $last=Join-Path $BackupDirectory 'LastChange.json'
        if (([IO.File]::GetAttributes($BackupDirectory) -band $link) -or ([IO.File]::GetAttributes($last) -band $link)) { return }
        $current=[IO.File]::ReadAllText($last) | ConvertFrom-Json
        $target=[IO.Path]::GetFullPath($Path)
        if ($current.Target -ine $target) { return }
        $pairs=@(foreach ($file in Get-ChildItem -LiteralPath $BackupDirectory -File -Filter 'hosts_*.bak') {
            if ($file.Name -cnotmatch '^hosts_[0-9]{8}T[0-9]{9}Z_[a-f0-9]{8}\.bak$' -or ($file.Attributes -band $link)) { continue }
            $sidecar=$file.FullName+'.json'
            if (![IO.File]::Exists($sidecar) -or ([IO.File]::GetAttributes($sidecar) -band $link)) { continue }
            try {
                $info=[IO.File]::ReadAllText($sidecar) | ConvertFrom-Json
                if ($info.Game -cne 'PES2018' -or $info.Version -ne '2.1.0' -or $info.Target -ine $target -or
                    $info.BackupFile -cne $file.Name -or $info.AfterHash -notmatch '^[a-f0-9]{64}$' -or
                    !$info.CreatedUtc -or (Get-BytesHash ([IO.File]::ReadAllBytes($file.FullName))) -ne $info.BeforeHash) { continue }
                [pscustomobject]@{Name=$file.Name;File=$file.FullName;Created=([datetime]$info.CreatedUtc).ToUniversalTime()}
            } catch { continue }
        })
        if ($pairs.Count -le 5 -or $pairs.Name -notcontains $current.BackupFile) { return }
        $ordered=@($pairs | Sort-Object Created,Name)
        $keep=@($ordered[0].Name,$current.BackupFile | Select-Object -Unique)
        foreach ($pair in ($ordered | Sort-Object Created,Name -Descending)) {
            if ($keep -contains $pair.Name) { continue }
            if ($keep.Count -lt 5) { $keep+=$pair.Name; continue }
            # Check both files before deleting either half of a locked pair.
            $handles=@()
            try {
                $paths=@($pair.File,($pair.File+'.json'))
                foreach ($part in $paths) {
                    if ([IO.File]::GetAttributes($part) -band ($link -bor [IO.FileAttributes]::ReadOnly)) { throw 'Protected backup' }
                    $handles+=[IO.File]::Open($part,'Open','Read','Delete')
                }
                foreach ($part in $paths) { [IO.File]::Delete($part) }
            } catch { continue }
            finally { foreach ($handle in $handles) { $handle.Dispose() } }
        }
    } catch { return }
}
function Invoke-HostsUpdate([string]$Path=$script:SystemHosts, [string]$BackupDirectory=$script:BackupRoot) {
    if ([IO.Path]::GetFullPath($Path) -ieq $script:SystemHosts -and -not (Test-ConnectorAdmin)) {
        throw 'Administrator access is required to update HOSTS.'
    }
    $stream=[IO.File]::Open($Path,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::Read)
    try {
        [byte[]]$before=Read-LockedBytes $stream; $plan=Get-HostsPatchPlan $before
        if (-not $plan.Changed) { return [pscustomobject]@{Changed=$false; Plan=$plan; Backup=$null} }
        $null=[IO.Directory]::CreateDirectory($BackupDirectory)
        $name='hosts_'+[DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ')+'_'+[guid]::NewGuid().ToString('N').Substring(0,8)+'.bak'
        $backup=Join-Path $BackupDirectory $name
        [IO.File]::WriteAllBytes($backup,$before)
        if ((Get-BytesHash ([IO.File]::ReadAllBytes($backup))) -ne $plan.BeforeHash) { throw 'Backup verification failed. No changes were made.' }
        # Metadata is saved before writing the protected file. In-place writes
        # retain ACL/attributes; the write lock excludes concurrent writers.
        $receipt=[ordered]@{Version='2.1.0';Game='PES2018';Target=[IO.Path]::GetFullPath($Path);ServerIP=$script:ServerIP
            BackupFile=$name;BeforeHash=$plan.BeforeHash;AfterHash=$plan.AfterHash
            CreatedUtc=[DateTime]::UtcNow.ToString('o');Restored=$false}
        $json=$receipt | ConvertTo-Json
        [IO.File]::WriteAllText($backup+'.json',$json,(New-Object Text.UTF8Encoding($false)))
        try {
            Write-StreamBytes $stream $plan.Bytes
            if ((Get-BytesHash (Read-LockedBytes $stream)) -ne $plan.AfterHash) { throw 'Verification after saving failed.' }
            [IO.File]::WriteAllText((Join-Path $BackupDirectory 'LastChange.json'),$json,(New-Object Text.UTF8Encoding($false)))
        } catch {
            $failure=$_; Write-StreamBytes $stream $before; throw $failure
        }
        Remove-OldHostsBackups $Path $BackupDirectory
        return [pscustomobject]@{Changed=$true;Plan=$plan;Backup=$backup}
    } finally { $stream.Dispose() }
}
function Invoke-HostsRestore([string]$Path=$script:SystemHosts,[string]$BackupDirectory=$script:BackupRoot) {
    if ([IO.Path]::GetFullPath($Path) -ieq $script:SystemHosts -and -not (Test-ConnectorAdmin)) { throw 'Administrator access is required.' }
    $last=Join-Path $BackupDirectory 'LastChange.json'
    if (-not [IO.File]::Exists($last)) { throw 'There is no saved change from this tool.' }
    $info=[IO.File]::ReadAllText($last) | ConvertFrom-Json
    if ($info.Restored) { throw 'The latest change has already been restored.' }
    if ($info.Target -ine [IO.Path]::GetFullPath($Path)) { throw 'The backup belongs to a different HOSTS file.' }
    if ($info.BackupFile -notmatch '^hosts_[0-9TZ]+_[a-f0-9]{8}\.bak$') { throw 'Invalid backup record.' }
    $backup=Join-Path $BackupDirectory $info.BackupFile
    [byte[]]$original=[IO.File]::ReadAllBytes($backup)
    if ((Get-BytesHash $original) -ne $info.BeforeHash) { throw 'The backup has been modified. Restore was cancelled.' }
    $stream=[IO.File]::Open($Path,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::Read)
    try {
        [byte[]]$current=Read-LockedBytes $stream
        if ((Get-BytesHash $current) -ne $info.AfterHash) {
            throw 'HOSTS has been edited since connecting. Restore was cancelled to preserve the newer entries.'
        }
        try {
            Write-StreamBytes $stream $original
            if ((Get-BytesHash (Read-LockedBytes $stream)) -ne $info.BeforeHash) { throw 'Verification after restore failed.' }
        } catch { $failure=$_;Write-StreamBytes $stream $current;throw $failure }
        $info.Restored=$true
        [IO.File]::WriteAllText($last,($info | ConvertTo-Json),(New-Object Text.UTF8Encoding($false)))
        Remove-OldHostsBackups $Path $BackupDirectory
        return [pscustomobject]@{Restored=$true;Backup=$backup}
    } finally { $stream.Dispose() }
}
