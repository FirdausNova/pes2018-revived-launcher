using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Revived {
internal sealed class HttpStatusException:IOException {
    internal readonly HttpStatusCode StatusCode;
    internal readonly string ErrorCode;
    internal readonly string ErrorMessage;
    internal HttpStatusException(HttpStatusCode status,string code="",string message="")
        :base(string.IsNullOrWhiteSpace(message)?"HTTP "+(int)status:message){
        StatusCode=status;ErrorCode=code??"";ErrorMessage=message??"";
    }
}
internal readonly struct AssetFetchResult {
    internal readonly byte[] Bytes;
    internal readonly bool CacheNegative;
    internal AssetFetchResult(byte[] bytes,bool cacheNegative){Bytes=bytes;CacheNegative=cacheNegative;}
}
internal static class WebApi {
    static readonly Regex AvatarRoute=new Regex(@"\Aassets/avatar/[0-9a-fA-F]{32}\.(png|jpg|gif)\z",RegexOptions.CultureInvariant);
    internal static string AvatarMime(string key){
        if(!AvatarRoute.IsMatch(key))return null;
        return key.EndsWith(".jpg",StringComparison.Ordinal)?"image/jpeg":
            key.EndsWith(".gif",StringComparison.Ordinal)?"image/gif":"image/png";
    }
    internal static Task<AssetFetchResult> FetchAssetPng(string url,CancellationToken token,int timeoutMs=15000)=>
        FetchImage(url,"image/png",524288,token,timeoutMs);

    internal static Task<AssetFetchResult> FetchAvatar(string api,string key,CancellationToken token){
        string mime=AvatarMime(key);
        if(mime==null)return Task.FromResult(new AssetFetchResult(null,false));
        return FetchImage(api.TrimEnd('/')+"/"+key,mime,2*1024*1024,token,15000);
    }
    static bool ImageSignature(byte[] data,string mime){
        if(mime=="image/gif")return data.Length>=13&&
            (Encoding.ASCII.GetString(data,0,6)=="GIF87a"||Encoding.ASCII.GetString(data,0,6)=="GIF89a");
        if(mime=="image/jpeg")return data.Length>=3&&data[0]==0xff&&data[1]==0xd8&&data[2]==0xff;
        return data.Length>=24&&data[0]==0x89&&data[1]==0x50&&data[2]==0x4E&&data[3]==0x47&&
            data[4]==0x0D&&data[5]==0x0A&&data[6]==0x1A&&data[7]==0x0A;
    }
    static async Task<AssetFetchResult> FetchImage(string url,string mime,int limit,CancellationToken token,int timeoutMs){
        try{
            using var cts=CancellationTokenSource.CreateLinkedTokenSource(token);
            cts.CancelAfter(timeoutMs);
            using var res=await Network.Http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,cts.Token).ConfigureAwait(false);
            if(res.StatusCode==HttpStatusCode.NotFound)return new AssetFetchResult(null,true);
            if(res.StatusCode!=HttpStatusCode.OK)return new AssetFetchResult(null,false);
            if(res.Content.Headers.ContentLength>limit)return new AssetFetchResult(null,false);
            using var stream=await res.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var reg=cts.Token.Register(stream.Dispose);
            using var mem=new MemoryStream();
            byte[] buf=new byte[16384];int n;
            while((n=await stream.ReadAsync(buf,0,buf.Length,cts.Token).ConfigureAwait(false))>0){
                if(mem.Length+n>limit)return new AssetFetchResult(null,false);
                mem.Write(buf,0,n);
            }
            var data=mem.ToArray();
            if(!ImageSignature(data,mime))
                return new AssetFetchResult(null,false);
            return new AssetFetchResult(data,true);
        }catch{
            return new AssetFetchResult(null,false);
        }
    }
    static async Task<(HttpStatusCode status,string body)> SendAsync(HttpRequestMessage req,CancellationToken token,int seconds){
        using var c=CancellationTokenSource.CreateLinkedTokenSource(token);
        c.CancelAfter(seconds*1000);
        using var res=await Network.Http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,c.Token).ConfigureAwait(false);
        using var stream=await res.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using var reg=c.Token.Register(stream.Dispose);
        using var mem=new MemoryStream();
        byte[] buf=new byte[16384];int n;
        while((n=await stream.ReadAsync(buf,0,buf.Length,c.Token).ConfigureAwait(false))>0){
            if(mem.Length+n>1048576)throw new InvalidDataException("JSON melebihi 1 MiB.");
            mem.Write(buf,0,n);
        }
        return (res.StatusCode,new UTF8Encoding(false,true).GetString(mem.ToArray()).TrimStart('\uFEFF'));
    }

    static async Task<Dictionary<string,object>> PostAuth(string webApi,string path,object payload,CancellationToken token){
        string endpoint=new Uri(webApi).GetLeftPart(UriPartial.Path).TrimEnd('/')+"/auth/"+path;
        using var req=new HttpRequestMessage(HttpMethod.Post,endpoint);
        req.Content=new StringContent(Program.Json.Serialize(payload),Encoding.UTF8,"application/json");
        var (status,body)=await SendAsync(req,token,6).ConfigureAwait(false);
        if(status!=HttpStatusCode.OK)throw new HttpStatusException(status,ParseError(body).code);
        return UnwrapOk(body);
    }

    internal static async Task<(string name,string confirmToken)> PreviewLink(string api,string id,CancellationToken token){
        var doc=await PostAuth(api,"link/preview",new{player_id=id},token).ConfigureAwait(false);
        if(!(doc["already_linked"] is bool linked)||!(doc["player"] is Dictionary<string,object> player)
            ||!(player["name"] is string name)||string.IsNullOrWhiteSpace(name))
            throw new InvalidDataException();
        if(linked)return (name,null);
        if(!(doc["confirm_token"] is string secret)||string.IsNullOrWhiteSpace(secret)
            ||!(doc["expires_in"] is int seconds)||seconds<=0)throw new InvalidDataException();
        return (name,secret);
    }

    internal static async Task ConfirmLink(string api,string id,string secret,CancellationToken token){
        var doc=await PostAuth(api,"link/confirm",new{player_id=id,confirm_token=secret},token).ConfigureAwait(false);
        if(!true.Equals(doc["linked"]))throw new InvalidDataException();
    }

    internal static async Task<string> RequestAccountCode(string webApi,string playerId,CancellationToken token){
        var doc=await PostAuth(webApi,"code",new{steam_id=playerId},token).ConfigureAwait(false);
        return doc.TryGetValue("code",out var value)&&value is string code&&!string.IsNullOrWhiteSpace(code)
            &&doc.TryGetValue("expires_in",out var ttl)&&ttl is int seconds&&seconds>0?code:null;
    }

    static (string code,string message) ParseError(string body){
        try{
            var doc=Program.Json.DeserializeObject(body) as Dictionary<string,object>;
            if(doc!=null&&doc.TryGetValue("error",out object errObj)&&errObj is Dictionary<string,object> err){
                string code=err.TryGetValue("code",out object c)?Convert.ToString(c,CultureInfo.InvariantCulture):"";
                string msg=err.TryGetValue("message",out object m)?Convert.ToString(m,CultureInfo.InvariantCulture):"";
                return (code??"",msg??"");
            }
        }catch{}
        return ("","");
    }

    internal static Dictionary<string,object> UnwrapOk(string raw){
        var doc=Program.Json.DeserializeObject(raw) as Dictionary<string,object>;
        if(doc==null||!doc.TryGetValue("ok",out object okObj)||!(okObj is bool ok)||!ok)
            throw new InvalidDataException("Respons API tidak valid.");
        return doc;
    }

    internal static async Task<Dictionary<string,object>> GetEnvelope(string url,CancellationToken token,int seconds=6){
        using var req=new HttpRequestMessage(HttpMethod.Get,url);
        var (status,body)=await SendAsync(req,token,seconds).ConfigureAwait(false);
        if(status!=HttpStatusCode.OK){
            var (code,msg)=ParseError(body);
            throw new HttpStatusException(status,code,msg);
        }
        return UnwrapOk(body);
    }

    internal static ReleaseInfo ParseLauncherRelease(string raw){
        var doc=UnwrapOk(raw);
        if(!doc.TryGetValue("release",out object relObj)||!(relObj is Dictionary<string,object>))
            throw new InvalidDataException("Metadata rilis tidak ditemukan.");
        var info=Program.Json.Deserialize<ReleaseInfo>(Program.Json.Serialize(relObj));
        if(info==null)throw new InvalidDataException("Metadata rilis tidak valid.");
        info.Validate();
        return info;
    }

    internal static async Task<ReleaseInfo> ReadLauncherRelease(string url,CancellationToken token,int seconds=5){
        using var req=new HttpRequestMessage(HttpMethod.Get,url);
        var (status,body)=await SendAsync(req,token,seconds).ConfigureAwait(false);
        if(status!=HttpStatusCode.OK){
            var (code,msg)=ParseError(body);
            throw new HttpStatusException(status,code,msg);
        }
        return ParseLauncherRelease(body);
    }

    internal static async Task<object[]> ReadItemsFeed(string url,CancellationToken token){
        var doc=await GetEnvelope(url,token,6).ConfigureAwait(false);
        if(!doc.TryGetValue("items",out object rows)||!(rows is object[] list)||list.Any(item=>!(item is Dictionary<string,object>)))
            return null;
        return list.Take(500).ToArray();
    }

    internal static async Task<object[]> ReadStatusFeed(string url,CancellationToken token){
        var doc=await GetEnvelope(url,token,6).ConfigureAwait(false);
        string state=doc.TryGetValue("status",out object st)?Convert.ToString(st,CultureInfo.InvariantCulture):"";
        if(state!="online"&&state!="maintenance"&&state!="offline")return null;
        var counts=doc.TryGetValue("counts",out object cntObj)?cntObj as Dictionary<string,object>:null;
        var entry=new Dictionary<string,object>{
            {"state",state},
            {"checkedAt",doc.TryGetValue("checked_at",out object ca)?ca:null},
            {"onlinePlayers",ReadIntOrNull(counts,"online_players")},
            {"activeLobbies",ReadIntOrNull(counts,"active_lobbies")},
            {"liveMatches",ReadIntOrNull(counts,"live_matches")},
            {"divisionsPlayers",null}
        };
        return new object[]{entry};
    }

    internal static async Task<object[]> ReadChangelogFeed(string url,CancellationToken token){
        using var req=new HttpRequestMessage(HttpMethod.Get,url);
        var (status,body)=await SendAsync(req,token,6).ConfigureAwait(false);
        if(status!=HttpStatusCode.OK){
            var (code,msg)=ParseError(body);
            throw new HttpStatusException(status,code,msg);
        }
        var doc=Program.Json.DeserializeObject(body) as Dictionary<string,object>;
        if(doc==null)return null;
        if(doc.TryGetValue("ok",out object okObj)&&okObj is bool ok){
            if(!ok)return null;
            var list=new List<object>();
            if(doc.TryGetValue("announcements",out object annObj)&&annObj is object[] anns){
                foreach(var row in anns.OfType<Dictionary<string,object>>()){
                    string title=ReadStr(row,"title");
                    if(title.Length==0)continue;
                    list.Add(new Dictionary<string,object>{
                        {"id",ReadStr(row,"id")},
                        {"category","announcement"},
                        {"title",title},
                        {"body",ReadStr(row,"body")},
                        {"at",row.TryGetValue("published_at",out object pa)?pa:null},
                        {"priority",2}
                    });
                }
            }
            if(doc.TryGetValue("items",out object itemsObj)&&itemsObj is object[] items){
                foreach(var row in items.OfType<Dictionary<string,object>>()){
                    string comp=ReadStr(row,"component");
                    string ver=ReadStr(row,"version");
                    string title=(comp+" "+ver).Trim();
                    if(title.Length==0)title=ReadStr(row,"id");
                    var entries=row.TryGetValue("entries",out object eObj)&&eObj is object[] arr
                        ?string.Join("\n",arr.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture)).Where(x=>!string.IsNullOrWhiteSpace(x)))
                        :"";
                    if(title.Length==0)continue;
                    list.Add(new Dictionary<string,object>{
                        {"id",ReadStr(row,"id")},
                        {"category",comp.Length>0?comp:"release"},
                        {"title",title},
                        {"body",entries},
                        {"at",row.TryGetValue("published_at",out object pa)?pa:null},
                        {"priority",1}
                    });
                }
            }
            return list.Take(500).ToArray();
        }
        if(doc.TryGetValue("items",out object legacy)&&legacy is object[] legacyList&&legacyList.All(x=>x is Dictionary<string,object>))
            return legacyList.Take(500).ToArray();
        return null;
    }

    static string ReadStr(Dictionary<string,object> d,string key)=>
        d!=null&&d.TryGetValue(key,out object v)&&v!=null?Convert.ToString(v,CultureInfo.InvariantCulture).Trim():"";

    static object ReadIntOrNull(Dictionary<string,object> d,string key){
        if(d==null||!d.TryGetValue(key,out object v)||v==null)return null;
        try{return Convert.ToInt32(v,CultureInfo.InvariantCulture);}catch{return null;}
    }
}
}
