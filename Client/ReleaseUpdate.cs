using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace Revived {
internal sealed class ReleaseInfo {
    public string minimum_version{get;set;}
    public string latest_version{get;set;}
    public string download_url{get;set;}
    public long size{get;set;}
    public string sha256{get;set;}
    public string signature{get;set;}
    public string[] changelog{get;set;}
    internal static readonly Version Current=Assembly.GetExecutingAssembly().GetName().Version;
    internal static Version Parse(string s){
        if(!Regex.IsMatch(s??"","^[0-9]{1,5}\\.[0-9]{1,5}\\.[0-9]{1,5}(\\.[0-9]{1,5})?$"))
            throw new InvalidDataException("Format versi tidak valid.");
        var v=new Version(s);
        return new Version(v.Major,v.Minor,v.Build,Math.Max(0,v.Revision));
    }
    internal Version Latest=>Parse(latest_version);
    internal bool Mandatory=>Current<Parse(minimum_version);
    internal bool Newer=>Current<Latest;
    internal void Validate(){
        if(Parse(minimum_version)>Latest||changelog?.Length>50||changelog?.Any(x=>x==null||x.Length>500)==true)
            throw new InvalidDataException("Aturan versi tidak valid.");
        if(Newer){
            if(!Uri.TryCreate(download_url,UriKind.Absolute,out var u)||u.UserInfo!=""||u.Fragment!=""||
               !(u.Scheme=="https"||u.Scheme=="http"&&u.IsLoopback)||size<4096||size>256L*1024*1024||
               !Regex.IsMatch(sha256??"","^[A-Fa-f0-9]{64}$")||Convert.FromBase64String(signature??"").Length!=384)
                throw new InvalidDataException("Metadata rilis tidak lengkap.");
        }
    }
}
internal sealed class PolicyCache {
    public long checkedUtc{get;set;}
    public ReleaseInfo release{get;set;}
    public string endpoint{get;set;}
    internal bool Fresh(string url,DateTime now){
        long age=now.Ticks-checkedUtc;
        return endpoint==url&&checkedUtc>0&&age>=0&&age<TimeSpan.TicksPerDay;
    }
    internal static async Task<PolicyCache> Load(string url,string dir,CancellationToken token){
        using var sha=SHA256.Create();
        var key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(url))).Replace("-","");
        string path=Path.Combine(dir,"version-"+key+".json");
        try{
            var info=Program.Json.Deserialize<ReleaseInfo>(await Network.ReadJson(url,token,5));
            info.Validate();
            var c=new PolicyCache{checkedUtc=DateTime.UtcNow.Ticks,release=info,endpoint=url};
            try{PatchManager.Atomic(path,Encoding.UTF8.GetBytes(Program.Json.Serialize(c)));}catch(IOException){}
            return c;
        }catch(Exception)when(!token.IsCancellationRequested){
            try{
                var c=Program.Json.Deserialize<PolicyCache>(File.ReadAllText(path));
                if(!c.Fresh(url,DateTime.UtcNow))return null;
                c.release.Validate();c.Cached=true;return c;
            }catch{return null;}
        }
    }
    internal bool Cached;
}
internal static class ReleaseUpdate {
    static string BaseDir=>AppDomain.CurrentDomain.BaseDirectory;
    const string FileName="Revived.Connect.exe";
    static string Target=>Path.Combine(BaseDir,FileName);
    static string Prefix(Guid id)=>Path.Combine(BaseDir,"Revived.Update-"+id.ToString("N"));
    static string ReadyEvent(Guid id)=>@"Local\Revived.Ready."+id.ToString("N");
    internal static Guid Arrival;
    internal static void Ready(){
        if(Arrival==Guid.Empty)return;
        try{using var ack=EventWaitHandle.OpenExisting(ReadyEvent(Arrival));ack.Set();}catch(WaitHandleCannotBeOpenedException){}
    }
    internal static void Verify(string file,ReleaseInfo r,string publicXml,Version current){
        if(r.Latest<=current||new FileInfo(file).Length!=r.size)throw new InvalidDataException("Versi atau ukuran EXE tidak sesuai.");
        using var reader=File.OpenRead(file);
        using var sha=SHA256.Create();
        var digest=sha.ComputeHash(reader);
        using var rsa=RSA.Create();rsa.FromXmlString(publicXml);
        if(!string.Equals(BitConverter.ToString(digest).Replace("-",""),r.sha256,StringComparison.OrdinalIgnoreCase)
            ||!rsa.VerifyHash(digest,Convert.FromBase64String(r.signature),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))
            throw new InvalidDataException("Penerbit atau isi rilis tidak cocok.");
        var asm=AssemblyName.GetAssemblyName(file);
        if(asm.Name!="Revived.Connect"||asm.Version!=r.Latest||ReleaseInfo.Parse(FileVersionInfo.GetVersionInfo(file).FileVersion)!=r.Latest)
            throw new InvalidDataException("Identitas EXE tidak cocok.");
    }
    internal static async Task Prepare(ReleaseInfo info,IProgress<long> progress,CancellationToken token){
        info.Validate();
        if(!info.Newer||!Target.Equals(Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Gunakan nama Revived.Connect.exe untuk memperbarui launcher.");
        var id=Guid.NewGuid();var prefix=Prefix(id);
        string staged=prefix+".new",helper=prefix+".exe",metadata=prefix+".json";
        try{
            using(var response=await Network.Http.GetAsync(info.download_url,System.Net.Http.HttpCompletionOption.ResponseHeadersRead,token)){
                if(response.StatusCode!=HttpStatusCode.OK||response.Content.Headers.ContentLength.HasValue&&response.Content.Headers.ContentLength!=info.size)
                    throw new IOException("Unduhan EXE tidak tersedia.");
                using var stream=await response.Content.ReadAsStreamAsync();
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
                using var stop=deadline.Token.Register(stream.Dispose);
                using var output=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true);
                long n=0;var buffer=new byte[131072];int last=-1;
                while(n<info.size){
                    deadline.CancelAfter(30000);
                    int count=await stream.ReadAsync(buffer,0,buffer.Length,deadline.Token);
                    if(count<=0||n+count>info.size)throw new InvalidDataException("Unduhan EXE terputus.");
                    await output.WriteAsync(buffer,0,count,token);n+=count;
                    int pct=(int)(100*n/info.size);
                    if(pct!=last){progress.Report(n);last=pct;}
                }
                output.Flush(true);
            }
            await Task.Run(()=>Verify(staged,info,Program.Read("Publisher.xml"),ReleaseInfo.Current),token);
            token.ThrowIfCancellationRequested();
            File.Copy(Target,helper);
            File.WriteAllText(metadata,Program.Json.Serialize(info));
            Process.Start(new ProcessStartInfo(helper,"--apply-release "+id.ToString("N")+" "+Process.GetCurrentProcess().Id){UseShellExecute=false,WorkingDirectory=BaseDir});
        }catch{
            foreach(var f in new[]{staged,helper,metadata})if(File.Exists(f))File.Delete(f);
            throw;
        }
    }
    internal static bool Swap(string target,string staged,string backup,Func<bool> start){
        File.Replace(staged,target,backup);
        bool ready=false;
        try{ready=start();return ready;}
        finally{if(!ready)File.Replace(backup,target,staged);}
    }
    // Only run a copy of this build in its own directory, with a fixed target name.
    internal static int Apply(string[] args){
        if(args.Length!=3||!Guid.TryParseExact(args[1],"N",out var id)||!int.TryParse(args[2],out var pid))return 2;
        string prefix=Prefix(id);
        if(!string.Equals(Application.ExecutablePath,prefix+".exe",StringComparison.OrdinalIgnoreCase))return 2;
        string staged=prefix+".new",metadata=prefix+".json",backup=prefix+".bak";
        bool matched=false;
        try{
            using(var me=SHA256.Create()){
                if(!me.ComputeHash(File.ReadAllBytes(Target)).SequenceEqual(me.ComputeHash(File.ReadAllBytes(Application.ExecutablePath))))return 2;
            }
            try{using var proc=Process.GetProcessById(pid);if(!proc.WaitForExit(20000))return 3;}catch(ArgumentException){}
            matched=true;
            var r=Program.Json.Deserialize<ReleaseInfo>(File.ReadAllText(metadata));
            r.Validate();Verify(staged,r,Program.Read("Publisher.xml"),ReleaseInfo.Current);
            using var evt=new EventWaitHandle(false,EventResetMode.ManualReset,ReadyEvent(id));
            bool success=Swap(Target,staged,backup,()=>{
                using var child=Process.Start(new ProcessStartInfo(Target,"--updated "+id.ToString("N")){UseShellExecute=false,WorkingDirectory=BaseDir});
                for(int i=0;i<180;i++){
                    if(child.HasExited)return false;
                    if(evt.WaitOne(250))return !child.WaitForExit(1000);
                }
                if(!child.HasExited){child.CloseMainWindow();if(!child.WaitForExit(4000)){child.Kill();child.WaitForExit(5000);}}
                return false;
            });
            if(!success)throw new IOException("Launcher baru gagal dibuka. Versi lama dipulihkan.");
            return 0;
        }catch(Exception ex){
            MessageBox.Show("Update gagal. "+ex.Message,"Revived Connect");
            if(matched&&File.Exists(Target)&&!File.Exists(backup))Process.Start(new ProcessStartInfo(Target){UseShellExecute=false});
            return 4;
        }finally{
            foreach(var f in new[]{metadata,staged})try{if(File.Exists(f))File.Delete(f);}catch(IOException){}
        }
    }
}
}
