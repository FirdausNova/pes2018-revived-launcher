using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Revived {
internal static class AccountLogin {
    internal static object ReadActiveUser() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",null);

    internal static string PlayerId(object activeUser){
        // Registry DWORDs are returned as signed Int32 values.
        if(!(activeUser is int raw)||raw==0)return null;
        return (76561197960265728L+unchecked((uint)raw)).ToString(CultureInfo.InvariantCulture);
    }

    // Only known notice keys may cross the WebView boundary.
    static string Notice(HttpStatusException error){
        switch(error.ErrorCode){
            case "INVALID_STEAM_ID":return "INVALID_PLAYER_ID";
            case "INVALID_JSON":case "INVALID_PLAYER_ID":case "INVALID_CONFIRM_TOKEN":
            case "CODE_REQUEST_DENIED":case "LINK_REQUEST_DENIED":case "HTTPS_REQUIRED":
            case "ORIGIN_NOT_ALLOWED":case "NO_ACTIVE_GAME_SESSION":case "MULTIPLE_ACTIVE_ACCOUNTS":
            case "PLAYER_PROFILE_MISSING":case "LINK_CONFLICT":case "ACCOUNT_ALREADY_LINKED":
            case "METHOD_NOT_ALLOWED":case "PAYLOAD_TOO_LARGE":case "RATE_LIMITED":case "SERVICE_UNAVAILABLE":
                return error.ErrorCode;
        }
        switch((int)error.StatusCode){
            case 405:return "METHOD_NOT_ALLOWED";
            case 413:return "PAYLOAD_TOO_LARGE";
            case 429:return "RATE_LIMITED";
            case 503:return "SERVICE_UNAVAILABLE";
            default:return "fallback";
        }
    }

    internal static async Task<(string url,bool fallback,string notice)> Resolve(Config cfg,Func<object> readUser,
        CancellationToken token,Func<string,Task<bool>> askLink=null){
        string page=new Uri(cfg.portal).GetLeftPart(UriPartial.Path).TrimEnd('/')+"/id/account/";
        try{
            string id=await Task.Run(()=>PlayerId(readUser()),token);
            if(id==null)return (page,true,"INVALID_PLAYER_ID");
            string code;
            try{
                code=await WebApi.RequestAccountCode(cfg.webApi,id,token);
            }catch(HttpStatusException e) when((int)e.StatusCode==403&&e.ErrorCode=="CODE_REQUEST_DENIED"&&askLink!=null){
                // A denial can also mean policy restrictions. Offer linking only once.
                if(!await askLink(null))return (page,true,null);
                var preview=await WebApi.PreviewLink(cfg.webApi,id,token);
                if(preview.confirmToken!=null){
                    if(!await askLink(preview.name))return (null,false,null);
                    await WebApi.ConfirmLink(cfg.webApi,id,preview.confirmToken,token);
                }
                code=await WebApi.RequestAccountCode(cfg.webApi,id,token);
            }
            if(code!=null)return (page+"#code="+Uri.EscapeDataString(code),false,null);
        }catch(HttpStatusException e){
            return (page,true,Notice(e));
        }catch(OperationCanceledException) when(!token.IsCancellationRequested){
            return (page,true,"timeout");
        }catch(Exception) when(!token.IsCancellationRequested){
            // Registry and response errors may contain private data.
        }
        token.ThrowIfCancellationRequested();
        return (page,true,"fallback");
    }
}
}
