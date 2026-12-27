using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
namespace Revived {
internal sealed class RepairNeededException:IOException{
    internal RepairNeededException(string name):base(name+" hilang atau berubah. Buka Unduhan lalu pilih Verify & Repair."){}
}
internal sealed class Catalog {public int format{get;set;} public Pack[] files{get;set;} }
internal sealed class Pack {
    public string name{get;set;}
    public string title{get;set;}
    public string version{get;set;}
    public string category{get;set;}
    public string description{get;set;}
    public string changelog{get;set;}
    public bool required{get;set;}
    public int order{get;set;}
    public string md5{get;set;}
    public string sha256{get;set;}
    public string[] mirrors{get;set;}
    public string url{get;set;}
    public string[] requires{get;set;}
    public int dp_ver{get;set;}
    public int exe_ver{get;set;}
    public long size{get;set;}
    internal string Digest=>(sha256??md5).ToLowerInvariant();
    internal Pack Copy()=>(Pack)MemberwiseClone();
    internal string Label=>string.IsNullOrWhiteSpace(title)?name:title;
    internal void Validate(){
        if(name==null||!Regex.IsMatch(name,@"\A[A-Za-z0-9_][A-Za-z0-9_. -]{0,30}\.cpk\z",RegexOptions.IgnoreCase)||
           Regex.IsMatch(name,@"^(dt80_|LIVE|(?:CON|PRN|NUL|AUX|COM[1-9]|LPT[1-9])\.)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
            throw new InvalidDataException("Nama CPK tidak didukung.");
        if(string.IsNullOrWhiteSpace(sha256))sha256=null;
        if(size<4||size>32L*1024*1024*1024||dp_ver<0||dp_ver>400||exe_ver<0||exe_ver>10502||
           !Regex.IsMatch(sha256??md5??"",sha256!=null?@"\A[0-9a-fA-F]{64}\z":@"\A[0-9a-fA-F]{32}\z"))
            throw new InvalidDataException("Metadata CPK tidak valid.");
        requires=requires??new string[0];
        if(order<0||order>99999||category?.Length>48||title?.Length>100||version?.Length>40||description?.Length>500||
           changelog?.Length>3000||url?.Length>2048||requires.Length>63)
            throw new InvalidDataException("Metadata paket terlalu panjang atau urutan tidak valid.");
        if(requires.Any(x=>string.IsNullOrWhiteSpace(x)||x.Equals(name,StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Prasyarat tidak valid.");
    }
}
internal sealed class Receipt {
    public string listHash{get;set;}
    public List<Pack> packs{get;set;}=new List<Pack>();
    public List<LocalOrigin> origins{get;set;}=new List<LocalOrigin>();
}
internal sealed class LocalOrigin {
    public string name,entry,backup,digest;
    public bool adopted,replacedEntry;
}
internal static class DpList {
    static int Int(byte[] data,int at)=>BitConverter.ToInt32(data,at);
    static void Write(byte[] data,int at,int value)=>Buffer.BlockCopy(BitConverter.GetBytes(value),0,data,at,4);
    internal static byte[] New(){
        var b=new byte[3080];Write(b,0,100);return b;
    }
    internal static string[] Names(byte[] data){
        if(data.Length!=3080||Int(data,0)!=100||Int(data,4)<0||Int(data,4)>64)throw new InvalidDataException("Format DpFileList.bin tidak didukung.");
        var names=new List<string>();
        for(int i=0;i<Int(data,4);i++){
            int p=8+48*i;
            int end=Array.IndexOf(data,(byte)0,p+8,36);
            if(end<=p+8||Int(data,p+44)<0||Int(data,p+44)>1)throw new InvalidDataException("Entri CPK tidak dikenal.");
            string name=Encoding.ASCII.GetString(data,p+8,end-p-8);
            if(!name.EndsWith(".cpk",StringComparison.OrdinalIgnoreCase)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
                names.Contains(name,StringComparer.OrdinalIgnoreCase))throw new InvalidDataException("Entri CPK tidak valid atau duplikat.");
            names.Add(name);
        }
        return names.ToArray();
    }
    internal static byte[] Update(byte[] before,Pack pack,bool remove){
        var names=Names(before);int count=names.Length;
        int index=Array.FindIndex(names,n=>n.Equals(pack.name,StringComparison.OrdinalIgnoreCase));
        var data=(byte[])before.Clone();
        if(remove){
            if(index<0)throw new InvalidDataException("Entri tidak ditemukan.");
            Buffer.BlockCopy(before,8+48*(index+1),data,8+48*index,48*(count-index-1));
            Array.Clear(data,8+48*(count-1),48);Write(data,4,count-1);
        }else{
            if(index>=0)throw new InvalidDataException("CPK sudah terdaftar. File lama tidak ditimpa.");
            if(count>=64)throw new InvalidDataException("Semua slot CPK terpakai.");
            int p=8+48*count;
            if(data.Skip(p).Take(48).Any(x=>x!=0))throw new InvalidDataException("Slot CPK berisi data yang tidak dikenal.");
            Write(data,p,pack.dp_ver);Write(data,p+4,pack.exe_ver);Write(data,p+44,1);
            Encoding.ASCII.GetBytes(pack.name,0,pack.name.Length,data,p+8);
            Write(data,4,count+1);
        }
        return data;
    }
    internal static byte[] Order(byte[] data,List<Pack> managed,List<LocalOrigin> origins){
        // Only reorder slots owned by the launcher. Leave custom rows byte-for-byte intact.
        var names=Names(data);
        var slots=names.Select((name,i)=>new{name,i}).Where(x=>managed.Any(p=>p.name.Equals(x.name,StringComparison.OrdinalIgnoreCase))).ToList();
        if(slots.Count!=managed.Count)throw new IOException("Entri paket tidak lengkap.");
        var pending=slots.Select(x=>managed.Single(p=>p.name.Equals(x.name,StringComparison.OrdinalIgnoreCase))).OrderBy(p=>p.order).ToList();
        var placed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pinned=new HashSet<string>(origins.Where(x=>x.entry!=null).Select(x=>x.name),StringComparer.OrdinalIgnoreCase);
        foreach(var slot in slots){
            bool fixedSlot=pinned.Contains(slot.name);
            var p=pending.FirstOrDefault(item=>(fixedSlot?item.name.Equals(slot.name,StringComparison.OrdinalIgnoreCase):!pinned.Contains(item.name))&&item.requires.All(placed.Contains));
            if(p==null)throw new InvalidDataException("Prasyarat hilang atau melingkar.");
            pending.Remove(p);placed.Add(p.name);
            if(fixedSlot&&origins.Any(x=>!x.replacedEntry&&x.name.Equals(slot.name,StringComparison.OrdinalIgnoreCase)))continue;
            int offset=8+48*slot.i;
            Array.Clear(data,offset,48);
            Write(data,offset,p.dp_ver);Write(data,offset+4,p.exe_ver);Write(data,offset+44,1);
            Encoding.ASCII.GetBytes(p.name,0,p.name.Length,data,offset+8);
        }
        return data;
    }
}
internal sealed partial class PatchManager {
    readonly Config cfg;
    readonly string cache;
    readonly Dictionary<string,Pack> available=new Dictionary<string,Pack>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,Pack> registered=new Dictionary<string,Pack>(StringComparer.OrdinalIgnoreCase);
    internal PatchManager(Config config,string dir){
        cfg=config;cache=Path.Combine(dir,"Packages");Directory.CreateDirectory(cache);
    }
    string Cache(Pack p)=>Path.Combine(cache,p.Digest+".cpk");
    static string Meta(string dir)=>Path.Combine(dir,".revived-packages.json");
    static void NoLink(string path){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Tautan file tidak didukung.");
    }
    static Receipt ReadState(string dir){
        var path=Meta(dir);
        if(!File.Exists(path))return new Receipt();
        NoLink(path);
        if(new FileInfo(path).Length>524288)throw new InvalidDataException("Catatan patch terlalu besar.");
        var data=Program.Json.Deserialize<Receipt>(File.ReadAllText(path));
        if(data?.packs==null||data.packs.Count>64||data.origins==null||data.origins.Count>64)throw new InvalidDataException("Catatan patch tidak valid.");
        foreach(var pack in data.packs)pack.Validate();
        return data;
    }
    Uri Resolve(string value,bool strong){
        var origin=new Uri(cfg.manifest);
        var target=new Uri(origin,value);
        bool external=target.GetLeftPart(UriPartial.Authority)!=origin.GetLeftPart(UriPartial.Authority);
        if(target.UserInfo!=""||target.Fragment!=""||!new[]{"http","https"}.Contains(target.Scheme)||
           external&&(target.Scheme!="https"||!strong||!(cfg.externalHosts??Array.Empty<string>()).Contains(target.Host,StringComparer.OrdinalIgnoreCase)))
            throw new InvalidDataException("Sumber paket belum diizinkan.");
        return target;
    }
    internal async Task Refresh(CancellationToken token){
        string raw=await Network.ReadJson(cfg.manifest,token);
        var items=Program.Json.Deserialize<Catalog>(raw);
        if(items?.format!=1||items.files==null||items.files.Length>128)throw new InvalidDataException("Manifest tidak valid.");
        var list=new Dictionary<string,Pack>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in items.files){
            if(p==null)throw new InvalidDataException("Paket kosong.");
            p.Validate();
            var target=Resolve(string.IsNullOrWhiteSpace(p.url)?Uri.EscapeDataString(p.name):p.url,p.sha256!=null);
            var extra=p.mirrors??Array.Empty<string>();
            if(extra.Length>8||extra.Any(v=>string.IsNullOrWhiteSpace(v)||v.Length>2048)||extra.Length>0&&p.sha256==null)
                throw new InvalidDataException("Mirror perlu SHA-256 dan maksimal 8 URL.");
            p.mirrors=extra.Select(v=>Resolve(v,true).AbsoluteUri).Distinct().ToArray();
            if(list.ContainsKey(p.name))throw new InvalidDataException("Nama paket duplikat.");
            p.url=target.AbsoluteUri;list.Add(p.name,p);
        }
        var sorted=new Dictionary<string,Pack>(StringComparer.OrdinalIgnoreCase);
        while(list.Count>0){
            var next=list.Values.Where(p=>p.requires.All(sorted.ContainsKey)).OrderBy(p=>p.order).FirstOrDefault();
            if(next==null)throw new InvalidDataException("Prasyarat hilang atau melingkar.");
            sorted.Add(next.name,next);list.Remove(next.name);
        }
        available.Clear();foreach(var p in sorted)available.Add(p.Key,p.Value);
    }
    static bool Changed(Pack p,Pack old)=>p.Digest!=old.Digest||p.size!=old.size||p.dp_ver!=old.dp_ver||p.exe_ver!=old.exe_ver||
        p.order!=old.order||!p.requires.SequenceEqual(old.requires,StringComparer.OrdinalIgnoreCase);
    internal Pack Get(string id)=>available[id];
    private List<Pack> RequiredPacks(){
        var ordered=new List<Pack>();
        var required=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Include(Pack p){
            if(!required.Add(p.name))return;
            foreach(var key in p.requires)Include(available[key]);
            ordered.Add(p);
        }
        foreach(var p in available.Values.Where(p=>p.required).OrderBy(p=>p.order))Include(p);
        return ordered;
    }
    static bool NeedsWork(string dir,Pack p,Pack old){
        var f=new FileInfo(Path.Combine(dir,p.name));
        return old==null||Changed(p,old)||!f.Exists||f.Length!=p.size;
    }
    internal Pack[] RequiredPlan(string folder){
        var dir=Path.Combine(folder,"download");
        var record=ReadState(dir);
        var required=RequiredPacks();
        if(required.Count>0&&record.packs.Count>0&&record.listHash!=Hash(File.ReadAllBytes(Path.Combine(dir,"DpFileList.bin"))))
            throw new IOException("Daftar CPK berubah. Periksa folder game.");
        return required.Where(p=>{
            var old=record.packs.FirstOrDefault(x=>x.name.Equals(p.name,StringComparison.OrdinalIgnoreCase));
            return NeedsWork(dir,p,old);
        }).ToArray();
    }
    internal string RequiredMissing(string folder)=>RequiredPlan(folder).FirstOrDefault()?.Label;
    internal object[] List(string folder){
        registered.Clear();
        if(!string.IsNullOrEmpty(folder)){
            try{foreach(var p in ReadState(Path.Combine(folder,"download")).packs)registered.Add(p.name,p);}
            catch{throw new InvalidDataException("Catatan patch rusak. Pemasangan dibatalkan.");}
        }
        var required=new HashSet<Pack>(RequiredPacks());
        return available.Values.Concat(registered.Values.Where(p=>!available.ContainsKey(p.name))).Select(p=>{
            bool installed=registered.TryGetValue(p.name,out var previous);
            var published=available.ContainsKey(p.name);
            var file=new FileInfo(Cache(p));
            var missing=p.requires.Where(n=>!registered.ContainsKey(n)).ToArray();
            return (object)new{p.name,title=p.Label,p.version,p.size,p.dp_ver,p.exe_ver,p.category,p.description,p.changelog,p.order,
                required=required.Contains(p),published,
                pending=required.Contains(p)&&(!installed||NeedsWork(Path.Combine(folder,"download"),p,previous)),
                source=p.url!=null&&Uri.TryCreate(p.url,UriKind.Absolute,out var url)?url.Host:"Revived",
                previous=previous?.version,update=installed&&Changed(p,previous),installed,ready=file.Exists&&file.Length==p.size,missing};
        }).ToArray();
    }
    internal string Title(string id)=>registered.TryGetValue(id,out var prev)?prev.Label:available[id].Label;
    internal string UpdateTitle(string id){
        var p=available[id];var old=registered[id];
        if(!Changed(p,old))throw new IOException("Paket sudah sesuai katalog.");
        return p.Label+" ("+(old.version??"—")+" → "+(p.version??"—")+")";
    }
    internal Task Update(string folder,string id,IProgress<long> progress,CancellationToken token)
        =>EnsureInstalled(folder,id,progress,token,true);
    internal async Task EnsureInstalled(string folder,string id,IProgress<long> progress,CancellationToken token,bool updateOnly=false,Action applying=null,LocalPack approved=null){
        var p=available[id];
        var local=await Task.Run(()=>CheckLocal(folder,p,token),token);
        if(local.conflict&&(approved==null||approved.Original!=local.Original||approved.Index!=local.Index))
            throw new IOException("Nama file bentrok dengan patch lama.");
        var dir=Path.Combine(folder,"download");
        var old=ReadState(dir).packs.SingleOrDefault(x=>x.name.Equals(id,StringComparison.OrdinalIgnoreCase));
        if(old==null&&updateOnly)throw new IOException("Paket belum terpasang.");
        if(old!=null){
            var existing=new FileInfo(Path.Combine(dir,old.name));
            if(!existing.Exists||existing.Length!=old.size)throw new RepairNeededException(old.name);
            if(!Changed(p,old))throw new IOException("Paket sudah sesuai katalog.");
        }
        if(!local.identical&&(old==null||old.Digest!=p.Digest)){
            bool cached=false;
            if(File.Exists(Cache(p))){
                try{await Task.Run(()=>Verify(Cache(p),p),token);cached=true;}catch(InvalidDataException){}
            }
            if(!cached)await Download(id,progress,token);
        }
        token.ThrowIfCancellationRequested();
        applying?.Invoke();
        await Task.Run(()=>Apply(folder,id,false,old!=null,approved,local.identical),token);
    }
    static string Hex(byte[] value)=>BitConverter.ToString(value).Replace("-","").ToLowerInvariant();
    static string Hash(byte[] b){using var h=SHA256.Create();return Hex(h.ComputeHash(b));}
    static void Verify(string path,Pack p){
        NoLink(path);
        using var file=File.OpenRead(path);
        var magic=new byte[4];
        if(file.Length!=p.size||file.Read(magic,0,4)!=4||Encoding.ASCII.GetString(magic)!="CPK ")throw new InvalidDataException("Ukuran atau format CPK tidak cocok.");
        file.Position=0;
        if(Digest(file,p.sha256!=null)!=p.Digest)throw new InvalidDataException("Checksum paket tidak cocok.");
    }
    static string Digest(Stream file,bool strong,CancellationToken token=default){
        using HashAlgorithm hash=strong?(HashAlgorithm)SHA256.Create():MD5.Create();
        if(!token.CanBeCanceled)return Hex(hash.ComputeHash(file));
        var buffer=new byte[131072];
        int count;
        while((count=file.Read(buffer,0,buffer.Length))>0){
            token.ThrowIfCancellationRequested();
            hash.TransformBlock(buffer,0,count,null,0);
        }
        hash.TransformFinalBlock(Array.Empty<byte>(),0,0);
        return Hex(hash.Hash);
    }
    static void Space(string dir,long need){
        var drive=new DriveInfo(Path.GetPathRoot(dir));
        if(drive.AvailableFreeSpace<need+1048576)throw new IOException("Ruang penyimpanan tidak cukup.");
    }
    internal static void Atomic(string file,byte[] bytes){
        var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}
            if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal void Apply(string folder,string id,bool remove,bool update=false,LocalPack approved=null,bool adopt=false){
        CheckGameClosed();
        string exe=Path.Combine(folder,"PES2018.exe");
        NoLink(folder);NoLink(exe);
        string dir=Path.Combine(folder,"download"),path=Path.Combine(dir,"DpFileList.bin");
        if(!File.Exists(path))throw new IOException("DpFileList.bin tidak ditemukan. Periksa folder download game.");
        NoLink(dir);NoLink(path);
        var record=ReadState(dir);
        var old=record.packs.SingleOrDefault(p=>p.name.Equals(id,StringComparison.OrdinalIgnoreCase));
        if((remove||update)&&old==null)throw new IOException("Paket belum terpasang.");
        if(!remove&&!update&&old!=null)throw new IOException("Paket sudah sesuai katalog.");
        var pack=remove?old:available[id];
        pack.Validate();
        var file=Path.Combine(dir,pack.name);
        if(new FileInfo(path).Length!=3080)throw new InvalidDataException("Ukuran DpFileList.bin tidak dikenal.");
        var before=File.ReadAllBytes(path);
        if(record.packs.Count>0&&record.listHash!=Hash(before))throw new IOException("Daftar CPK sudah diedit. Tidak ada file yang diubah.");
        var names=DpList.Names(before);
        int slot=Array.FindIndex(names,n=>SameName(n,id));
        int offset=8+48*slot;
        var origin=record.origins.SingleOrDefault(x=>SameName(x.name,id));
        bool add=!remove&&!update;
        adopt=add&&adopt;
        bool overwrite=add&&!adopt&&File.Exists(file);
        bool replaceAdopted=update&&old.Digest!=pack.Digest&&origin?.adopted==true&&origin.backup==null;
        if((overwrite||replaceAdopted)&&(approved?.Original==null||!SameName(approved.Name,id)||approved.Index!=Hash(before)))throw new IOException("Nama file bentrok dengan patch lama.");
        if(add&&approved?.Original!=null&&!overwrite)throw new IOException("File berubah setelah diperiksa.");
        if(add&&(slot>=0||adopt||overwrite)){
            origin=new LocalOrigin{name=id,adopted=adopt,replacedEntry=overwrite,entry=slot<0?null:Convert.ToBase64String(before,offset,48)};
            record.origins.Add(origin);
        }
        bool replace=overwrite||update&&old.Digest!=pack.Digest;
        bool keep=remove&&origin?.adopted==true&&origin.backup==null;
        bool restore=remove&&origin?.backup!=null;
        var after=(byte[])before.Clone();
        if(remove){
            if(record.packs.Any(p=>p.requires.Contains(id,StringComparer.OrdinalIgnoreCase)))throw new IOException("Copot paket yang bergantung pada CPK ini terlebih dahulu.");
            if(origin?.entry!=null){
                var entry=Convert.FromBase64String(origin.entry);
                if(slot<0||entry.Length!=48)throw new InvalidDataException("Catatan patch tidak valid.");
                Buffer.BlockCopy(entry,0,after,offset,48);
                if(!SameName(DpList.Names(after)[slot],id))throw new InvalidDataException("Catatan patch tidak valid.");
            }else after=DpList.Update(before,pack,true);
            record.origins.Remove(origin);
            record.packs.Remove(pack);
        }else{
            if(add&&slot<0)after=DpList.Update(before,pack,false);
            if(update){
                if(!Changed(pack,old))throw new IOException("Paket sudah sesuai katalog.");
                try{Verify(file,old);}catch(InvalidDataException){throw new RepairNeededException(old.name);}
                if(!replace)Verify(file,pack);
                record.packs.Remove(old);
            }else if(Directory.Exists(file))throw new IOException("Nama file bentrok dengan patch lama.");
            if(pack.requires.Any(n=>!record.packs.Any(p=>p.name.Equals(n,StringComparison.OrdinalIgnoreCase))||!File.Exists(Path.Combine(dir,n))))throw new IOException("Prasyarat belum terpasang.");
            var v=FileVersionInfo.GetVersionInfo(exe);
            int version=v.FileMajorPart*10000+v.FileMinorPart*100+v.FileBuildPart;
            if(version<pack.exe_ver||v.FileMajorPart!=1)throw new IOException("Versi PES2018.exe tidak sesuai dengan paket.");
            if(pack.dp_ver>0&&!names.Select((name,i)=>new{name,i}).Any(x=>x.name.StartsWith("dt80_",StringComparison.OrdinalIgnoreCase)
                &&BitConverter.ToInt32(before,8+48*x.i)>=pack.dp_ver&&BitConverter.ToInt32(before,52+48*x.i)==1&&File.Exists(Path.Combine(dir,x.name))))
                throw new IOException("Data Pack yang dibutuhkan tidak aktif.");
            if(!adopt&&(!update||replace)){Space(dir,pack.size);Verify(Cache(pack),pack);}
            var receiptPack=(Pack)pack.Copy();receiptPack.mirrors=null;
            record.packs.Add(receiptPack);
            DpList.Order(after,record.packs,record.origins);
        }
        string root=Path.Combine(dir,".revived-backups");Directory.CreateDirectory(root);NoLink(root);
        string vaultId=DateTime.UtcNow.ToString("yyyyMMddHHmmss")+"-"+Guid.NewGuid().ToString("N");
        string vault=Path.Combine(root,vaultId);
        Directory.CreateDirectory(vault);
        File.WriteAllBytes(Path.Combine(vault,"DpFileList.bin"),before);
        bool hadReceipt=File.Exists(Meta(dir));
        if(hadReceipt)File.Copy(Meta(dir),Path.Combine(vault,"packages.json"));
        var saved=Path.Combine(vault,pack.name);
        bool moved=false,edited=false;
        string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".part");
        try{
            if(restore){
                if(!Regex.IsMatch(origin.backup,@"\A[0-9]{14}-[a-f0-9]{32}\z"))throw new InvalidDataException("Catatan patch tidak valid.");
                var originalDir=Path.Combine(root,origin.backup);
                NoLink(originalDir);
                var original=Path.Combine(originalDir,pack.name);
                NoLink(original);
                File.Copy(original,temp);
                if(FileHash(temp)!=origin.digest)throw new IOException("File berubah setelah diperiksa.");
            }else if(!remove&&!adopt&&(!update||replace)){File.Copy(Cache(pack),temp);Verify(temp,pack);}
            if(adopt||remove)Verify(file,pack);
            if((overwrite||replaceAdopted)&&FileHash(file)!=approved.Original)throw new IOException("File berubah setelah diperiksa.");
            if(update&&replace)Verify(file,old);
            if(overwrite||replaceAdopted){
                origin.backup=vaultId;
                origin.digest=approved.Original;
            }
            if(!File.ReadAllBytes(path).SequenceEqual(before))throw new IOException("Daftar CPK berubah saat proses.");
            CheckGameClosed();
            if(restore||replace)File.Replace(temp,file,saved);
            else if(remove&&!keep)File.Move(file,saved);
            else if(add&&!adopt)File.Move(temp,file);
            moved=remove&&!keep||add&&!adopt||replace;
            if(!before.SequenceEqual(after)){Atomic(path,after);edited=true;}
            record.listHash=Hash(after);
            Atomic(Meta(dir),Encoding.UTF8.GetBytes(Program.Json.Serialize(record)));
        }catch{
            try{if(edited)Atomic(path,before);}
            finally{if(moved){if(replace||restore)File.Replace(saved,file,null);else if(remove)File.Move(saved,file);else File.Move(file,saved);}}
            throw;
        }finally{if(File.Exists(temp))File.Delete(temp);}
        TrimBackups(root,record,vault,replace||remove&&!keep?pack.name:null,hadReceipt);
    }
}
}
