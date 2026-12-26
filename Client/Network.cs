using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Revived {
internal sealed class Config {
    public string server{get;set;} public string portal{get;set;} public string webApi{get;set;} public string community{get;set;} public string news{get;set;} public string manifest{get;set;}
    public int gatePort{get;set;} public int httpPort{get;set;} public int stunPort{get;set;} public int relayPort{get;set;}
    public string launcherVersion{get;set;}
    public string[] externalHosts{get;set;}
    public bool requireCatalogForOnline{get;set;}
    public bool HasCommunity=>!string.IsNullOrWhiteSpace(community);
    public string Health=>"http://"+server+":"+httpPort+"/health";
    public static Config Load(){
        var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Revived.json");
        var c=Program.Json.Deserialize<Config>(File.Exists(path)?File.ReadAllText(path):Program.Read("Revived.json"));
        if(!IPAddress.TryParse(c.server,out var ip)||ip.AddressFamily!=AddressFamily.InterNetwork||ip.ToString()!=c.server||
            ip.GetAddressBytes()[0]==0||ip.GetAddressBytes()[0]>=224||
            new[]{c.gatePort,c.httpPort,c.stunPort,c.relayPort}.Any(n=>n<1||n>65535))
            throw new InvalidDataException("Alamat atau port di Revived.json tidak valid.");
        if(string.IsNullOrWhiteSpace(c.webApi))c.webApi="http://"+c.server+":"+c.httpPort+"/api/web/v1";
        if(string.IsNullOrWhiteSpace(c.launcherVersion))c.launcherVersion=c.webApi.TrimEnd('/')+"/launcher";
        if(string.IsNullOrWhiteSpace(c.news))c.news=c.webApi.TrimEnd('/')+"/changelog";
        if(string.IsNullOrWhiteSpace(c.manifest))c.manifest="http://"+c.server+":"+c.httpPort+"/dlc/patch_manifest.json";
        var urls=new List<string>{c.portal,c.webApi,c.news,c.manifest,c.launcherVersion};
        if(c.HasCommunity)urls.Add(c.community);
        foreach(string addr in urls)
            if(!Uri.TryCreate(addr,UriKind.Absolute,out var u)||(u.Scheme!="http"&&u.Scheme!="https")||u.UserInfo!=""||u.Fragment!="")
                throw new InvalidDataException("Periksa URL di Revived.json.");
        return c;
    }
    public Dictionary<string,string> Endpoints(){
        string api=webApi.TrimEnd('/');
        var map=new Dictionary<string,string>{
            {"status",api+"/status"},
            {"news",news},
            {"lobbies",api+"/lobbies"},
            {"results",api+"/results"},
            {"rankings",api+"/rankings"}
        };
        if(HasCommunity){
            foreach(var key in "live leaderboards competitions".Split(' '))map[key]=community.TrimEnd('/')+"/"+key;
            foreach(var key in new[]{"pvp","vscom"})map[key]=community.TrimEnd('/')+"/myclub/"+key;
        }
        return map;
    }
}
internal sealed class Status {
    public bool online,gate,stun;
    public long ms;
    public int routes;
}
internal static class Network {
    internal static readonly HttpClient Http=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,UseProxy=false,AutomaticDecompression=DecompressionMethods.None}){Timeout=TimeSpan.FromSeconds(15)};
    static readonly string HostPath=Path.Combine(Environment.SystemDirectory,@"drivers\etc\hosts");
    static readonly string[] Domains=Regex.Matches(Program.Read("HostsBackend.ps1").Split('\n')[2],"'([^']+)'").Cast<Match>().Select(x=>x.Groups[1].Value).ToArray();
    static Network(){ServicePointManager.DefaultConnectionLimit=16;}
    public static async Task<string> ReadJson(string url,CancellationToken token,int seconds=6){
        using var c=CancellationTokenSource.CreateLinkedTokenSource(token); c.CancelAfter(seconds*1000);
        using var res=await Http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,c.Token).ConfigureAwait(false);
        if(res.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException("HTTP "+(int)res.StatusCode);
        using var stream=await res.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using var reg=c.Token.Register(stream.Dispose);
        using var mem=new MemoryStream();
        byte[] buf=new byte[16384];int n;
        while((n=await stream.ReadAsync(buf,0,buf.Length,c.Token).ConfigureAwait(false))>0){
            if(mem.Length+n>1048576)throw new InvalidDataException("JSON melebihi 1 MiB.");
            mem.Write(buf,0,n);
        }
        return new UTF8Encoding(false,true).GetString(mem.ToArray()).TrimStart('\uFEFF');
    }
    public static async Task<object[]> ReadFeed(string url,CancellationToken token){
        var doc=Program.Json.DeserializeObject(await ReadJson(url,token).ConfigureAwait(false)) as Dictionary<string,object>;
        if(doc==null||!doc.TryGetValue("items",out object rows)||!(rows is object[] list)||list.Any(item=>!(item is Dictionary<string,object>)))return null;
        return list.Take(500).ToArray();
    }
    public static bool HasBackup(){
        try{
            var file=Path.Combine(Path.GetDirectoryName(HostPath),"R18Connect-backups","LastChange.json");
            var d=Program.Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(file));
            return !(bool)d["Restored"];
        }catch{return false;}
    }
    internal static int Routes(string hosts,string server){
        var seen=Domains.ToDictionary(x=>x,x=>new List<string>(),StringComparer.OrdinalIgnoreCase);
        foreach(string line in hosts.Split('\n')){
            var words=Regex.Split(line.Split('#')[0].Trim(),@"\s+");
            if(words.Length<2)continue;
            foreach(var word in words.Skip(1))if(seen.TryGetValue(word.TrimEnd('.'),out var l))l.Add(words[0]);
        }
        return seen.Values.Count(v=>v.Count==1&&v[0]==server);
    }
    internal static async Task<Status> Probe(Config c){
        var result=new Status();
        try{result.routes=Routes(File.ReadAllText(HostPath),c.server);}catch{result.routes=-1;}
        var gate=Gate(c);var stun=Stun(c);
        try{
            var clock=Stopwatch.StartNew();
            var reply=await ReadJson(c.Health,CancellationToken.None,3);
            result.ms=clock.ElapsedMilliseconds;
            var h=Program.Json.Deserialize<Dictionary<string,object>>(reply);
            result.online=(string)h["status"]=="ok"&&(string)h["game"]=="PES2018";
        }catch{}
        result.gate=await gate;result.stun=await stun;
        return result;
    }
    static async Task<bool> Gate(Config c){
        try{
            using var tcp=new TcpClient();
            var t=tcp.ConnectAsync(IPAddress.Parse(c.server),c.gatePort);
            if(await Task.WhenAny(t,Task.Delay(2000))!=t)return false;
            await t;return tcp.Connected;
        }catch{return false;}
    }
    static async Task<bool> Stun(Config c){
        try{
            using var udp=new UdpClient();
            udp.Connect(IPAddress.Parse(c.server),c.stunPort);
            var req=new byte[]{0,1,0,0,0x21,0x12,0xa4,0x42}.Concat(Guid.NewGuid().ToByteArray().Take(12)).ToArray();
            await udp.SendAsync(req,req.Length);
            var t=udp.ReceiveAsync();
            if(await Task.WhenAny(t,Task.Delay(1700))!=t)return false;
            var b=(await t).Buffer;
            return b.Length>=20&&b[0]==1&&b[1]==1&&b.Skip(4).Take(16).SequenceEqual(req.Skip(4));
        }catch{return false;}
    }
    internal static void Change(Config cfg,bool restore){
        string script=Program.Read("HostsBackend.ps1").Replace("'127.0.0.1'","'"+cfg.server+"'")+@"
foreach ($p in @($script:SystemHosts,$script:BackupRoot)) {
 if ((Test-Path -LiteralPath $p) -and ((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {exit 5}
}
try {
 "+(restore?"$null=Invoke-HostsRestore":"$null=Invoke-HostsUpdate")+@"
 & (Join-Path ([Environment]::SystemDirectory) 'ipconfig.exe') /flushdns | Out-Null
 exit 0
} catch {
 if ($_.Exception.Message -like '*edited since connecting*') {exit 3}
 exit 5
}";
        using var buf=new MemoryStream();
        using(var zip=new GZipStream(buf,CompressionMode.Compress,true)){
            var bytes=Encoding.UTF8.GetBytes(script);
            zip.Write(bytes,0,bytes.Length);
        }
        string wrapper="$z=[IO.MemoryStream]::new([Convert]::FromBase64String('"+Convert.ToBase64String(buf.ToArray())+"'));$r=[IO.StreamReader]::new([IO.Compression.GZipStream]::new($z,[IO.Compression.CompressionMode]::Decompress));& ([scriptblock]::Create($r.ReadToEnd()))";
        var options=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(wrapper))){
            UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden};
        using var proc=Process.Start(options);proc.WaitForExit();
        if(proc.ExitCode==3)throw new IOException("HOSTS berubah setelah Connect. Pemulihan dibatalkan agar entri lain tetap aman.");
        if(proc.ExitCode!=0)throw new IOException("HOSTS gagal diperbarui. Periksa izin administrator dan cadangan.");
    }
}
}

