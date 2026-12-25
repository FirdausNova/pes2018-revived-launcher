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
 static async Task TestV13(string game,Config cfg){
    var h=new TcpListener(IPAddress.Loopback,0);h.Start();
    var url="http://127.0.0.1:"+((IPEndPoint)h.LocalEndpoint).Port;
    cfg.manifest=url+"/catalog";cfg.launcherVersion=url+"/api/web/v1/launcher";
    byte[] body=B("CPK 123456789abc");int from=body.Length*3/4;
    var pack=new Pack{name="resume.cpk",sha256=Sum(body),size=body.Length,url="/source",mirrors=new[]{"/backup"},requires=Array.Empty<string>()};
    var requests=new List<string>();
    string mode="mirror";var catalog=new Catalog{format=1,files=new[]{pack}};
    async Task ServeRange(){
     while(true){
      using var peer=await h.AcceptTcpClientAsync();
      try{
       using var stream=peer.GetStream();
       using var input=new StreamReader(stream);
       var req=await input.ReadLineAsync();if(req==null)continue;
       string path=req.Split(' ')[1],header,range="";
       while(!string.IsNullOrEmpty(header=await input.ReadLineAsync()))if(header.StartsWith("Range:",StringComparison.OrdinalIgnoreCase))range=header.Split('=')[1];
       requests.Add(path+range);
       byte[] chunk=body;string status="200 OK",extra="";
       if(path=="/catalog")chunk=B(Program.Json.Serialize(catalog));
       else if(path.StartsWith("/api/web/v1/launcher")){
          if(mode=="503"){status="503 Service Unavailable";chunk=B("{\"ok\":false,\"error\":{\"code\":\"LAUNCHER_META_UNAVAILABLE\",\"message\":\"Unavailable\"}}");}
          else if(mode=="invalid"){chunk=B("{}");}
          else{chunk=B("{\"ok\":true,\"release\":{\"minimum_version\":\"1.2.9\",\"latest_version\":\"1.3.0\"},\"patch_catalog\":{\"available\":false,\"package_count\":0}}");}
       }
       else if(path=="/source"&&range!=""&&mode=="416"){chunk=Array.Empty<byte>();status="416 Range Not Satisfiable";}
       else if(path=="/backup"&&range!=""&&mode!="full"){
          status="206 Partial Content";chunk=body.Skip(from).ToArray();
          extra="Content-Range: bytes "+(mode=="mismatch"?0:from)+"-"+(body.Length-1)+"/"+body.Length+"\r\n";
       }
       var head=B("HTTP/1.1 "+status+"\r\n"+extra+"Content-Length: "+chunk.Length+"\r\nConnection: close\r\n\r\n");
       await stream.WriteAsync(head,0,head.Length);
       if(mode=="cut"&&path=="/source"){mode="mirror";await stream.WriteAsync(body,0,from);continue;}
       await stream.WriteAsync(chunk,0,chunk.Length);
      }catch(IOException){}
     }
    }
    var server=ServeRange();
    var token=CancellationToken.None;
    var manager=new PatchManager(cfg,game);
    await manager.Refresh(token);
    var jobfile=Path.Combine(game,"job.json");
    var job=new PendingJob{command="download",files=new[]{PendingJob.Snapshot(pack)},folder=game};
    job.Save(jobfile,"paused");
    Check(PendingJob.Read(jobfile).state=="paused","Pause persisted");
    job.Save(jobfile,"active");
    var reloaded=PendingJob.Read(jobfile);
    Check(reloaded.state=="active"&&PendingJob.Same(reloaded.files[0],manager.Get(pack.name)),"Queue persisted");
    var changed=pack.Copy();changed.size++;
    Check(!PendingJob.Same(pack,changed),"Revision requires reconfirmation");
    foreach(var m in new[]{"mirror","416","full","mismatch","cut"}){
        mode=m;requests.Clear();
        File.WriteAllBytes(manager.Part(pack),body.Take(m=="cut"?0:from).ToArray());
        await manager.Download(pack.name,new Observer(),token);
        Check(requests.Contains("/backup"+from+"-"),"Mirror resume "+m+" "+string.Join(" ",requests));
        Check(requests.Contains("/source")==new[]{"full","mismatch","cut"}.Contains(m),"Full fallback "+m);
        Check(File.ReadAllBytes(Path.Combine(game,"Packages",pack.Digest+".cpk")).SequenceEqual(body),"Digest "+m);
    }
    Console.WriteLine("Passed: queue persistence, partial disconnect, 200, 206, 416, malformed Content-Range, mirror fallback at 75%");
    var instant=DateTime.UtcNow;
    var pc=await PolicyCache.Load(cfg.launcherVersion,game,token);
    Check(pc!=null&&!pc.release.Mandatory&&!pc.release.Newer&&!pc.Cached,"Version response");
    pc.checkedUtc=instant.Ticks;
    Check(pc.Fresh(cfg.launcherVersion,instant.AddMinutes(1439))&&!pc.Fresh(cfg.launcherVersion,instant.AddHours(24))&&!pc.Fresh("x",instant),"24h cache");
    mode="503";var stale503=await PolicyCache.Load(cfg.launcherVersion,game,token);
    Check(stale503!=null&&stale503.Cached,"503 falls back to fresh 24h cache");
    Check(await PolicyCache.Load(cfg.launcherVersion+"?uncached=1",game,token)==null,"503 without cache returns null (blocks online play)");
    mode="invalid";var stale=await PolicyCache.Load(cfg.launcherVersion,game,token);
    Check(stale!=null&&stale.Cached,"Policy fallback");
    Check(await PolicyCache.Load(cfg.launcherVersion+"-other",game,token)==null,"No cross endpoint cache");
    Check(await PolicyCache.Load("http://127.0.0.1:1/api/web/v1/launcher",game,token)==null,"Offline server handled gracefully");
    Check(ReleaseInfo.Parse("1.10.0")>ReleaseInfo.Parse("1.9.99")&&new ReleaseInfo{minimum_version="1.3.1"}.Mandatory,"numeric minimum");
    Refuse(()=>new ReleaseInfo{latest_version="1.3.0",minimum_version="1.4.0"}.Validate());
    Console.WriteLine("Passed: online gate, numeric version, invalid policy, cached rule at 23:59, expired at 24:00, endpoint isolation");
    var dir=Path.Combine(game,"download");var index=Path.Combine(dir,"DpFileList.bin");
    byte[] before=File.ReadAllBytes(index);
    var two=pack.Copy();two.name="second.cpk";catalog.files=new[]{pack,two};await manager.Refresh(token);
    manager.Apply(game,pack.name,false);manager.Apply(game,two.name,false);
    string a=Path.Combine(dir,pack.name),b=Path.Combine(dir,two.name);
    File.Delete(a);var edited=(byte[])body.Clone();edited[6]^=5;File.WriteAllBytes(b,edited);
    var scan=manager.Inspect(game,token);
    Check(scan[0].state=="missing"&&scan[1].state=="changed","Scan results");
    await manager.Repair(game,scan[0],new Observer(),token,null);
    Check(File.ReadAllBytes(b).SequenceEqual(edited),"Unselected file unchanged");
    await manager.Repair(game,scan[1],new Observer(),token,null);
    Check(manager.Inspect(game,token).All(x=>x.state=="valid"),"Repair");
    Check(Directory.GetFiles(Path.Combine(dir,".revived-backups"),two.name,SearchOption.AllDirectories).Any(f=>File.ReadAllBytes(f).SequenceEqual(edited)),"Repair backup");
    manager.Apply(game,two.name,true);manager.Apply(game,pack.name,true);
    Check(File.ReadAllBytes(index).SequenceEqual(before),"Index restored after repair");
    Console.WriteLine("Passed: missing file, same-size edit, selected repair only, backup and untouched custom rows");
    string binary=Path.GetFullPath("../Release/1.3.0/Revived.Connect.exe");
    var bytes=File.ReadAllBytes(binary);
    using(var key=new RSACryptoServiceProvider(3072)){
        key.PersistKeyInCsp=false;
        var info=new ReleaseInfo{size=bytes.Length,latest_version="1.3.0",minimum_version="1.2.0",sha256=Sum(bytes),signature=Convert.ToBase64String(key.SignData(bytes,"SHA256"))};
        var pub=key.ToXmlString(false);
        ReleaseUpdate.Verify(binary,info,pub,new Version(1,2,0));
        Refuse(()=>ReleaseUpdate.Verify(binary,info,Program.Read("Publisher.xml"),new Version(1,2,0)));
        Refuse(()=>ReleaseUpdate.Verify(binary,info,pub,new Version(1,3,0,0)));
    }
    string target=Path.Combine(game,"fake.exe"),stage=target+".new",backup=target+".bak";
    File.WriteAllText(target,"old");File.WriteAllText(stage,"new");
    using(var locked=File.Open(target,FileMode.Open,FileAccess.Read,FileShare.Read))
        Refuse(()=>ReleaseUpdate.Swap(target,stage,backup,()=>true));
    Check(!ReleaseUpdate.Swap(target,stage,backup,()=>false)&&File.ReadAllText(target)=="old","rollback");
    Check(ReleaseUpdate.Swap(target,stage,backup,()=>true)&&File.ReadAllText(target)=="new"&&File.ReadAllText(backup)=="old","new binary");
    Console.WriteLine("Passed: signed build, untrusted signer, downgrade, locked EXE, failed startup rollback, successful swap");
    h.Stop();
 }
}
}
