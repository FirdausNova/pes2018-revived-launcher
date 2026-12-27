using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Forms;
namespace Revived {
internal sealed class PendingJob {
    public string command,folder,state;
    public string waiting;
    public Pack[] files;
    public string[] originals;
    public int completed;
    internal static PendingJob Read(string path){
        if(!File.Exists(path))return null;
        if(new FileInfo(path).Length>2097152)throw new InvalidDataException();
        var job=Program.Json.Deserialize<PendingJob>(File.ReadAllText(path));
        if(job==null||!new[]{"required","download","replace","update","repair"}.Contains(job.command)||
            !new[]{"active","paused","retry"}.Contains(job.state)||job.files==null||job.files.Length==0||job.files.Length>128||
            job.completed<0||job.completed>=job.files.Length)throw new InvalidDataException();
        foreach(var pack in job.files)pack.Validate();
        return job;
    }
    internal void Save(string path,string status){
        state=status;PatchManager.Atomic(path,Encoding.UTF8.GetBytes(Program.Json.Serialize(this)));
    }
    internal bool PauseForReview(string path,LocalPack row,bool manualResume){
        string warning=row.conflict?"conflict":row.duplicates.Length>0?"duplicate":null;
        bool review=manualResume&&waiting==warning;
        waiting=warning;
        if(warning==null)return false;
        Save(path,"paused");
        return command=="required"&&!review;
    }
    internal static bool Same(Pack a,Pack b)=>a.name==b.name&&a.Digest==b.Digest&&a.size==b.size&&a.exe_ver==b.exe_ver&&
        a.dp_ver==b.dp_ver&&a.order==b.order&&a.requires.SequenceEqual(b.requires,StringComparer.OrdinalIgnoreCase);
    internal static Pack Snapshot(Pack p){
        var item=p.Copy();item.url=null;item.mirrors=null;item.description=null;item.changelog=null;return item;
    }
}
internal partial class Shell {
    readonly string jobPath=Path.Combine(Program.Data,"transfer-v13.json");
    PendingJob job;
    Finding[] findings;
    PolicyCache policy;
    bool initializing=true;
    bool closing,committing,updating,versionBusy;
    string stopReason;
    async Task CheckVersion(){
        if(versionBusy)return;
        versionBusy=true;
        try{
            policy=await PolicyCache.Load(cfg.launcherVersion,Program.Data,lifetime.Token);
            var r=policy?.release;
            Send("release",new{known=r!=null,mandatory=r?.Mandatory??false,newer=r?.Newer??false,latest=r?.latest_version,
                cached=policy?.Cached??false,notes=r?.changelog});
        }finally{versionBusy=false;}
    }
    async Task UpgradeLauncher(){
        if(versionBusy||updating||transfer!=null)return;
        preparing=true;
        try{
            await CheckVersion();
            var r=policy?.release;
            if(r==null||!r.Newer){Notify("Tidak ada versi baru yang dapat diperiksa.");return;}
            var changes=string.Join("\n",(r.changelog??Array.Empty<string>()).Take(6));
            if(!Confirm("Update Revived Connect ke "+r.latest_version+"?\n"+changes+"\n\nLauncher akan dibuka kembali. Pengaturan dan antrean tetap tersimpan."))return;
            using var cancel=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            transfer=cancel;updating=true;
            void Report(long n){
                if(transfer==cancel)Send("progress",new{id="@exe",title="Revived Connect "+r.latest_version,phase=n==r.size?"verify":"launcher",bytes=n,total=r.size,value=n*100/r.size,count=1,number=1});
            }
            Report(0);
            await ReleaseUpdate.Prepare(r,new Progress<long>(Report),cancel.Token);
            closing=true;
        }finally{
            transfer=null;updating=false;preparing=false;
            if(closing)Close();else ShowStored();
        }
    }
    void ShowStored(){
        if(job==null){Send("progress",null);return;}
        var p=job.files[job.completed];var bytes=patches.Received(p);
        Send("progress",new{id=p.name,title=p.Label,bytes,total=p.size,value=bytes*100/p.size,number=job.completed+1,count=job.files.Length,
            waiting=job.waiting,phase=job.state=="paused"?"paused":"retry"});
    }
    void DropJob(bool discard){
        if(job!=null&&discard)foreach(var p in job.files.Skip(job.completed))patches.Discard(p);
        if(File.Exists(jobPath))File.Delete(jobPath);
        job=null;Send("progress",null);
    }
    void StopJob(bool discard){
        if(job==null||committing||updating)return;
        var original=job;
        if(discard&&!Confirm("Batalkan antrean dan hapus unduhan parsial? Paket terpasang tetap disimpan."))return;
        if(job!=original||committing)return;
        if(transfer==null){if(discard)DropJob(true);return;}
        stopReason=discard?"cancel":"paused";
        job.Save(jobPath,"paused");
        transfer.Cancel();
    }
    async Task InspectGame(){
        if(!Found){Notify("Pilih PES2018.exe dulu.");return;}
        changing=true;Send("busy",true);
        try{
            findings=await Task.Run(()=>patches.Inspect(folder,lifetime.Token));
            Send("scan",findings);
        }finally{changing=false;Send("busy",false);}
    }
    async Task Transfer(string command,string id,bool resume=false){
        bool required=command=="required",update=command=="update",repair=command=="repair";
        Pack[] plan;Finding[] selected=null;
        preparing=true;
        try{
            if(!Found)throw new IOException("Pilih folder game dulu.");
            PatchManager.CheckGameClosed();
            if(resume&&folder!=job.folder)throw new IOException("Folder game berubah. Batalkan antrean lama.");
            if((required||resume)&&!await RefreshPacks())throw new IOException("Katalog belum tersedia. Coba lagi nanti.");
            if(required)plan=patches.RequiredPlan(folder);
            else if(repair){
                if(resume){
                    findings=await Task.Run(()=>patches.Inspect(folder,lifetime.Token));
                    var remaining=job.files.Skip(job.completed).ToArray();
                    selected=remaining.Select(p=>findings.Single(x=>x.name==p.name)).Where(x=>x.state!="valid").ToArray();
                }else{
                    if(findings==null)throw new IOException("Periksa paket dahulu.");
                    var ids=id.Split(',');
                    selected=findings.Where(x=>ids.Contains(x.name)).ToArray();
                }
                if(selected.Any(x=>!x.repairable))throw new IOException("Paket tidak dapat dipulihkan dari sumber saat ini.");
                plan=selected.Select(x=>x.Installed).ToArray();
            }else{
                plan=new[]{patches.Get(id)};
                if(update&&!resume)patches.UpdateTitle(id);
            }
            if(plan.Length==0){
                if(resume)DropJob(false);
                Notify("Semua paket sudah sesuai.");return;
            }
            bool same=resume&&job.files.Length-job.completed==plan.Length&&plan.Select((p,i)=>
                PendingJob.Same(p,job.files[job.completed+i])&&(!repair||selected[i].Original==job.originals[job.completed+i])).All(x=>x);
            if(!same&&(command!="download"&&command!="replace"||resume)){
                string names=string.Join("\n",plan.Take(8).Select(p=>"• "+p.Label+" "+p.version));
                if(plan.Length>8)names+="\n+ "+(plan.Length-8)+" paket lain";
                string action=repair?"Pulihkan":command=="download"?"Unduh":"Unduh dan pasang";
                if(!Confirm((resume?"Isi antrean berubah.\n":"")+action+" "+plan.Length+" paket?\n\n"+names+"\n\n"+folder+
                    (command=="download"?"":"\nTutup game lebih dulu. File yang diganti akan dicadangkan."))){
                    if(resume){job.Save(jobPath,"paused");ShowStored();}return;
                }
            }
            if(!same)job=new PendingJob{command=command,folder=folder,files=plan.Select(PendingJob.Snapshot).ToArray(),originals=selected?.Select(x=>x.Original).ToArray()};
            if(job.waiting==null)job.Save(jobPath,"active");
        }finally{preparing=false;}
        using var cancel=new CancellationTokenSource();
        transfer=cancel;stopReason=null;
        try{
            for(int i=0;i<plan.Length;i++){
                cancel.Token.ThrowIfCancellationRequested();
                var pack=plan[i];int number=job.completed+1;
                bool finished=false;committing=false;
                var watch=Stopwatch.StartNew();long baseline=patches.Received(pack),last=baseline;
                void Report(long bytes){
                    if(finished||transfer!=cancel)return;
                    if(bytes<last){watch.Restart();baseline=bytes;}
                    last=bytes;
                    double seconds=watch.Elapsed.TotalSeconds;
                    long rate=seconds<1||bytes<=baseline?0:(long)((bytes-baseline)/seconds);
                    long eta=rate==0?0:(long)Math.Ceiling((pack.size-bytes)/(double)rate);
                    Send("progress",new{id=pack.name,title=pack.Label,bytes,total=pack.size,number,count=job.files.Length,rate,eta,
                        value=(int)(bytes*100/pack.size),phase=committing?"install":bytes==pack.size?"verify":"download"});
                }
                void Apply(){committing=true;Report(pack.size);}
                var progress=new Progress<long>(bytes=>{if(!committing)Report(bytes);});
                Report(baseline);
                try{
                    if(repair)await patches.Repair(folder,selected[i],progress,cancel.Token,Apply);
                    else{
                        var row=await Task.Run(()=>patches.CheckLocal(folder,pack,cancel.Token),cancel.Token);
                        if(job.PauseForReview(jobPath,row,resume&&i==0&&job.state=="paused"))return;
                        if(job.waiting!=null){
                            if(row.duplicates.Length>0&&!await AskLocal("Duplikat ditemukan. Lanjutkan?",string.Join("\n",row.duplicates))){
                                if(!required)DropJob(false);
                                return;
                            }
                            if(row.conflict&&!await AskLocal("Timpa file ini? File lama akan dicadangkan.",pack.name)){
                                if(!required)DropJob(false);
                                return;
                            }
                        }
                        cancel.Token.ThrowIfCancellationRequested();
                        job.waiting=null;
                        if(job.state!="active")job.Save(jobPath,"active");
                        if(required||update||command=="replace")
                            await patches.EnsureInstalled(folder,pack.name,progress,cancel.Token,update,Apply,row.conflict?row:null);
                        else if(row.identical||row.conflict){DropJob(false);return;}
                        else await patches.Download(pack.name,progress,cancel.Token);
                    }
                }finally{finished=true;committing=false;}
                job.completed++;
                if(job.completed<job.files.Length){job.Save(jobPath,"active");Packages();}
            }
            DropJob(false);findings=null;Send("scan",null);
            Notify(repair?"Paket pilihan sudah dipulihkan.":command=="download"?"Unduhan terverifikasi. Pilih Pasang.":"Paket berhasil dipasang.");
        }catch(Exception)when(cancel.IsCancellationRequested){
            if(stopReason=="cancel")DropJob(true);
            else job.Save(jobPath,closing?"active":"paused");
        }catch(RepairNeededException){
            DropJob(false);throw;
        }catch{
            if(job!=null)job.Save(jobPath,"retry");
            throw;
        }finally{transfer=null;ShowStored();Packages();if(closing)Close();}
    }
    async Task Resume(){
        if(job==null)return;
        try{await Transfer(job.command,job.files[job.completed].name,true);}
        catch{if(job!=null&&job.state=="active")job.Save(jobPath,"retry");ShowStored();throw;}
    }
    async Task InitSession(){
        Game();ReleaseUpdate.Ready();
        var feeds=Feeds();var state=Check();
        try{await Task.WhenAll(CheckVersion(),RefreshPacks());}
        finally{initializing=false;}
        if(lifetime.IsCancellationRequested)return;
        try{job=PendingJob.Read(jobPath);}
        catch{Notify("Catatan unduhan tidak valid. Mulai unduhan baru.");}
        if(job!=null){
            if(job.state=="active"&&policy?.release.Mandatory!=true&&Process.GetProcessesByName("PES2018").Length==0)await Resume();
            else ShowStored();
        }
        await Task.WhenAll(feeds,state);
    }
}
}
