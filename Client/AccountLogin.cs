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

    internal static async Task<(string url,bool fallback)> Resolve(Config cfg,Func<object> readUser,CancellationToken token){
        string page=new Uri(cfg.portal).GetLeftPart(UriPartial.Path).TrimEnd('/')+"/id/account/";
        try{
            string id=PlayerId(readUser());
            if(id!=null){
                string code=await WebApi.RequestAccountCode(cfg.webApi,id,token).ConfigureAwait(false);
                if(code!=null)return (page+"#code="+Uri.EscapeDataString(code),false);
            }
        }catch(Exception) when(!token.IsCancellationRequested){
            // Registry and response errors may contain private data.
        }
        token.ThrowIfCancellationRequested();
        return (page,true);
    }
}
}
