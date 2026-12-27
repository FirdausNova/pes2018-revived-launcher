using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
namespace Revived {
internal sealed class Finding {
    public string name,title,state,version;
    public bool repairable;
    internal Pack Installed;
    internal string Original;
}
internal sealed partial class PatchManager {
    static string FileHash(string path){
        NoLink(path);
        using var f=File.OpenRead(path);
        return Digest(f,true);
    }
    static Receipt CheckIndex(string dir){
        NoLink(dir);
        var state=ReadState(dir);
        if(state.packs.Count==0)return state;
        string path=Path.Combine(dir,"DpFileList.bin");NoLink(path);
        if(new FileInfo(path).Length!=3080||state.listHash!=FileHash(path))throw new IOException("Daftar CPK berubah. Perubahan manual dipertahankan.");
        var list=DpList.Names(File.ReadAllBytes(path));
        if(state.packs.Any(p=>!list.Contains(p.name,StringComparer.OrdinalIgnoreCase)))throw new IOException("Catatan paket tidak sesuai.");
        return state;
    }
    internal Finding[] Inspect(string folder,CancellationToken token){
        NoLink(folder);
        string dir=Path.Combine(folder,"download");
        var state=CheckIndex(dir);
        return state.packs.Select(p=>{
            token.ThrowIfCancellationRequested();
            string file=Path.Combine(dir,p.name);
            var row=new Finding{name=p.name,title=p.Label,version=p.version,Installed=p,state="valid"};
            if(!File.Exists(file))row.state="missing";
            else{
                try{Verify(file,p);}
                catch(InvalidDataException){row.state="changed";row.Original=FileHash(file);}
            }
            if(row.state!="valid"){
                row.repairable=available.TryGetValue(p.name,out var online)&&online.Digest==p.Digest&&online.size==p.size;
                if(!row.repairable&&File.Exists(Cache(p))){
                    try{Verify(Cache(p),p);row.repairable=true;}catch(InvalidDataException){}
                }
            }
            return row;
        }).ToArray();
    }
    internal async Task Repair(string folder,Finding row,IProgress<long> progress,CancellationToken token,Action applying){
        var p=row.Installed;
        if(!row.repairable||row.state=="valid")throw new IOException("Versi asli tidak tersedia.");
        bool valid=false;
        if(File.Exists(Cache(p))){
            try{await Task.Run(()=>Verify(Cache(p),p),token);valid=true;}catch(InvalidDataException){}
        }
        if(!valid){
            if(!available.TryGetValue(p.name,out var src)||src.Digest!=p.Digest||src.size!=p.size)
                throw new IOException("Rilis asli tidak ada di katalog.");
            await Fetch(src,progress,token);
        }
        token.ThrowIfCancellationRequested();applying?.Invoke();
        await Task.Run(()=>{
            string dir=Path.Combine(folder,"download"),file=Path.Combine(dir,p.name);
            NoLink(folder);NoLink(dir);
            var tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".part");
            try{
                Space(dir,p.size);File.Copy(Cache(p),tmp);Verify(tmp,p);
                var record=CheckIndex(dir);
                if(!record.packs.Any(x=>x.name==p.name&&x.Digest==p.Digest))throw new IOException("Paket berubah. Periksa ulang.");
                if(File.Exists(file)?FileHash(file)!=row.Original:row.Original!=null)throw new IOException("File berubah setelah diperiksa.");
                if(Process.GetProcessesByName("PES2018").Length>0)throw new IOException("Tutup PES 2018 lebih dulu.");
                var root=Path.Combine(dir,".revived-backups");
                string backup=null;
                if(row.Original==null)File.Move(tmp,file);
                else{
                    Directory.CreateDirectory(root);NoLink(root);
                    backup=Path.Combine(root,"repair-"+Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(backup);
                    File.Replace(tmp,file,Path.Combine(backup,p.name));
                }
                TrimBackups(root,record,backup,p.name);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        },token);
    }
}
}
