# Exercise the embedded UI in an isolated WebView2 preview. Only the test copy loads fixtures.
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$tmp=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ('MatchDetail-'+[guid]::NewGuid().ToString('N')))
Copy-Item (Join-Path $repo Client) $tmp.FullName -Recurse
Copy-Item (Join-Path $repo 'Docs/examples/results.json') $tmp.FullName
Push-Location $tmp.FullName
try {
 $src=Get-Content Client/Program.cs -Raw -Encoding UTF8
 $start=$src.IndexOf('            if(Program.VerifyFeeds){')
 $end=$src.IndexOf('        }catch(Exception ex){File.WriteAllText(Path.Combine(Program.Data,"fatal.txt")',$start)
 if($start -lt 0 -or $end -lt $start){throw 'Preview hook missing'}
 $test=@'
            var doc=WebApi.UnwrapOk(File.ReadAllText("results.json"));
            Send("feed",new{name="results",items=doc["items"]});
            await Task.Delay(250);
            async Task CheckJs(string js){
                string result=await web.ExecuteScriptAsync("(()=>{"+js+";return 'pass'})()");
                if(result!="\"pass\"")throw new Exception(js+" => "+result);
            }
            foreach(var size in new[]{"min","max"}){
                if(size=="min")Size=MinimumSize;
                else WindowState=FormWindowState.Maximized;
                await Task.Delay(350);
                foreach(var locale in new[]{"en","es","pt","bg","ar","id"}){
                    await CheckJs("lang='"+locale+"';s.section=2;go(1);"+
                      @"if(panel.querySelectorAll('.openMatch').length!==2||panel.querySelector('.match18:last-child button'))return 'fallback';
                        panel.querySelector('.openMatch').click();");
                    await Task.Delay(180);
                    await CheckJs(@"
                        const d=$('dialog[open]'),body=d.querySelector('.matchBody');
                        const r=d.getBoundingClientRect();
                        if(r.left<0||r.right>innerWidth||r.bottom>innerHeight||body.scrollWidth>body.clientWidth)return 'overflow';
                        if(d.querySelector('small')||!d.innerText.includes('PK 4 – 3'))return 'shootout';
                        if([...d.querySelectorAll('.minute18')].map(n=>n.textContent).join(',')!=='12′,45+2′,104′,120+1′')return 'minutes';
                        if(!d.innerText.includes(goalLabel[lang]))return 'anonymous goal';
                        const assists=[...d.querySelectorAll('.assist18')];
                        if(assists.length!==2||assists.some(a=>!a.textContent.startsWith(tr('Assist')+' · ')))return 'assist labels';
                        if(d.querySelector('.home .assist18 bdi').textContent!=='R. Wijaya'||
                           d.querySelector('.away .assist18 bdi').textContent!=='F. Ramadhan')return 'assist sides';
                        if(d.querySelector('.home bdi').getBoundingClientRect().right>d.querySelector('.away bdi').getBoundingClientRect().left)return 'sides';
                        draw();if(!d.open)return 'refresh';");
                    using(var shot=File.Create(size+locale+".png"))
                        await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,shot);
                    await web.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",
                        "{\"type\":\"keyDown\",\"key\":\"Escape\",\"code\":\"Escape\",\"windowsVirtualKeyCode\":27}");
                    await Task.Delay(120);
                    await CheckJs(@"
                        if($('dialog[open]'))return 'Escape';
                        panel.querySelectorAll('.openMatch')[1].click();
                        const d=$('dialog[open]');
                        if(d.querySelector('strong').textContent!=='2 – 1'||d.querySelector('small').textContent!==tr('Detail gol tidak lengkap'))return 'partial score';
                        d.querySelector('button').click();if(d.open)return 'close';");
                    await Task.Delay(100);
                }
            }
            Size=MinimumSize;WindowState=FormWindowState.Normal;
            await Task.Delay(250);
            await CheckJs(@"
                const unsafe='<img src=x onerror=alert(1)>';
                const goal={type:'goal',minute:45,side:'home',player_name:unsafe};
                const invalid=[null,{...goal,side:'other'},{...goal,minute:-1},{...goal,added:'2'},
                    {...goal,type:'shootout_goal'},{...goal,phase:'shootout'},{...goal,type:'assist'}];
                if(matchGoals(invalid).length||matchGoals([]).length||matchGoals({}).length)return 'invalid events';
                const events=[...invalid,{...goal,minute:46,assist_name:null},{...goal,added:2,assist_name:'  '},
                    {...goal,added:1,assist_name:42},{...goal,assist_name:unsafe}];
                feed.results=[{home:unsafe,away:unsafe,mode:unsafe,score:[2,2],events}];draw();
                panel.querySelector('.openMatch').click();
                const d=$('dialog[open]');
                if(d.querySelector('img')||panel.querySelector('img')||!d.innerText.includes(unsafe))return 'unescaped';
                if(d.querySelectorAll('.assist18').length!==1||d.querySelector('.assist18 bdi').textContent!==unsafe)return 'assist validation';
                if(!d.querySelector('small'))return 'mismatched sides';
                if([...d.querySelectorAll('.minute18')].map(n=>n.textContent).join(',')!=='45′,45+1′,45+2′,46′')return 'sort';
                d.close();feed.results[0].events=Array(20).fill({...goal,player_name:'a'.repeat(160),assist_name:'b'.repeat(160)});draw();
                panel.querySelector('.openMatch').click();
                const body=$('dialog[open] .matchBody');
                if(body.scrollWidth>body.clientWidth||body.scrollHeight<=body.clientHeight)return 'long timeline';");
'@
 ($src.Substring(0,$start)+$test+$src.Substring($end)) | Set-Content Client/Program.cs -Encoding UTF8
 .\Client\build.ps1
 $proc=Start-Process .\Release\1.3.0\Revived.Connect.exe -ArgumentList '--verify-ui' -WorkingDirectory $tmp.FullName -WindowStyle Hidden -PassThru
 if(!$proc.WaitForExit(45000)){throw 'Preview timed out'}
 $fatal=Join-Path $env:TEMP "R18View-$($proc.Id)\fatal.txt"
 if(Test-Path $fatal){throw (Get-Content $fatal -Raw)}
 if($proc.ExitCode -ne 0 -or !(Test-Path maxar.png)){throw 'Preview failed'}
 Write-Output "Passed: match details, timing, escaping, fallback, controls and RTL. Screenshots in $tmp"
}finally{Pop-Location}
