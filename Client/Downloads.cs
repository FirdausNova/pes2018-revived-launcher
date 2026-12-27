using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Revived {
internal sealed partial class PatchManager {
    internal string Part(Pack p)=>Path.Combine(cache,p.Digest+"-"+p.size+".part");
    internal long Received(Pack p){
        var f=new FileInfo(Part(p));
        return f.Exists?Math.Min(f.Length,p.size):0;
    }
    internal void Discard(Pack p){
        var file=Part(p);
        if(File.Exists(file)){NoLink(file);File.Delete(file);}
    }
    internal Task Download(string id,IProgress<long> progress,CancellationToken token)=>Fetch(available[id],progress,token);
    async Task Fetch(Pack p,IProgress<long> progress,CancellationToken token){
        token.ThrowIfCancellationRequested();
        CheckGameClosed();
        var part=Part(p);
        if(File.Exists(part)){
            NoLink(part);
            if(p.sha256==null||new FileInfo(part).Length>p.size)Discard(p);
        }
        var urls=new[]{p.url}.Concat(p.mirrors??Array.Empty<string>()).Distinct().ToArray();
        Exception last=null;
        async Task<bool> Commit(){
            if(Received(p)!=p.size)return false;
            progress.Report(p.size);
            try{await Task.Run(()=>Verify(part,p),token).ConfigureAwait(false);}
            catch(InvalidDataException ex){last=ex;Discard(p);progress.Report(0);return false;}
            token.ThrowIfCancellationRequested();
            string destination=Cache(p);
            if(File.Exists(destination)){NoLink(destination);File.Replace(part,destination,null);}
            else File.Move(part,destination);
            return true;
        }
        if(await Commit().ConfigureAwait(false))return;
        for(int round=0;round<3;round++){
            if(round>0)await Task.Delay(500*round*round,token).ConfigureAwait(false);
            var fallback=new List<string>();
            for(int pass=0;pass<2;pass++){
                foreach(var url in pass==0?urls:fallback.ToArray()){
                    token.ThrowIfCancellationRequested();
                    long offset=pass==0&&p.sha256!=null?Received(p):0;
                    Space(cache,p.size-offset);
                    try{
                        using var request=new HttpRequestMessage(HttpMethod.Get,url);
                        if(offset>0)request.Headers.Range=new RangeHeaderValue(offset,null);
                        using var response=await Network.Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
                        if(response.StatusCode==HttpStatusCode.RequestedRangeNotSatisfiable&&offset>0){
                            if(await Commit().ConfigureAwait(false))return;
                            fallback.Add(url);continue;
                        }
                        if(response.StatusCode==HttpStatusCode.OK&&offset>0){fallback.Add(url);continue;}
                        if(response.StatusCode==HttpStatusCode.PartialContent){
                            var range=response.Content.Headers.ContentRange;
                            if(range==null||range.Unit!="bytes"||range.From!=offset||range.To!=p.size-1||range.Length!=p.size)
                                throw new InvalidDataException("Content-Range tidak cocok.");
                        }else if(response.StatusCode!=HttpStatusCode.OK)throw new HttpRequestException("HTTP "+(int)response.StatusCode);
                        var length=response.Content.Headers.ContentLength;
                        if(length.HasValue&&length.Value!=p.size-offset||response.Content.Headers.ContentEncoding.Count>0)
                            throw new InvalidDataException("Ukuran atau encoding paket tidak sesuai.");
                        await StreamToDisk(response,part,offset,p.size,progress,token).ConfigureAwait(false);
                        if(await Commit().ConfigureAwait(false))return;
                    }catch(Exception)when(token.IsCancellationRequested){throw new OperationCanceledException(token);}
                    catch(Exception ex)when(ex is HttpRequestException||ex is IOException||ex is InvalidDataException||ex is OperationCanceledException||ex is ObjectDisposedException){
                        last=ex;
                        if(Received(p)==p.size&&await Commit().ConfigureAwait(false))return;
                    }
                }
            }
        }
        if(last is InvalidDataException invalid)throw invalid;
        throw new IOException("Semua sumber gagal. Progres disimpan. Pilih Coba Lagi.",last);
    }
    static async Task StreamToDisk(HttpResponseMessage response,string path,long offset,long total,IProgress<long> progress,CancellationToken token){
        using var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        using var stop=timeout.Token.Register(stream.Dispose);
        if(File.Exists(path))NoLink(path);
        using var file=new FileStream(path,FileMode.OpenOrCreate,FileAccess.Write,FileShare.Read,131072,true);
        if(offset!=0&&file.Length!=offset)throw new IOException("File parsial berubah.");
        var buffer=new byte[131072];var clock=Stopwatch.StartNew();long bytes=offset;
        bool started=false;
        while(bytes<total){
            timeout.CancelAfter(30000);
            int n=await stream.ReadAsync(buffer,0,buffer.Length,timeout.Token).ConfigureAwait(false);
            if(n==0)throw new EndOfStreamException("Unduhan terputus.");
            if(bytes+n>total)throw new InvalidDataException("File terlalu besar.");
            if(!started){
                if(offset==0)file.SetLength(0);
                file.Position=offset;progress.Report(offset);started=true;
            }
            await file.WriteAsync(buffer,0,n,token).ConfigureAwait(false);
            bytes+=n;
            if(clock.ElapsedMilliseconds>=160||bytes==total){progress.Report(bytes);clock.Restart();}
        }
        file.Flush(true);
    }
}
}
