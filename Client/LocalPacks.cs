using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace Revived {
internal sealed class LocalPack {
    public bool exists,listed,identical,conflict,damaged;
    public string[] duplicates;
    internal string Name,Original;
    internal string Index;
}

internal sealed partial class PatchManager {
    // Session cache only. Never use it to authorize a write.
    readonly Dictionary<string,(long size,long ticks,string digest)> fingerprints=
        new Dictionary<string,(long,long,string)>(StringComparer.OrdinalIgnoreCase);
    string CachedDigest(FileInfo file,bool strong,CancellationToken token){
        string key=(strong?"sha:":"md5:")+file.FullName;
        NoLink(file.FullName);
        long size=file.Length,ticks=file.LastWriteTimeUtc.Ticks;
        if(fingerprints.TryGetValue(key,out var hit)&&hit.size==size&&hit.ticks==ticks)return hit.digest;
        using var input=file.OpenRead();
        using var cancel=token.Register(input.Dispose);
        var value=Digest(input,strong);
        file.Refresh();
        if(file.Length!=size||file.LastWriteTimeUtc.Ticks!=ticks)throw new IOException("File berubah setelah diperiksa.");
        fingerprints[key]=(size,ticks,value);
        return value;
    }
    internal static void CheckGameClosed(){
        if(Process.GetProcessesByName("PES2018").Length!=0)throw new IOException("Tutup PES 2018 terlebih dahulu.");
    }
    internal Pack[] CatalogSnapshot()=>available.Values.ToArray();
    internal Dictionary<string,LocalPack> ScanLocal(string folder,Pack[] catalog,CancellationToken token,bool includeInstalled=true){
        lock(fingerprints){
            token.ThrowIfCancellationRequested();
            string dir=Path.Combine(folder,"download"),index=Path.Combine(dir,"DpFileList.bin");
            NoLink(folder);NoLink(dir);NoLink(index);
            if(new FileInfo(index).Length!=3080)throw new InvalidDataException("Ukuran DpFileList.bin tidak dikenal.");
            var bytes=File.ReadAllBytes(index);
            var names=new HashSet<string>(DpList.Names(bytes),StringComparer.OrdinalIgnoreCase);
            var state=ReadState(dir);
            var packs=includeInstalled?catalog.Concat(state.packs.Where(p=>!catalog.Any(x=>SameName(x.name,p.name)))):catalog;
            var files=new DirectoryInfo(dir).EnumerateFiles("*.cpk").Where(f=>SameName(f.Extension,".cpk")).ToArray();
            var result=new Dictionary<string,LocalPack>(StringComparer.OrdinalIgnoreCase);
            foreach(var p in packs){
                token.ThrowIfCancellationRequested();
                var old=state.packs.SingleOrDefault(x=>SameName(x.name,p.name));
                var file=files.FirstOrDefault(x=>SameName(x.Name,p.name));
                bool Matches(FileInfo f,Pack expected)=>f.Length==expected.size&&CachedDigest(f,expected.sha256!=null,token)==expected.Digest;
                var row=new LocalPack{Name=p.name,exists=file!=null,listed=names.Contains(p.name),Index=Hash(bytes)};
                row.identical=file!=null&&Matches(file,p);
                bool adopted=state.origins.Any(x=>SameName(x.name,p.name)&&x.adopted&&x.backup==null);
                row.conflict=(old==null||adopted)&&file!=null&&!row.identical;
                if(row.conflict)row.Original=CachedDigest(file,true,token);
                row.damaged=old!=null&&(!row.listed||file==null||!Matches(file,old));
                row.duplicates=files.Where(f=>f!=file&&Matches(f,p)).Select(f=>f.Name).ToArray();
                result.Add(p.name,row);
            }
            return result;
        }
    }
    static bool SameName(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    internal LocalPack CheckLocal(string folder,Pack pack,CancellationToken token){
        CheckGameClosed();
        var row=ScanLocal(folder,new[]{pack},token,false)[pack.name];
        if(row.damaged)throw new RepairNeededException(pack.name);
        var record=ReadState(Path.Combine(folder,"download"));
        if(record.packs.Count>0&&record.listHash!=row.Index)throw new IOException("Daftar CPK berubah. Perubahan manual dipertahankan.");
        return row;
    }
}
}
