# Run the real WebView2 session controller using an isolated app profile and a slow local CPK.
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$tmp=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ('RevivedResume-'+[guid]::NewGuid().ToString('N')))
Copy-Item (Join-Path $repo Client) -Destination $tmp.FullName -Recurse
Push-Location $tmp.FullName
try {
 $port=Get-Random -Minimum 23000 -Maximum 49000
 $cfg=Get-Content Client/Revived.json -Raw |ConvertFrom-Json
 $base="http://127.0.0.1:$port"
 $cfg.httpPort=$port;$cfg.gatePort=$port;$cfg.stunPort=$port
 $cfg.community="$base/community";$cfg.news="$base/news";$cfg.manifest="$base/catalog";$cfg.launcherVersion="$base/version"
 $cfg|ConvertTo-Json|Set-Content Client/Revived.json
 @'
const fs=require('fs'),crypto=require('crypto');
const payload=Buffer.alloc(4194304,3);payload.write('CPK ');
const info={name:'test.cpk',title:'Test',required:true,size:payload.length,sha256:crypto.createHash('sha256').update(payload).digest('hex')};
fs.writeFileSync('sha.txt',info.sha256);
require('http').createServer((q,r)=>{
 if(q.url==='/test.cpk'){
    const offset=q.headers.range?parseInt(q.headers.range.split('=')[1],10):0;
    fs.appendFileSync('requests.log',String(offset)+'\n');
    const headers={'Content-Length':payload.length-offset};
    if(offset)headers['Content-Range']='bytes '+offset+'-'+(payload.length-1)+'/'+payload.length;
    r.writeHead(offset?206:200,headers);
    let i=offset;
    const timer=setInterval(()=>{r.write(payload.subarray(i,i+65536));i+=65536;if(i>=payload.length){clearInterval(timer);r.end()}},80);
    r.on('close',()=>clearInterval(timer));return;
 }
 r.end(JSON.stringify(q.url==='/catalog'?{format:1,files:[info]}:q.url==='/version'?{minimum_version:'1.2.0',latest_version:'1.3.0'}:{status:'ok',items:[]}));
}).listen(Number(process.argv[2]),'127.0.0.1');
'@ | Set-Content slow.cjs
 $code=Get-Content Client/Program.cs -Raw
 $code=$code.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','AppDomain.CurrentDomain.BaseDirectory').Replace('Local\R18.Connect.Desktop','Local\R18.ResumeTest.'+[guid]::NewGuid().ToString('N')).Replace('Shown+=Start;','Opacity=0;ShowInTaskbar=false;Shown+=Start;Shown+=Drive;')
 $code|Set-Content Client/Program.cs
 @'
using System;
using System.IO;
using System.Threading.Tasks;
namespace Revived {
internal partial class Shell {
    async void Drive(object sender,EventArgs args){
        int run=int.Parse(Environment.GetCommandLineArgs()[1]);
        try{
            for(int n=0;n<300;n++){
                await Task.Delay(100);
                if(initializing||view.CoreWebView2==null)continue;
                var web=view.CoreWebView2;
                if(run==1&&job==null&&transfer==null&&!File.Exists(jobPath)){
                    await web.ExecuteScriptAsync("send('download:test.cpk')");
                }
                if(run==1&&transfer!=null&&job!=null&&patches.Received(job.files[0])>500000){
                    await web.ExecuteScriptAsync("panel.querySelector('[data-act=pause]')?.click()");
                }
                if(run==1&&job?.state=="paused"&&transfer==null){Close();return;}
                if(run==2&&job?.state=="paused"&&transfer==null){
                    await Task.Delay(400);
                    if(transfer!=null)throw new Exception("Resumed without consent");
                    await web.ExecuteScriptAsync("panel.querySelector('[data-act=resume]')?.click()");
                }
                if(run==2&&transfer!=null&&patches.Received(job.files[0])>1850000){Close();return;}
                if(run==3&&job==null&&transfer==null&&Directory.GetFiles(Path.Combine(Program.Data,"Packages"),"*.cpk").Length==1){
                    File.WriteAllText(Path.Combine(folder,"download","test.cpk"),"CPK manual");
                    var pending=new PendingJob{command="required",folder=folder,files=new[]{PendingJob.Snapshot(patches.Get("test.cpk"))}};
                    pending.Save(jobPath,"active");
                    Close();return;
                }
                if(run>=4&&job?.state=="paused"&&transfer==null){
                    await Task.Delay(450);
                    if(job.waiting!="conflict"||job.completed!=0||transfer!=null)throw new Exception("Required conflict resumed");
                    var check=await web.ExecuteScriptAsync(@"(()=>{
                        if(!localPacks?.['test.cpk']?.conflict)return 'missing local status';
                        for(const code of langCodes){
                            lang=code;draw();
                            if(!panel.querySelector('[data-act=offline]')||!panel.querySelector('[data-act=resume]')||
                                !panel.innerText.includes('test.cpk')||!panel.innerText.includes(tr('Bentrok')))return code;
                        }
                        return 'pass';
                    })()");
                    if(check!="\"pass\"")throw new Exception("Conflict UI "+check);
                    Close();return;
                }
            }
            throw new Exception("Timeout "+run+" "+await view.CoreWebView2.ExecuteScriptAsync("document.body.innerText"));
        }catch(Exception e){File.WriteAllText(Path.Combine(Program.Data,"failed.txt"),e.ToString());Environment.Exit(2);}
    }
}
}
'@ | Set-Content Client/Drive.cs
 ./Client/build.ps1
 $fixture=Start-Process -FilePath node -ArgumentList @('slow.cjs',$port) -WorkingDirectory $tmp.FullName -WindowStyle Hidden -PassThru
 Start-Sleep -Milliseconds 450
 $out=Join-Path $tmp.FullName 'Release\1.3.0'
 $app=Join-Path $out 'Revived.Connect.exe'
 $data=Join-Path $out 'Revived\Connect'
 $game=Join-Path $tmp.FullName 'MockGame'
 New-Item -ItemType Directory -Path $data,(Join-Path $game 'download') -Force | Out-Null
 [IO.File]::WriteAllText((Join-Path $data 'game-folder.txt'),$game)
 [IO.File]::WriteAllText((Join-Path $game 'PES2018.exe'),'fixture')
 $index=New-Object byte[] 3080
 $index[0]=100
 [IO.File]::WriteAllBytes((Join-Path $game 'download\DpFileList.bin'),$index)
 foreach($i in 1,2,3,4,5){
    $process=Start-Process -FilePath $app -ArgumentList $i -WindowStyle Hidden -PassThru
    if(!$process.WaitForExit(40000)){throw "Timeout $i"}
    if($process.ExitCode -ne 0){throw (Get-Content "$data\failed.txt" -Raw)}
    if($i -lt 3){
     $job=Get-Content "$data\transfer-v13.json" -Raw|ConvertFrom-Json
     if(($i -eq 1 -and $job.state -ne 'paused') -or ($i -eq 2 -and $job.state -ne 'active')){throw 'Wrong persisted state'}
    }
 }
 $offsets=@(Get-Content requests.log)
 if([IO.File]::ReadAllText((Join-Path $game 'download\test.cpk')) -ne 'CPK manual'){throw 'Manual CPK changed'}
 Write-Output 'Passed: required conflict pauses across restart with review and offline controls in six locales'
 $sum=Get-Content sha.txt
 if($offsets.Count -ne 3 -or [long]$offsets[1] -lt 500000 -or [long]$offsets[2] -lt 1850000 -or (Get-FileHash "$data\Packages\$sum.cpk").Hash -ne $sum){throw 'Restart offsets or digest mismatch'}
 Write-Output ("Passed: five app starts, user pause, manual resume, active close, auto resume, SHA-256. Offsets "+($offsets -join ', '))
}finally{
 if($fixture -and !$fixture.HasExited){Stop-Process -Id $fixture.Id}
 Pop-Location
}
