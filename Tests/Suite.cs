using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Revived {
static partial class Suite {
 sealed class Observer:IProgress<long>{
    public long bytes;
    public void Report(long n){bytes=n;}
 }
 static void Check(bool valid,string why){if(!valid)throw new Exception(why);}
 static void Refuse(Action a){
    try{a();}catch(IOException){return;}catch(InvalidDataException){return;}
    throw new Exception("Expected rejection");
 }
 static byte[] B(string s)=>Encoding.UTF8.GetBytes(s);
 static string Sum(byte[] b){using var h=SHA256.Create();return BitConverter.ToString(h.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
 static int previews,confirmations;
 static async Task Serve(TcpListener l,Dictionary<string,byte[]> routes){
    while(true){
        using var peer=await l.AcceptTcpClientAsync();
        using var stream=peer.GetStream();
        using var input=new StreamReader(stream);
        var request=await input.ReadLineAsync();if(request==null)continue;
        var parts=request.Split(' ');
        string method=parts[0],url=parts[1],hdr;int len=0;
        while(!string.IsNullOrEmpty(hdr=await input.ReadLineAsync()))
            if(hdr.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))int.TryParse(hdr.Split(':')[1].Trim(),out len);
        var bodyChars=new char[len];
        if(len>0)await input.ReadBlockAsync(bodyChars,0,len);
        if(url.EndsWith("/auth/code")&&new string(bodyChars)!="{\"steam_id\":\"76561197960265729\"}")url="/invalid-body";
        if(url.EndsWith("/auth/link/preview")){
            previews++;
            if(new string(bodyChars)!="{\"player_id\":\"76561197960265729\"}")url="/invalid-body";
        }
        if(url.EndsWith("/auth/link/confirm")){
            confirmations++;
            if(new string(bodyChars)!="{\"player_id\":\"76561197960265729\",\"confirm_token\":\"sample\"}")url="/invalid-body";
        }
        string key=routes.ContainsKey(method+" "+url)?method+" "+url:url;
        bool ok=routes.TryGetValue(key,out var file);
        if(ok&&file.Length>=5&&file[0]==(byte)'!'&&file[1]==(byte)'S'&&file[2]==(byte)'L'&&file[3]==(byte)'O'&&file[4]==(byte)'W'){
            await Task.Delay(500);file=file.Skip(5).ToArray();
        }
        string statusLine="200 OK";
        if(ok&&file.Length>=8&&Encoding.ASCII.GetString(file,0,8)=="!TIMEOUT"){
            await Task.Delay(6500);
            file=file.Skip(8).ToArray();
        }
        if(!ok){statusLine="404 Not Found";file=B("{}");}
        else if(file.Length>=4&&Encoding.ASCII.GetString(file,0,4)=="!409"){statusLine="409 Conflict";file=file.Skip(4).ToArray();}
        else if(file.Length>=4&&Encoding.ASCII.GetString(file,0,4)=="!401"){statusLine="401 Unauthorized";file=file.Skip(4).ToArray();}
        else if(file.Length>=4&&Encoding.ASCII.GetString(file,0,4)=="!400"){statusLine="400 Bad Request";file=file.Skip(4).ToArray();}
        else if(file.Length>=4&&Encoding.ASCII.GetString(file,0,4)=="!429"){statusLine="429 Too Many Requests";file=file.Skip(4).ToArray();}
        else if(file.Length>=4&&file[0]==(byte)'!'&&file[1]==(byte)'5'&&file[2]==(byte)'0'&&file[3]==(byte)'3'){statusLine="503 Service Unavailable";file=file.Skip(4).ToArray();}
        else if(file.Length>=4&&file[0]==(byte)'!'&&file[1]==(byte)'4'&&file[2]==(byte)'0'&&file[3]==(byte)'3'){statusLine="403 Forbidden";file=file.Skip(4).ToArray();}
        var head=B("HTTP/1.1 "+statusLine+"\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: "+file.Length+"\r\nConnection: close\r\n\r\n");
        try{await stream.WriteAsync(head,0,head.Length);await stream.WriteAsync(file,0,file.Length);}catch(IOException){}
    }
 }
 static async Task TestAvatars(string api,Dictionary<string,byte[]> routes,byte[] png){
    const string stem="assets/avatar/0123456789abcdef0123456789abcdef";
    foreach(string key in new[]{stem+".svg",stem+".jpeg",stem+"0.gif",stem.Substring(0,stem.Length-1)+".png",
        stem.Replace("abc","xyz")+".jpg",stem+".gif?x",stem+".png/extra","../"+stem+".gif","assets/player/1.gif","assets/club/1.jpg"})
        Check(WebApi.AvatarMime(key)==null,"Reject invalid avatar path");
    async Task<bool> Accepted(string suffix,byte[] bytes){
        string key=stem+suffix,path="/api/web/v1/"+key;
        routes[path]=bytes;
        var response=await WebApi.FetchAvatar(api,key,CancellationToken.None);
        routes.Remove(path);
        return response.Bytes!=null&&response.Bytes.SequenceEqual(bytes);
    }
    var jpeg=new byte[]{255,216,255,224,0,16,74,70,73,70,0,255,217};
    var gif=B("GIF89a").Concat(new byte[24]).ToArray();
    Check(WebApi.AvatarMime(stem+".jpg")=="image/jpeg"&&await Accepted(".jpg",jpeg),"JPEG avatar");
    Check(WebApi.AvatarMime(stem+".png")=="image/png"&&await Accepted(".png",png),"PNG avatar");
    Check(WebApi.AvatarMime(stem+".gif")=="image/gif"&&await Accepted(".gif",gif),"GIF89a avatar");
    gif[4]=(byte)'7';
    Check(await Accepted(".gif",gif),"GIF87a avatar");
    Check(!await Accepted(".jpg",png)&&!await Accepted(".gif",jpeg)&&!await Accepted(".png",gif),"Reject mismatched avatar signatures");
    Array.Resize(ref gif,2*1024*1024);
    Check(await Accepted(".gif",gif),"Accept 2 MiB avatar");
    Array.Resize(ref gif,gif.Length+1);
    Check(!await Accepted(".gif",gif),"Reject oversized avatar");
    string club="/assets/club/111.png";
    routes["/api/web/v1"+club]=png.Concat(new byte[524288]).ToArray();
    Check((await WebApi.FetchAssetPng(api+club,CancellationToken.None)).Bytes==null,"Club PNG limit unchanged");
    routes.Remove("/api/web/v1"+club);
    Console.WriteLine("Passed: avatar routes, MIME types, file signatures, 2 MiB boundary and original crest limit");
 }
 static async Task TestAccount(string api,Dictionary<string,byte[]> routes){
    Check(AccountLogin.PlayerId(1)=="76561197960265729","Player ID conversion");
    Check(AccountLogin.PlayerId(-1)=="76561202255233023","Unsigned DWORD conversion");
    Check(AccountLogin.PlayerId(0)==null&&AccountLogin.PlayerId(null)==null&&AccountLogin.PlayerId("1")==null,"Missing or invalid DWORD");
    var cfg=new Config{webApi=api+"/",portal="https://example.invalid/base/"};
    const string page="https://example.invalid/base/id/account/";
    const string route="POST /api/web/v1/auth/code";
    const string success="{\"ok\":true,\"code\":\"a +/?#&=%\",\"expires_in\":60}";
    routes[route]=B(success);
    var result=await AccountLogin.Resolve(cfg,()=>1,CancellationToken.None);
    Check(!result.fallback&&result.url==page+"#code=a%20%2B%2F%3F%23%26%3D%25","Account POST and escaped fragment");
    async Task Fallback(Func<object> read){
        var failed=await AccountLogin.Resolve(cfg,read,CancellationToken.None);
        Check(failed.fallback&&failed.url==page,"Account fallback without fragment or query");
    }
    await Fallback(()=>null);
    await Fallback(()=>0);
    await Fallback(()=>throw new UnauthorizedAccessException());
    foreach(string response in new[]{"!400"+success,"!403"+success,"!429"+success,"!503"+success,
        "invalid","{\"ok\":false}","{\"ok\":true,\"expires_in\":60}",success.Replace("60","0"),"!TIMEOUT"+success}){
        routes[route]=B(response);
        await Fallback(()=>1);
    }
    routes.Remove(route);
    await TestLink(cfg,routes,route,success,page);
    Console.WriteLine("Passed: player ID, account POST, escaped fragment, registry, HTTP, invalid response and timeout fallback");
 }
 static async Task TestLink(Config cfg,Dictionary<string,byte[]> routes,string code,string success,string page){
    const string preview="POST /api/web/v1/auth/link/preview",confirm="POST /api/web/v1/auth/link/confirm";
    byte[] Error(int status,string key)=>B("!"+status+Program.Json.Serialize(new{ok=false,error=new{code=key,message="private"}}));
    var denied=Error(403,"CODE_REQUEST_DENIED");
    var pending=B(Program.Json.Serialize(new{ok=true,already_linked=false,player=new{name="Bima"},confirm_token="sample",expires_in=120}));
    routes[code]=denied;
    routes[preview]=pending;
    routes[confirm]=B(Program.Json.Serialize(new{ok=true,linked=true}));
    var prompts=new List<string>();
    bool offer=false,approve=false,retry=false;
    Task<bool> Answer(string name){
        prompts.Add(name);
        if(retry)routes[code]=B(success);
        return Task.FromResult(name==null?offer:approve);
    }
    async Task<(string url,bool fallback,string notice)> Run(){
        prompts.Clear();
        previews=confirmations=0;
        return await AccountLogin.Resolve(cfg,()=>1,CancellationToken.None,Answer);
    }
    var result=await Run();
    Check(result.url==page&&prompts.SequenceEqual(new string[]{null})&&previews==0&&confirmations==0,"Manual sign-in skips linking");
    offer=true;
    result=await Run();
    Check(result.url==null&&prompts.SequenceEqual(new[]{null,"Bima"})&&previews==1&&confirmations==0,"Cancel before confirm");
    approve=true;
    result=await Run();
    Check(result.notice=="CODE_REQUEST_DENIED"&&prompts.Count==2&&confirmations==1,"Second denial must not loop");
    retry=true;
    result=await Run();
    Check(result.url==page+"#code=a%20%2B%2F%3F%23%26%3D%25"&&previews==1&&confirmations==1&&prompts.Count==2,"Confirmed link requests fresh login");
    routes[code]=denied;
    routes[preview]=B(Program.Json.Serialize(new{ok=true,already_linked=true,player=new{name="Bima"}}));
    result=await Run();
    Check(!result.fallback&&result.url.StartsWith(page+"#code=")&&prompts.Count==1&&confirmations==0,"Existing link skips confirmation");
    retry=false;
    routes[code]=denied;
    foreach(string key in new[]{"NO_ACTIVE_GAME_SESSION","MULTIPLE_ACTIVE_ACCOUNTS","PLAYER_PROFILE_MISSING","LINK_CONFLICT","ACCOUNT_ALREADY_LINKED"}){
        routes[preview]=Error(409,key);
        result=await Run();
        Check(result.notice==key&&result.url==page&&confirmations==0,"Link conflict notice "+key);
    }
    routes[preview]=B(Program.Json.Serialize(new{ok=true,already_linked=false,player=new{name="Bima"}}));
    result=await Run();
    Check(result.fallback&&prompts.Count==1&&confirmations==0,"Reject missing confirmation token");
    routes[preview]=pending;
    routes[confirm]=Error(401,"INVALID_CONFIRM_TOKEN");
    result=await Run();
    Check(result.notice=="INVALID_CONFIRM_TOKEN"&&result.url==page&&confirmations==1,"Expired token cannot log in");
    foreach(string key in new[]{"HTTPS_REQUIRED","ORIGIN_NOT_ALLOWED","private"}){
        routes[code]=Error(403,key);
        result=await Run();
        Check(result.notice==(key=="private"?"fallback":key)&&prompts.Count==0&&previews==0,"Other denials never prompt or expose unknown errors");
    }
    routes.Remove(code);routes.Remove(preview);routes.Remove(confirm);
    Console.WriteLine("Passed: account link consent, cancellation, retry, existing link, conflicts, expiration and privacy");
 }
 static async Task TestLocalPacks(string root,Config cfg,Dictionary<string,byte[]> routes){
    string game=Path.Combine(root,"LocalPacks"),dir=Path.Combine(game,"download");
    Directory.CreateDirectory(dir);
    File.Copy(Path.Combine(root,"Suite.exe"),Path.Combine(game,"PES2018.exe"));
    string index=Path.Combine(dir,"DpFileList.bin"),meta=Path.Combine(dir,".revived-packages.json");
    string id="custom.cpk",target=Path.Combine(dir,id),duplicate=Path.Combine(dir,"alternative.cpk");
    byte[] original=B("CPK old"),replacement=B("CPK new");
    var token=CancellationToken.None;
    var p=new Pack{name=id,size=replacement.Length,sha256=Sum(replacement),required=true};
    var list=DpList.Update(DpList.New(),new Pack{name="dt80_data.cpk"},false);
    var listed=DpList.Update(list,new Pack{name="CUSTOM.cpk",dp_ver=123,exe_ver=456},false);
    listed[8+48+44]=0; // Disabled, with nonstandard padding that must survive a round trip.
    listed[8+48+39]=77;
    listed=DpList.Update(listed,new Pack{name="Other.cpk"},false);
    File.WriteAllBytes(index,list);
    var mgr=new PatchManager(cfg,game);
    void Publish()=>routes["/dlc/patch_manifest.json"]=B(Program.Json.Serialize(new Catalog{format=1,files=new[]{p}}));
    Publish();await mgr.Refresh(token);
    LocalPack Scan()=>mgr.ScanLocal(game,mgr.CatalogSnapshot(),token)[id];
    Task Install(LocalPack approval=null)=>mgr.EnsureInstalled(game,id,new Observer(),token,approved:approval);
    File.WriteAllBytes(target,replacement);
    Check(Scan().identical&&!Scan().listed,"Matching unlisted CPK");
    await Install(); // The file route does not exist and there is no package cache.
    Check(mgr.RequiredMissing(game)==null&&DpList.Names(File.ReadAllBytes(index)).Last()==id,"Register without network");
    mgr.Apply(game,id,true);
    Check(File.ReadAllBytes(target).SequenceEqual(replacement)&&File.ReadAllBytes(index).SequenceEqual(list),"Keep adopted file");
    File.WriteAllBytes(index,listed);
    await Install();mgr.Apply(game,id,true);
    Check(File.ReadAllBytes(index).SequenceEqual(listed)&&File.Exists(target),"Adoption preserves manual entry");
    File.Delete(target);
    File.WriteAllBytes(duplicate,replacement);
    var missing=Scan();
    Check(missing.listed&&!missing.exists&&missing.duplicates.Single()=="alternative.cpk","Missing listed CPK and duplicate");
    routes["/dlc/"+id]=replacement;
    await Install();
    Check(File.ReadAllBytes(index).SequenceEqual(listed),"Fill missing file without changing entry");
    mgr.Apply(game,id,true);
    Check(!File.Exists(target)&&File.ReadAllBytes(duplicate).SequenceEqual(replacement),"Duplicate untouched");
    File.WriteAllBytes(target,original);
    File.SetLastWriteTimeUtc(target,DateTime.UtcNow.AddHours(-2));
    var stamp=File.GetLastWriteTimeUtc(target);
    var conflict=Scan();
    Check(conflict.conflict&&conflict.listed&&!conflict.identical,"Same size, different content");
    var job=new PendingJob{command="required",folder=game,files=new[]{mgr.Get(id)}};
    string jobfile=Path.Combine(game,"queue.json");
    Check(job.PauseForReview(jobfile,conflict,false),"Required conflict pauses");
    var paused=PendingJob.Read(jobfile);
    Check(paused.state=="paused"&&paused.waiting=="conflict"&&paused.completed==0,"No automatic retry on restart");
    Check(paused.PauseForReview(jobfile,conflict,false)&&!paused.PauseForReview(jobfile,conflict,true),"Only a manual resume reaches confirmation");
    Refuse(()=>Install().GetAwaiter().GetResult());
    File.WriteAllBytes(target,B("CPK mod"));File.SetLastWriteTimeUtc(target,stamp);
    Check(Scan().Original==conflict.Original,"Reuse cached fingerprint");
    Refuse(()=>mgr.Apply(game,id,false,approved:conflict));
    Check(File.ReadAllText(target)=="CPK mod","Rehash before replacement ignores stale cache");
    File.SetLastWriteTimeUtc(target,stamp.AddSeconds(2));
    Check(Scan().Original==Sum(B("CPK mod")),"Changed modification time triggers a new hash");
    File.WriteAllBytes(target,original);File.SetLastWriteTimeUtc(target,stamp.AddSeconds(5));
    Check(Scan().Original==Sum(original),"Timestamp invalidates fingerprint");
    using(var locked=new FileStream(meta,FileMode.Open,FileAccess.Read,FileShare.Read))
        Refuse(()=>mgr.Apply(game,id,false,approved:conflict));
    Check(File.ReadAllBytes(target).SequenceEqual(original)&&File.ReadAllBytes(index).SequenceEqual(listed),"Replacement rollback");
    await Install(conflict);
    var installed=File.ReadAllBytes(index);
    Check(File.ReadAllBytes(target).SequenceEqual(replacement)&&!installed.SequenceEqual(listed),"Confirmed overwrite");
    Check(installed.Take(56).SequenceEqual(listed.Take(56))&&installed.Skip(104).SequenceEqual(listed.Skip(104)),"Other entries preserved");
    Check(Directory.EnumerateFiles(Path.Combine(dir,".revived-backups"),id,SearchOption.AllDirectories)
      .Any(f=>File.ReadAllBytes(f).SequenceEqual(original)),"Manual CPK backed up");
    string rootBackup=Path.Combine(dir,".revived-backups");
    string protectedVault=Program.Json.Deserialize<Receipt>(File.ReadAllText(meta)).origins.Single().backup;
    string other=Path.Combine(rootBackup,"repair-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(other);
    File.WriteAllText(Path.Combine(other,"notes.txt"),"keep");
    string[] Owned()=>Directory.GetDirectories(rootBackup).Where(d=>d!=other).ToArray();
    async Task MakeRepair(){
        File.WriteAllBytes(target,B("CPK edit"));
        var issue=mgr.Inspect(game,token).Single();
        await mgr.Repair(game,issue,new Observer(),token,null);
        Check(File.ReadAllBytes(target).SequenceEqual(replacement),"Repair committed");
    }
    var repairs=new List<string>();
    for(int i=0;i<7;i++){
        var before=Owned();
        await MakeRepair();
        repairs.Add(Owned().Except(before).Single());
    }
    string retained=Path.Combine(rootBackup,protectedVault);
    Check(Owned().Length==5&&repairs.Skip(3).All(Directory.Exists)&&Directory.Exists(retained),"Keep original plus newest four repairs");
    using(var held=new FileStream(Path.Combine(repairs[3],id),FileMode.Open,FileAccess.Read,FileShare.Read)){
        await MakeRepair();
        Check(Owned().Length==6,"Locked backup did not abort repair");
    }
    Check(File.ReadAllText(Path.Combine(other,"notes.txt"))=="keep","Unknown backup contents preserved");
    var reopened=new PatchManager(cfg,game);
    using(var locked=new FileStream(meta,FileMode.Open,FileAccess.Read,FileShare.Read))
        Refuse(()=>reopened.Apply(game,id,true));
    Check(File.ReadAllBytes(index).SequenceEqual(installed)&&File.ReadAllBytes(target).SequenceEqual(replacement),"Uninstall rollback");
    Check(Directory.Exists(repairs[3])&&Directory.Exists(retained),"Failed uninstall did not prune backups");
    reopened.Apply(game,id,true);
    Check(!Directory.Exists(retained)&&!Directory.Exists(repairs[3]),"Released original and unlocked repair trimmed after successful uninstall");
    Console.WriteLine("Passed: backup retention, protected original, failed uninstall, locked repair and foreign files");
    Check(File.ReadAllBytes(index).SequenceEqual(listed)&&File.ReadAllBytes(target).SequenceEqual(original),"Original file and raw entry restored after restart");
    Check(File.ReadAllBytes(duplicate).SequenceEqual(replacement),"No duplicate removed");
    File.WriteAllBytes(index,list);
    await Install(Scan());
    Check(DpList.Names(File.ReadAllBytes(index)).Last()==id,"Replacing an unlisted file adds the launcher entry");
    mgr.Apply(game,id,true);
    Check(File.ReadAllBytes(index).SequenceEqual(list)&&File.ReadAllBytes(target).SequenceEqual(original),"Unlisted conflict restored without entry");
    File.WriteAllBytes(target,replacement);
    File.SetLastWriteTimeUtc(target,stamp.AddSeconds(10));
    using(var cancel=new CancellationTokenSource()){
        Check(mgr.CheckLocal(game,mgr.Get(id),cancel.Token).identical,"Cancellable background hash");
    }
    await Install();
    var upgrade=B("CPK upgrade");
    p.size=upgrade.Length;p.sha256=Sum(upgrade);Publish();
    routes["/dlc/"+id]=upgrade;
    await mgr.Refresh(token);
    var review=Scan();
    Check(review.conflict,"First update of adopted CPK needs approval");
    Refuse(()=>Install().GetAwaiter().GetResult());
    await Install(review);
    reopened.Apply(game,id,true);
    Check(File.ReadAllBytes(target).SequenceEqual(replacement)&&File.ReadAllBytes(index).SequenceEqual(list),"Restore adopted file after upgrade");
    var many=Enumerable.Range(1,6).Select(i=>new Pack{name="local"+i+".cpk",size=upgrade.Length,sha256=Sum(upgrade)}).ToArray();
    routes["/dlc/patch_manifest.json"]=B(Program.Json.Serialize(new Catalog{format=1,files=many}));
    await mgr.Refresh(token);
    foreach(var item in many){
        File.WriteAllBytes(Path.Combine(dir,item.name),original);
        mgr.Apply(game,item.name,false,approved:mgr.CheckLocal(game,item,token));
    }
    Check(Owned().Length==6,"All six uninstall originals protected beyond limit");
    foreach(var item in many){
        reopened.Apply(game,item.name,true);
        Check(File.ReadAllBytes(Path.Combine(dir,item.name)).SequenceEqual(original),"Protected original restored");
        Check(Owned().Length==5,"Return to five backups after release");
    }
    foreach(var name in new[]{"Dt80_custom.cpk","LiVe.cpk","LIVE_extra.cpk","live123.cpk"}){
        var reserved=p.Copy();reserved.name=name;Refuse(reserved.Validate);
    }
    Console.WriteLine("Passed: adoption, conflicts, required pause, duplicate detection, uncached overwrite checks, rollback and exact entry restoration");
 }
 static async Task Test(){
    var c=Config.Load();
    Check(c.httpPort==8080&&c.HasCommunity&&c.webApi.Contains(":8080/api/web/v1")&&c.community=="http://127.0.0.1:8080/api/web/v1"&&c.launcherVersion.Contains(":8080/api/web/v1/launcher")&&c.news.Contains(":8080/api/web/v1/changelog")&&c.manifest.Contains(":8080/dlc/patch_manifest.json"),"Default config uses port 8080 and /api/web/v1 for all feeds");
    var defaultEndpoints=c.Endpoints();
    Check(defaultEndpoints.Keys.SequenceEqual(new[]{"status","news","lobbies","results","rankings","live","leaderboards","competitions","pvp","vscom"}),"Default endpoints expose all 10 /api/web/v1 feeds");
    Check(defaultEndpoints.Values.All(u=>u.Contains(":8080/api/web/v1/")),"All default endpoints stay on /api/web/v1");
    var server=new TcpListener(IPAddress.Loopback,0);server.Start();
    using var stun=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
    var gate=new TcpListener(IPAddress.Loopback,0);gate.Start();
    c.server="127.0.0.1";c.gatePort=((IPEndPoint)gate.LocalEndpoint).Port;
    c.httpPort=((IPEndPoint)server.LocalEndpoint).Port;c.stunPort=((IPEndPoint)stun.Client.LocalEndPoint).Port;
    string baseUrl="http://127.0.0.1:"+c.httpPort;
    c.webApi=baseUrl+"/api/web/v1";c.news=baseUrl+"/api/web/v1/changelog";c.launcherVersion=baseUrl+"/api/web/v1/launcher";
    c.community=baseUrl+"/api/web/v1";c.manifest=baseUrl+"/dlc/patch_manifest.json";
    var files=new Dictionary<string,byte[]>();
    files["/health"]=File.ReadAllBytes("../Docs/examples/health.json");
    files["/api/web/v1/status"]=File.ReadAllBytes("../Docs/examples/status.json");
    files["/api/web/v1/changelog"]=File.ReadAllBytes("../Docs/examples/changelog.json");
    foreach(var e in c.Endpoints()){
        if(e.Key=="status"||e.Key=="news")continue;
        string path=new Uri(e.Value).AbsolutePath;
        files[path]=File.ReadAllBytes("../Docs/examples"+path.Replace("/api/web/v1","")+".json");
    }
    var fakePng=new byte[]{0x89,0x50,0x4E,0x47,0x0D,0x0A,0x1A,0x0A}.Concat(new byte[32]).ToArray();
    files["/api/web/v1/assets/club/109.png"]=fakePng;
    files["/api/web/v1/assets/club/503.png"]=B("!503{\"ok\":false}");
    files["/api/web/v1/assets/club/999.png"]=B("!SLOW").Concat(fakePng).ToArray();
    var packs=new List<Pack>();
    foreach(string name in new[]{"club.cpk","roster.cpk","field.cpk","bad.cpk"}){
        var data=B("CPK "+name);
        files["/dlc/"+name]=data;
        packs.Add(new Pack{name=name,size=data.Length,sha256=name=="bad.cpk"?new string('0',64):Sum(data),
            dp_ver=400,exe_ver=10500,requires=name=="roster.cpk"?new[]{"club.cpk"}:new string[0]});
    }
    files["/dlc/patch_manifest.json"]=B(Program.Json.Serialize(new Catalog{format=1,files=packs.ToArray()}));
    var serving=Serve(server,files);
    await TestAccount(c.webApi,files);
    var responder=Task.Run(async()=>{
        var msg=await stun.ReceiveAsync();var buf=msg.Buffer;buf[0]=1;
        await stun.SendAsync(buf,buf.Length,msg.RemoteEndPoint);
    });
    var state=await Network.Probe(c);
    Check(state.online&&state.stun&&state.gate,"Local health, Gate and STUN");
    var stFeed=await WebApi.ReadStatusFeed(c.webApi+"/status",CancellationToken.None);
    Check(stFeed.Length==1&&(int)((Dictionary<string,object>)stFeed[0])["onlinePlayers"]==84,"Wrapped /api/web/v1/status");
    var newsFeed=await WebApi.ReadChangelogFeed(c.news,CancellationToken.None);
    Check(newsFeed.Length==2,"Wrapped /api/web/v1/changelog");
    files["/api/web/v1/changelog"]=B("{\"ok\":true,\"items\":[],\"announcements\":[]}");
    Check((await WebApi.ReadChangelogFeed(c.news,CancellationToken.None)).Length==0,"Empty changelog");
    foreach(var e in c.Endpoints()){
        if(e.Key=="status"||e.Key=="news")continue;
        var feedRows=await WebApi.ReadItemsFeed(e.Value,CancellationToken.None);
        Check(feedRows!=null&&feedRows.Length>0,"Wrapped "+e.Key);
    }
    files["/api/web/v1/lobbies"]=B("{\"ok\":true,\"items\":[]}");
    Check((await WebApi.ReadItemsFeed(c.webApi+"/lobbies",CancellationToken.None)).Length==0,"Empty /api/web/v1/lobbies");
    files["/api/web/v1/lobbies"]=B("{\"ok\":false,\"error\":{\"code\":\"BAD\",\"message\":\"nope\"}}");
    try{await WebApi.ReadItemsFeed(c.webApi+"/lobbies",CancellationToken.None);throw new Exception("ok:false accepted");}catch(InvalidDataException){}
    files["/api/web/v1/lobbies"]=B("!503{\"ok\":false,\"error\":{\"code\":\"UNAVAILABLE\",\"message\":\"down\"}}");
    try{await WebApi.ReadItemsFeed(c.webApi+"/lobbies",CancellationToken.None);throw new Exception("503 accepted");}catch(HttpStatusException ex){Check(ex.StatusCode==HttpStatusCode.ServiceUnavailable,"503 status");}
    await TestAvatars(c.webApi,files,fakePng);
    var okAsset=await WebApi.FetchAssetPng(c.webApi+"/assets/club/109.png",CancellationToken.None,3000);
    Check(okAsset.Bytes!=null&&okAsset.Bytes.SequenceEqual(fakePng)&&okAsset.CacheNegative,"Valid PNG asset fetched");
    var notFoundAsset=await WebApi.FetchAssetPng(c.webApi+"/assets/club/404.png",CancellationToken.None,3000);
    Check(notFoundAsset.Bytes==null&&notFoundAsset.CacheNegative,"404 asset may be negative-cached");
    var err503Asset=await WebApi.FetchAssetPng(c.webApi+"/assets/club/503.png",CancellationToken.None,3000);
    Check(err503Asset.Bytes==null&&!err503Asset.CacheNegative,"503 asset must not be cached as 404");
    var slowTimeout=await WebApi.FetchAssetPng(c.webApi+"/assets/club/999.png",CancellationToken.None,120);
    Check(slowTimeout.Bytes==null&&!slowTimeout.CacheNegative,"Slow/timed-out asset must not be cached as 404");
    var slowRetry=await WebApi.FetchAssetPng(c.webApi+"/assets/club/999.png",CancellationToken.None,3000);
    Check(slowRetry.Bytes!=null&&slowRetry.Bytes.SequenceEqual(fakePng),"Retry after slow timeout succeeds");
    Console.WriteLine("Passed: local health, TCP, STUN, all /api/web/v1 feeds, and asset timeout/cache rules");
    string game=AppDomain.CurrentDomain.BaseDirectory,dir=Path.Combine(game,"download");
    Directory.CreateDirectory(dir);
    File.Copy(Path.Combine(game,"Suite.exe"),Path.Combine(game,"PES2018.exe"));
    byte[] list=DpList.New();
    foreach(string n in new[]{"dt80_400E_x64.cpk","OtherMod.cpk"}){
        File.WriteAllText(Path.Combine(dir,n),"CPK fixture");
        list=DpList.Update(list,new Pack{name=n,exe_ver=10500,dp_ver=400},false);
    }
    var index=Path.Combine(dir,"DpFileList.bin");
    File.WriteAllBytes(index,list);
    var mgr=new PatchManager(c,game);
    await mgr.Refresh(CancellationToken.None);
    Check(mgr.List(game).Length==4,"catalog count");
    foreach(var p in packs.Take(3))await mgr.Download(p.name,new Progress<long>(),CancellationToken.None);
    try{await mgr.Download("bad.cpk",new Progress<long>(),CancellationToken.None);throw new Exception("Bad hash");}catch(InvalidDataException){}
    Refuse(()=>mgr.Apply(game,"roster.cpk",false));
    mgr.Apply(game,"club.cpk",false);
    Refuse(()=>mgr.Apply(game,"club.cpk",false));
    mgr.Apply(game,"roster.cpk",false);mgr.Apply(game,"field.cpk",false);
    Refuse(()=>mgr.Apply(game,"club.cpk",true));
    string manifest="/dlc/patch_manifest.json",club=Path.Combine(dir,"club.cpk"),meta=Path.Combine(dir,".revived-packages.json");
    void Publish()=>files[manifest]=B(Program.Json.Serialize(new Catalog{format=1,files=packs.ToArray()}));
    var previous=File.ReadAllBytes(club);var originalIndex=File.ReadAllBytes(index);var originalMeta=File.ReadAllBytes(meta);
    var release=B("CPK updated clubs 2");
    var pack=packs[0];pack.version="2.0";pack.order=50;pack.required=true;pack.category="Klub";
    pack.description="Klub musim 17/18";pack.changelog="Catatan";pack.size=release.Length;pack.sha256=Sum(release);
    Publish();await mgr.Refresh(CancellationToken.None);
    Check(mgr.RequiredMissing(game)==pack.name,"Online requires update");
    Check(Program.Json.Serialize(mgr.List(game)).Contains("\"update\":true"),"Update offered");
    Task Upgrade(CancellationToken token=default)=>mgr.Update(game,pack.name,new Progress<long>(),token);
    void Unchanged(){
        Check(File.ReadAllBytes(club).SequenceEqual(previous)&&File.ReadAllBytes(index).SequenceEqual(originalIndex)
            &&File.ReadAllBytes(meta).SequenceEqual(originalMeta),"Old CPK, list and receipt preserved");
    }
    files["/dlc/club.cpk"]=B("CPK updated clubs X");
    try{await Upgrade();throw new Exception("Corrupt update accepted");}catch(InvalidDataException){}
    Unchanged();
    files["/dlc/club.cpk"]=release;
    try{await Upgrade(new CancellationToken(true));throw new Exception("Cancelled update accepted");}catch(OperationCanceledException){}
    Unchanged();
    File.WriteAllText(club,"CPK custom edit");
    try{await Upgrade();throw new Exception("Custom file overwritten");}catch(RepairNeededException){}
    Check(File.ReadAllText(club)=="CPK custom edit","Leave edited pack alone");
    File.WriteAllBytes(club,previous);
    using(var locked=new FileStream(meta,FileMode.Open,FileAccess.Read,FileShare.Read)){
        try{await Upgrade();throw new Exception("Expected receipt error");}catch(IOException){}
    }
    Unchanged();
    await Upgrade();
    Check(File.ReadAllBytes(club).SequenceEqual(release)&&mgr.RequiredMissing(game)==null,"Direct update");
    Check(Directory.EnumerateFiles(Path.Combine(dir,".revived-backups"),"club.cpk",SearchOption.AllDirectories)
      .Any(f=>File.ReadAllBytes(f).SequenceEqual(previous)),"Previous release backed up");
    Check(DpList.Names(File.ReadAllBytes(index)).Skip(2).SequenceEqual(new[]{"field.cpk","club.cpk","roster.cpk"}),"Order and dependency");
    Check(File.Exists(Path.Combine(dir,"roster.cpk")),"Dependent pack intact");
    pack.order=0;Publish();await mgr.Refresh(CancellationToken.None);
    await Upgrade();
    Check(File.ReadAllBytes(club).SequenceEqual(release),"Metadata update");
    pack.requires=new[]{"roster.cpk"};Publish();
    try{await mgr.Refresh(CancellationToken.None);throw new Exception("Cycle accepted");}catch(InvalidDataException){}
    pack.requires=Array.Empty<string>();pack.url="https://example.org/club.cpk";Publish();
    try{await mgr.Refresh(CancellationToken.None);throw new Exception("Untrusted download accepted");}catch(InvalidDataException){}
    pack.url=null;Publish();await mgr.Refresh(CancellationToken.None);
    Console.WriteLine("Passed: one-click update, required packs, order, dependencies, CDN rules, cancellation, damaged download, rollback after receipt failure");
    var changed=File.ReadAllBytes(index);var manual=(byte[])changed.Clone();manual[11]^=1;
    File.WriteAllBytes(index,manual);Refuse(()=>mgr.Apply(game,"field.cpk",true));File.WriteAllBytes(index,changed);
    var reload=new PatchManager(c,game);Check(reload.List(game).Length==3,"offline packages");
    reload.Apply(game,"roster.cpk",true);reload.Apply(game,"club.cpk",true);
    Check(File.Exists(Path.Combine(dir,"field.cpk")),"Independent pack");
    reload.Apply(game,"field.cpk",true);
    Check(File.ReadAllBytes(index).SequenceEqual(list),"Custom entries preserved");
    Check(File.ReadAllText(Path.Combine(dir,"OtherMod.cpk"))=="CPK fixture","Mod left intact");
    pack.required=false;packs[1].required=true;
    var newClub=B("CPK required club r3");
    files["/dlc/club.cpk"]=newClub;pack.sha256=Sum(newClub);pack.size=newClub.Length;
    Publish();await mgr.Refresh(CancellationToken.None);
    var queue=mgr.RequiredPlan(game);
    Check(queue.Select(x=>x.name).SequenceEqual(new[]{"club.cpk","roster.cpk"}),"Only mandatory dependency chain");
    Check(Program.Json.Serialize(mgr.List(game)).Split(new[]{"\"pending\":true"},StringSplitOptions.None).Length==3,"Home badge includes prerequisites");
    var meter=new Observer();
    foreach(var item in queue)await mgr.EnsureInstalled(game,item.name,meter,CancellationToken.None);
    Check(meter.bytes==newClub.Length&&mgr.RequiredPlan(game).Length==0,"Downloaded bytes and ready state");
    var nextClub=B("CPK required club r4");
    files["/dlc/club.cpk"]=nextClub;pack.sha256=Sum(nextClub);pack.size=nextClub.Length;
    Publish();await mgr.Refresh(CancellationToken.None);
    Check(mgr.RequiredPlan(game).Single().name==pack.name,"New update on required dependency");
    await mgr.EnsureInstalled(game,pack.name,meter,CancellationToken.None);
    Check(mgr.RequiredMissing(game)==null&&meter.bytes==nextClub.Length,"Required update finished");
    mgr.Apply(game,"roster.cpk",true);mgr.Apply(game,"club.cpk",true);
    Check(File.ReadAllBytes(index).SequenceEqual(list),"Restored after queue");
    Console.WriteLine("Passed: required batch, implicit dependency, byte progress, server revision, Play restored");
    Refuse(()=>new Pack{name="../bad.cpk"}.Validate());
    Refuse(()=>DpList.Names(new byte[3080]));
    var sample=Environment.GetEnvironmentVariable("R18_LIST_FIXTURE");
    if(!string.IsNullOrWhiteSpace(sample)){
        byte[] custom=File.ReadAllBytes(sample);
        File.WriteAllBytes(index,custom);
        mgr.Apply(game,"club.cpk",false);
        var expanded=DpList.Names(File.ReadAllBytes(index));
        Check(expanded.Take(expanded.Length-1).SequenceEqual(DpList.Names(custom)),"Preserve existing order");
        mgr.Apply(game,"club.cpk",true);
        Check(File.ReadAllBytes(index).SequenceEqual(custom),"Custom list restored exactly");
        Console.WriteLine("Existing list copy: "+(expanded.Length-1)+" entries preserved, byte-identical restore");
    }
    await TestLocalPacks(game,c,files);
    await TestV13(game,c);
    gate.Stop();server.Stop();
    Console.WriteLine("Passed: download, validation, dependencies, conflict protection, restart, uninstall, byte-identical list");
 }
 public static int Main(){
    try{Test().GetAwaiter().GetResult();return 0;}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
}
}
