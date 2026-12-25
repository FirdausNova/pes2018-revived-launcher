$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try{
 $folder=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ('R18UI-'+[guid]::NewGuid().ToString('N')))
 Copy-Item .\Release\1.3.0\Revived.Connect.exe $folder.FullName
 $cfg=Get-Content .\Client\Revived.json -Raw | ConvertFrom-Json
 $port=Get-Random -Minimum 22000 -Maximum 46000
 $cfg.httpPort=$port
 $cfg.webApi="http://127.0.0.1:$port/api/web/v1"
 $cfg.news="http://127.0.0.1:$port/api/web/v1/changelog"
 $cfg.launcherVersion="http://127.0.0.1:$port/api/web/v1/launcher"
 $cfg.community="http://127.0.0.1:$port/api/community/v1"
 $cfg.manifest="http://127.0.0.1:$port/dlc/patch_manifest.json"
 Copy-Item Docs -Destination $folder.FullName -Recurse
 $fixture=Join-Path $folder.FullName 'Docs\preview-server.cjs'
 (Get-Content $fixture -Raw).Replace('const port=',"routes.set('/dlc/patch_manifest.json','patch_manifest');const port=") | Set-Content $fixture
 $meta=Get-Content Docs/examples/patch_manifest.json -Raw | ConvertFrom-Json
 foreach($p in $meta.files){ $p.sha256='a'*64; $p.PSObject.Properties.Remove('url'); $p.PSObject.Properties.Remove('mirrors') }
 $meta | ConvertTo-Json -Depth 10 | Set-Content "$($folder.FullName)\Docs\examples\patch_manifest.json"
 $cfg | ConvertTo-Json | Set-Content (Join-Path $folder.FullName 'Revived.json')
 $server=Start-Process -FilePath node -ArgumentList @('"'+$fixture+'"',$port) -WindowStyle Hidden -PassThru
 Start-Sleep -Milliseconds 600
 if($server.HasExited){throw 'Fixture startup failed'}
 $proc=Start-Process -FilePath (Join-Path $folder.FullName 'Revived.Connect.exe') -ArgumentList '--verify-feeds' -WindowStyle Hidden -PassThru
 $work="$env:TEMP\R18View-$($proc.Id)"
 $work
 if(!$proc.WaitForExit(48000)){throw "Timeout $work"}
 if(Test-Path "$work\fatal.txt"){throw (Get-Content "$work\fatal.txt" -Raw)}
 if($proc.ExitCode -ne 0 -or (Get-Content "$work\languages.txt") -ne '"pass"'){throw 'UI failed'}
 Write-Output 'Passed: WebView2 controls and six locales'
}finally{
 if($server -and !$server.HasExited){Stop-Process -Id $server.Id}
 Pop-Location
}
