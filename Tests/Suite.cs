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
        if(len>0){var bodyChars=new char[len];await input.ReadBlockAsync(bodyChars,0,len);}
        string key=routes.ContainsKey(method+" "+url)?method+" "+url:url;
        bool ok=routes.TryGetValue(key,out var file);
        string statusLine="200 OK";
        if(!ok){statusLine="404 Not Found";file=B("{}");}
        else if(file.Length>=4&&file[0]==(byte)'!'&&file[1]==(byte)'5'&&file[2]==(byte)'0'&&file[3]==(byte)'3'){statusLine="503 Service Unavailable";file=file.Skip(4).ToArray();}
        else if(file.Length>=4&&file[0]==(byte)'!'&&file[1]==(byte)'4'&&file[2]==(byte)'0'&&file[3]==(byte)'3'){statusLine="403 Forbidden";file=file.Skip(4).ToArray();}
        var head=B("HTTP/1.1 "+statusLine+"\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: "+file.Length+"\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(head,0,head.Length);await stream.WriteAsync(file,0,file.Length);
    }
 }
 static async Task Test(){
    var c=Config.Load();
    Check(c.httpPort==8080&&!c.HasCommunity&&c.webApi.Contains(":8080/api/web/v1")&&c.launcherVersion.Contains(":8080/api/web/v1/launcher")&&c.news.Contains(":8080/api/web/v1/changelog")&&c.manifest.Contains(":8080/dlc/patch_manifest.json"),"Default config uses port 8080, /api/web/v1, and disables community");
    var defaultEndpoints=c.Endpoints();
    Check(defaultEndpoints.Keys.SequenceEqual(new[]{"status","news","lobbies","results","rankings"}),"Default endpoints expose status, news, lobbies, results, rankings only");
    Check(defaultEndpoints.Values.All(u=>u.Contains(":8080/api/web/v1/")),"Default endpoints stay on /api/web/v1 and never call /api/community/v1/*");
    var server=new TcpListener(IPAddress.Loopback,0);server.Start();
    using var stun=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
    var gate=new TcpListener(IPAddress.Loopback,0);gate.Start();
    c.server="127.0.0.1";c.gatePort=((IPEndPoint)gate.LocalEndpoint).Port;
    c.httpPort=((IPEndPoint)server.LocalEndpoint).Port;c.stunPort=((IPEndPoint)stun.Client.LocalEndPoint).Port;
    string baseUrl="http://127.0.0.1:"+c.httpPort;
    c.webApi=baseUrl+"/api/web/v1";c.news=baseUrl+"/api/web/v1/changelog";c.launcherVersion=baseUrl+"/api/web/v1/launcher";
    c.community=baseUrl+"/api/community/v1";c.manifest=baseUrl+"/dlc/patch_manifest.json";
    var files=new Dictionary<string,byte[]>();
    files["/health"]=File.ReadAllBytes("../Docs/examples/health.json");
    files["/api/web/v1/status"]=File.ReadAllBytes("../Docs/examples/status.json");
    files["/api/web/v1/changelog"]=File.ReadAllBytes("../Docs/examples/changelog.json");
    foreach(string k in new[]{"lobbies","results","rankings"})
        files["/api/web/v1/"+k]=File.ReadAllBytes("../Docs/examples/"+k+".json");
    foreach(var e in c.Endpoints()){
        if(e.Key=="status"||e.Key=="news"||e.Key=="lobbies"||e.Key=="results"||e.Key=="rankings")continue;
        string path=new Uri(e.Value).AbsolutePath;
        files[path]=File.ReadAllBytes("../Docs/examples"+path.Replace("/api/community/v1","")+".json");
    }
    var packs=new List<Pack>();
    foreach(string name in new[]{"club.cpk","roster.cpk","field.cpk","bad.cpk"}){
        var data=B("CPK "+name);
        files["/dlc/"+name]=data;
        packs.Add(new Pack{name=name,size=data.Length,sha256=name=="bad.cpk"?new string('0',64):Sum(data),
            dp_ver=400,exe_ver=10500,requires=name=="roster.cpk"?new[]{"club.cpk"}:new string[0]});
    }
    files["/dlc/patch_manifest.json"]=B(Program.Json.Serialize(new Catalog{format=1,files=packs.ToArray()}));
    var serving=Serve(server,files);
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
    foreach(string k in new[]{"lobbies","results","rankings"}){
        var feedRows=await WebApi.ReadItemsFeed(c.webApi+"/"+k,CancellationToken.None);
        Check(feedRows!=null&&feedRows.Length>0,"Wrapped /api/web/v1/"+k);
    }
    files["/api/web/v1/lobbies"]=B("{\"ok\":true,\"items\":[]}");
    Check((await WebApi.ReadItemsFeed(c.webApi+"/lobbies",CancellationToken.None)).Length==0,"Empty /api/web/v1/lobbies");
    files["/api/web/v1/lobbies"]=B("{\"ok\":false,\"error\":{\"code\":\"BAD\",\"message\":\"nope\"}}");
    try{await WebApi.ReadItemsFeed(c.webApi+"/lobbies",CancellationToken.None);throw new Exception("ok:false accepted");}catch(InvalidDataException){}
    files["/api/web/v1/lobbies"]=B("!503{\"ok\":false,\"error\":{\"code\":\"UNAVAILABLE\",\"message\":\"down\"}}");
    try{await WebApi.ReadItemsFeed(c.webApi+"/lobbies",CancellationToken.None);throw new Exception("503 accepted");}catch(HttpStatusException ex){Check(ex.StatusCode==HttpStatusCode.ServiceUnavailable,"503 status");}
    foreach(var e in c.Endpoints()){
        if(e.Key=="status"||e.Key=="news"||e.Key=="lobbies"||e.Key=="results"||e.Key=="rankings")continue;
        Check((await Network.ReadFeed(e.Value,CancellationToken.None)).Length>0,e.Key);
    }
    Console.WriteLine("Passed: local health, TCP, STUN, /api/web/v1 status/changelog/rankings/results/lobbies, and optional community feeds");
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
    await TestV13(game,c);
    gate.Stop();server.Stop();
    Console.WriteLine("Passed: download, validation, dependencies, conflict protection, restart, uninstall, byte-identical list");
 }
 public static int Main(){
    try{Test().GetAwaiter().GetResult();return 0;}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
}
}
