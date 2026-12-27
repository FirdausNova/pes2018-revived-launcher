using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Revived {
internal sealed partial class PatchManager {
    const string BackupMarker="revived-backup.txt";
    static readonly Regex BackupName=new Regex(@"\A(?:[0-9]{14}|repair)-[a-f0-9]{32}\z");

    // Only direct children with the launcher's layout are eligible. Never recurse.
    static FileInfo[] BackupFiles(DirectoryInfo vault,Receipt state){
        if(!BackupName.IsMatch(vault.Name)||(vault.Attributes&FileAttributes.ReparsePoint)!=0)return null;
        var entries=vault.GetFileSystemInfos();
        if(entries.Any(e=>!(e is FileInfo)||(e.Attributes&FileAttributes.ReparsePoint)!=0))return null;
        var files=entries.Cast<FileInfo>().ToArray();
        var marker=files.SingleOrDefault(f=>f.Name==BackupMarker);
        var index=files.SingleOrDefault(f=>f.Name=="DpFileList.bin");
        var receipt=files.SingleOrDefault(f=>f.Name=="packages.json");
        var cpk=files.SingleOrDefault(f=>SameName(f.Extension,".cpk"));
        if(files.Any(f=>f!=index&&f!=receipt&&f!=cpk&&f!=marker))return null;
        if(vault.Name.StartsWith("repair-",StringComparison.Ordinal)){
            if(index!=null||receipt!=null||cpk==null)return null;
        }else{
            if(index==null||index.Length!=3080)return null;
            DpList.Names(File.ReadAllBytes(index.FullName));
        }
        if(marker!=null){
            if(marker.Length>256||File.ReadAllText(marker.FullName)!=Inventory(vault.Name,receipt!=null,cpk?.Name))return null;
        }else{
            // Older backups lack an inventory. Require corroborating package records.
            var previous=state;
            if(receipt!=null){
                if(receipt.Length>524288)return null;
                previous=Program.Json.Deserialize<Receipt>(File.ReadAllText(receipt.FullName));
                if(previous?.packs==null||previous.listHash!=FileHash(index.FullName))return null;
            }
            if(cpk!=null&&!previous.packs.Any(p=>SameName(p.name,cpk.Name)))return null;
        }
        return files;
    }
    static string Inventory(string name,bool receipt,string file)=>"Revived Connect\n"+name+"\n"+(receipt?"packages.json":"")+"\n"+file;

    static void TrimBackups(string root,Receipt state,string latest=null,string savedFile=null,bool receipt=false){
        try{
            if(!Directory.Exists(root))return;
            NoLink(root);
            if(latest!=null){
                NoLink(latest);
                string name=Path.GetFileName(latest);
                using var writer=new StreamWriter(new FileStream(Path.Combine(latest,BackupMarker),FileMode.CreateNew,FileAccess.Write));
                writer.Write(Inventory(name,receipt,savedFile));
            }
            var keep=new HashSet<string>(state.origins.Where(o=>o.backup!=null).Select(o=>o.backup),StringComparer.OrdinalIgnoreCase);
            var folders=new DirectoryInfo(root).GetDirectories().OrderByDescending(d=>d.FullName==latest)
                .ThenByDescending(d=>d.CreationTimeUtc).ThenByDescending(d=>d.Name,StringComparer.Ordinal);
            foreach(var folder in folders){
                if(keep.Contains(folder.Name))continue;
                try{
                    var files=BackupFiles(folder,state);
                    if(files==null)continue;
                    if(keep.Count<5){keep.Add(folder.Name);continue;}
                    // Preserve the whole set if any member is in use.
                    var handles=new List<FileStream>();
                    try{
                        foreach(var file in files){
                            NoLink(file.FullName);
                            if(file.IsReadOnly)throw new IOException();
                            handles.Add(file.Open(FileMode.Open,FileAccess.Read,FileShare.Delete));
                        }
                        foreach(var file in files.OrderBy(f=>f.Name==BackupMarker))file.Delete();
                    }finally{foreach(var handle in handles)handle.Dispose();}
                    folder.Delete(false);
                }catch{ /* Skip locked, malformed or inaccessible backups. */ }
            }
        }catch{ /* A cleanup failure cannot undo a successful install, removal or repair. */ }
    }
}
}
