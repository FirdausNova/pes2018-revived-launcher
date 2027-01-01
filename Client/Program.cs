using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("PES 2018 Revived Connect")]
[assembly: AssemblyProduct("PES 2018 Revived Connect")]
[assembly: AssemblyVersion("1.3.0.0")]
#if TEST
[assembly: AssemblyFileVersion("1.5.0.0")]
#else
[assembly: AssemblyFileVersion("1.3.0.0")]
#endif

namespace Revived {
internal static class Program {
    internal static bool Verify,VerifyFeeds;
    internal static string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Revived","Connect");
    internal static Stream Resource(string key) => Assembly.GetExecutingAssembly().GetManifestResourceStream(key) ?? throw new FileNotFoundException(key);
    internal static byte[] Bytes(string key) {
        using(var r=Resource(key)) using(var ms=new MemoryStream()){r.CopyTo(ms);return ms.ToArray();}
    }
    internal static string Read(string key)=>Encoding.UTF8.GetString(Bytes(key)).TrimStart('\uFEFF');
    internal static JavaScriptSerializer Json => new JavaScriptSerializer{MaxJsonLength=3000000,RecursionLimit=24};
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr id);
    [STAThread] static int Main(string[] args) {
        if(args.Length==3&&args[0]=="--apply-release")return ReleaseUpdate.Apply(args);
        if(args.Length==2&&args[0]=="--updated")Guid.TryParseExact(args[1],"N",out ReleaseUpdate.Arrival);
        VerifyFeeds=args.Length==1&&args[0]=="--verify-feeds";
        Verify=VerifyFeeds||(args.Length==1&&args[0]=="--verify-ui");
        if(Verify)Data=Path.Combine(Path.GetTempPath(),"R18View-"+Process.GetCurrentProcess().Id);
        try {
            try {SetProcessDpiAwarenessContext(new IntPtr(-4));} catch(EntryPointNotFoundException){}
            AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
                string n=new AssemblyName(e.Name).Name;
                return n=="Microsoft.Web.WebView2.Core"||n=="Microsoft.Web.WebView2.WinForms"?Assembly.Load(Bytes(n+".dll")):null;
            };
            using var mutex=new Mutex(true,@"Local\R18.Connect.Desktop"+(Verify?"Test":""),out bool first);
            if(!first){ MessageBox.Show("Revived Connect sudah berjalan.");return 0;}
            Directory.CreateDirectory(Data);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Run();
            return Environment.ExitCode;
        } catch(Exception e) {
            if(Verify){Directory.CreateDirectory(Data);File.WriteAllText(Path.Combine(Data,"fatal.txt"),e.ToString());return 1;}
            MessageBox.Show(e.GetBaseException().Message,"Revived Connect",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;
        }
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run(){ Application.Run(new Shell()); }
}
internal partial class Shell: Form {
    const string Root="https://app.revived.invalid/";
    static readonly Regex AssetRoute=new Regex("^assets/(club|player)/[0-9]{1,7}\\.png$",RegexOptions.CultureInvariant);
    readonly ConcurrentDictionary<string,byte[]> assetCache=new ConcurrentDictionary<string,byte[]>();
    readonly WebView2 view=new WebView2{Dock=DockStyle.Fill,DefaultBackgroundColor=Color.FromArgb(12,22,31)};
    readonly Config cfg;
    readonly string pref=Path.Combine(Program.Data,"game-folder.txt");
    readonly CancellationTokenSource lifetime=new CancellationTokenSource();
    CancellationTokenSource transfer;
    string folder="";
    bool changing,testing,fetching,catalogLoading,launching,preparing;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        int dark=1;
        DwmSetWindowAttribute(Handle,20,ref dark,4);
    }
    PatchManager patches;
    public Shell(){
        cfg=Config.Load();
        Text="PES 2018 Revived Connect";
        BackColor=view.DefaultBackgroundColor;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;
        var work=Screen.PrimaryScreen.WorkingArea;
        double scale=DeviceDpi/96.0;
        Size=new Size(Math.Min(work.Width,(int)(1120*scale)),Math.Min(work.Height,(int)(742*scale)));
        MinimumSize=new Size(720,530);
        if(File.Exists(pref))folder=File.ReadAllText(pref).Trim();
        patches=new PatchManager(cfg,Program.Data);
        Controls.Add(view);
        if(Program.Verify){ShowInTaskbar=false;Opacity=0;ClientSize=new Size(1100,690);}
        Shown+=Start;
        FormClosing+=(s,e)=>{
            if(changing||committing||preparing&&!updating){e.Cancel=true;return;}
            if(transfer!=null){closing=true;transfer.Cancel();e.Cancel=true;return;}
            lifetime.Cancel();
        };
    }
    async void Start(object sender,EventArgs e){
        try{
            string sdk=Path.Combine(Program.Data,"WebView2-1.0.4402.50");
            Directory.CreateDirectory(sdk);
            string loader=Path.Combine(sdk,"WebView2Loader.dll");
            byte[] bytes=Program.Bytes("WebView2Loader.dll");
            if(!File.Exists(loader)||!File.ReadAllBytes(loader).SequenceEqual(bytes))File.WriteAllBytes(loader,bytes);
            CoreWebView2Environment.SetLoaderDllFolderPath(sdk);
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Program.Data,"WebView"));
            await view.EnsureCoreWebView2Async(env);
            var w=view.CoreWebView2;
            w.Settings.AreDevToolsEnabled=false;w.Settings.AreDefaultContextMenusEnabled=false;
            w.Settings.IsStatusBarEnabled=false;w.Settings.IsZoomControlEnabled=false;
            w.Settings.AreBrowserAcceleratorKeysEnabled=false;
            w.NavigationStarting+=(o,a)=>{a.Cancel=a.Uri!=Root+"index.html";};
            w.NewWindowRequested+=(o,a)=>a.Handled=true;
            w.PermissionRequested+=(o,a)=>a.State=CoreWebView2PermissionState.Deny;
            w.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
            w.WebResourceRequested+=async (o,a)=>{
                var url=a.Request.Uri;
                var key=url.StartsWith(Root,StringComparison.Ordinal)?url.Substring(Root.Length):"";
                string avatarMime=WebApi.AvatarMime(key);
                if(avatarMime!=null||AssetRoute.IsMatch(key)){
                    if(assetCache.TryGetValue(key,out byte[] hit)){
                        a.Response=hit==null?env.CreateWebResourceResponse(null,404,"Not Found","Cache-Control: no-store"):
                            env.CreateWebResourceResponse(new MemoryStream(hit),200,"OK","Content-Type: image/png\r\nCache-Control: public, max-age=86400");
                        return;
                    }
                    var deferral=a.GetDeferral();
                    try{
                        var fetched=await FetchAsset(key,avatarMime!=null);
                        if(fetched.Bytes!=null){
                            // Let the browser cache larger avatars instead of retaining up to 1 GiB here.
                            if(avatarMime==null&&assetCache.Count<512)assetCache[key]=fetched.Bytes;
                            a.Response=env.CreateWebResourceResponse(new MemoryStream(fetched.Bytes),200,"OK","Content-Type: "+(avatarMime??"image/png")+"\r\nX-Content-Type-Options: nosniff\r\nCache-Control: public, max-age=86400");
                        }else if(fetched.CacheNegative){
                            if(avatarMime==null&&assetCache.Count<512)assetCache[key]=null;
                            a.Response=env.CreateWebResourceResponse(null,404,"Not Found","Cache-Control: no-store");
                        }else{
                            a.Response=env.CreateWebResourceResponse(null,503,"Service Unavailable","Cache-Control: no-store");
                        }
                    }catch{
                        a.Response=env.CreateWebResourceResponse(null,503,"Service Unavailable","Cache-Control: no-store");
                    }finally{deferral.Complete();}
                    return;
                }
                var mime=Path.GetExtension(key) switch{
                    ".html"=>"text/html; charset=utf-8",".js"=>"application/javascript; charset=utf-8",".css"=>"text/css; charset=utf-8",
                    ".woff2"=>"font/woff2",".png"=>"image/png",".jpg"=>"image/jpeg",_=>null};
                var stream=mime==null?null:Assembly.GetExecutingAssembly().GetManifestResourceStream(key);
                a.Response=stream==null?env.CreateWebResourceResponse(null,404,"Not Found",""):
                    env.CreateWebResourceResponse(stream,200,"OK","Content-Type: "+mime+"\r\nCache-Control: no-store");
            };
            w.WebMessageReceived+=OnCommand;
            if(Program.Verify)w.NavigationCompleted+=Preview;
            w.Navigate(Root+"index.html");
        }catch(Exception ex){
            if(Program.Verify){File.WriteAllText(Path.Combine(Program.Data,"fatal.txt"),ex.ToString());Environment.ExitCode=1;}
            else MessageBox.Show(this,"WebView2 tidak dapat dibuka.\n"+ex.GetBaseException().Message,Text);
            Close();
        }
    }
    async void Preview(object sender,CoreWebView2NavigationCompletedEventArgs args){
        try{
            var web=view.CoreWebView2;
            await Task.Delay(850);
            if(Program.VerifyFeeds){
                await Task.WhenAll(Feeds(),RefreshPacks());
                await Task.Delay(250);
            }
            foreach(int page in new[]{0,6,1,2,3,4,5,7}){
                await web.ExecuteScriptAsync("go("+page+")");await Task.Delay(370);
                var body=await web.ExecuteScriptAsync("document.querySelector('.screen18').innerText");
                File.AppendAllText(Path.Combine(Program.Data,"screens.txt"),body+Environment.NewLine);
                if(body=="null"||body.Length<5)throw new Exception("Empty view "+page);
                using var output=File.Create(Path.Combine(Program.Data,"screen"+page+".png"));
                await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,output);
                if(page==5&&Program.VerifyFeeds){
                    var simulated=await web.ExecuteScriptAsync(@"(()=>{
                        if(!packages.length)return false;
                        const p=packages[0];
                        Object.assign(p,{installed:true,previous:'1.0',update:true});
                        draw();return !!panel.querySelector('button[data-act^=""update:""]');
                    })()");
                    if(simulated=="null")throw new Exception("Patch view check");
                    if(simulated=="true"){
                        await Task.Delay(200);
                        using var preview=File.Create(Path.Combine(Program.Data,"update.png"));
                        await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,preview);
                        Packages();await Task.Delay(100);
                    }
                }
            }
            if(Program.VerifyFeeds){
                await web.ExecuteScriptAsync(@"window.beforeTransferTest={game,status,packages,catalog};
                    release={known:true,newer:false,mandatory:false};game={found:true,backup:true};status={online:true,gate:true,routes:8,ms:12};
                    catalog=true;packages=[{name:'club.cpk',title:'Klub musim 2017/18',required:true,pending:true,update:true}];go(0);");
                foreach(var stage in new[]{"required","download"}){
                    if(stage=="download")await web.ExecuteScriptAsync(@"progress={id:'club.cpk',title:packages[0].title,
                        phase:'download',number:1,count:2,bytes:89128960,total:142348251,value:62,rate:8245678,eta:7};draw();");
                    await Task.Delay(250);
                    var ok=await web.ExecuteScriptAsync(stage=="required"?
                        @"!!panel.querySelector('[data-act=""required""]')&&!panel.querySelector('[data-act=""play""]')&&!!panel.querySelector('[data-act=""offline""]')":
                        @"panel.querySelector('progress')?.value===62&&!!panel.querySelector('[data-act=""cancel""]')");
                    if(ok!="true")throw new Exception("Home check: "+stage);
                    using var shot=File.Create(Path.Combine(Program.Data,stage+".png"));
                    await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,shot);
                }
                foreach(var mode in new[]{"paused","repair","mandatory","expired"}){
                    var script=mode switch{
                        "paused"=>@"progress.phase='paused';draw();return !!panel.querySelector('[data-act=resume]')",
                        "repair"=>@"progress=null;packages=window.beforeTransferTest.packages;scan=[
                            {title:'Klub musim 2017/18',name:'club.cpk',state:'valid',repairable:false},
                            {title:'Wajah pemain',name:'faces.cpk',state:'changed',repairable:true},
                            {title:'Malam di Kyiv',name:'pitch.cpk',state:'missing',repairable:true}];
                            selected.add('pitch.cpk');go(5);return panel.querySelectorAll('[data-repair]:checked').length===1",
                        "mandatory"=>@"scan=null;selected.clear();release={known:true,mandatory:true,newer:true,latest:'1.4.0'};go(0);
                            return !!panel.querySelector('[data-act=upgrade]')&&!panel.querySelector('[data-act=play]')",
                        _=>@"release={known:false};draw();return !!panel.querySelector('[data-act=offline]')&&!panel.querySelector('[data-act=play]')"
                    };
                    if(await web.ExecuteScriptAsync("(()=>{"+script+"})()")!="true")throw new Exception("State "+mode);
                    await Task.Delay(280);
                    using var pic=File.Create(Path.Combine(Program.Data,mode+".png"));
                    await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,pic);
                }
                await web.ExecuteScriptAsync(@"release={known:true,newer:true,mandatory:false,latest:'1.4.0'};progress=null;packages=[{pending:false,required:false,update:true}];draw()");
                string test=await web.ExecuteScriptAsync(@"(()=>{
                    go(0);
                    if(!panel.querySelector('[data-act=""play""]'))return 'Optional update blocked Play';
                    ({game,status,catalog}=window.beforeTransferTest);packages=[];
                    const pair=panel.querySelector('.livePair');
                    if(!pair)return 'Missing live score';
                    const rect=el=>el.getBoundingClientRect();
                    const [home,score,away]=Array.from(pair.children,rect);
                    const label=rect(panel.querySelector('.liveLabel'));
                    const midY=r=>r.top+r.height/2;
                    if([label,home,away].some(r=>Math.abs(midY(r)-midY(score))>0.5)
                        ||Math.abs(home.width-away.width)>0.5
                        ||Math.abs((score.left-home.right)-(away.left-score.right))>0.5)return 'Live score alignment';
                    const originalGame=game,originalStatus=status;
                    game={found:false};status={routes:0};
                    const has=cmd=>playControls().includes('data-act=""'+cmd+'""');
                    if(!has('connect')||!has('folder'))return 'First launch';
                    game={found:true};
                    if(!has('connect')||!has('offline'))return 'Server offline';
                    status={routes:8,online:true,gate:true};game.backup=true;
                    if(!has('play')||!has('disconnect')||has('connect'))return 'Connected';
                    status.online=false;
                    if(!has('offline')||!has('disconnect'))return 'Offline after Connect';
                    game=originalGame;status=originalStatus;packages=window.beforeTransferTest.packages;
                    game={...originalGame,community:false};
                    go(6);
                    if(document.querySelector('[data-go=""1""]').hidden||document.querySelector('[data-go=""2""]').hidden)return 'Nav hidden';
                    if(panel.querySelectorAll('.dash18 .panel18').length!==2)return 'Activity cards';
                    go(1);
                    if(panel.querySelector('.filters')||!panel.querySelector('.line'))return 'Results-only Matches';
                    go(2);
                    if(panel.querySelector('.filters')||!panel.querySelector('.stand tbody tr'))return 'Divisions-only Rankings';
                    game=originalGame;
                    go(2);
                    if(!document.querySelector('[data-act=""league:1""][aria-pressed=true]'))return 'PvP';
                    s.league=2;draw();
                    if(!document.querySelector('[data-act=""league:2""][aria-pressed=true]'))return 'VS COM';
                    for(const code of langCodes){
                        lang=code;
                        for(const i of [0,1,2,3,4,5,6,7]){
                            go(i);
                            if(!panel.innerText.trim()||panel.scrollWidth>panel.clientWidth+3)return code+' '+i;
                        }
                    }
                    return 'pass';
                })()");
                File.WriteAllText(Path.Combine(Program.Data,"languages.txt"),test);
                if(test!="\"pass\"")throw new Exception("UI check: "+test);
            }
        }catch(Exception ex){File.WriteAllText(Path.Combine(Program.Data,"fatal.txt"),ex.ToString());Environment.ExitCode=1;}
        finally{Close();}
    }
    Task<AssetFetchResult> FetchAsset(string key,bool avatar){
        string assetBase=cfg.HasCommunity?cfg.community:cfg.webApi;
        if(string.IsNullOrWhiteSpace(assetBase))return Task.FromResult(new AssetFetchResult(null,false));
        if(avatar)return WebApi.FetchAvatar(assetBase,key,lifetime.Token);
        return WebApi.FetchAssetPng(assetBase.TrimEnd('/')+"/"+key,lifetime.Token,15000);
    }
    void Send(string kind,object data){
        if(!lifetime.IsCancellationRequested && !view.IsDisposed && view.CoreWebView2!=null)
            view.CoreWebView2.PostWebMessageAsJson(Program.Json.Serialize(new{kind,data}));
    }
    void Notify(string txt)=>Send("message",txt);
    TaskCompletionSource<bool> accountAnswer;
    string accountStep;
    async Task<bool> AskLink(string name){
        lifetime.Token.ThrowIfCancellationRequested();
        accountStep=name==null?"offer":"confirm";
        var answer=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        accountAnswer=answer;
        using var reg=lifetime.Token.Register(()=>answer.TrySetCanceled());
        try{
            Send("accountPrompt",new{step=accountStep,name});
            return await answer.Task;
        }finally{accountAnswer=null;}
    }
    bool openingAccount;
    async Task OpenAccount(){
        if(openingAccount)return;
        openingAccount=true;
        var doubleClick=Task.Delay(SystemInformation.DoubleClickTime);
        try{
            var target=await AccountLogin.Resolve(cfg,AccountLogin.ReadActiveUser,lifetime.Token,AskLink);
            if(lifetime.IsCancellationRequested)return;
            if(target.notice!=null)Send("accountNotice",target.notice);
            if(target.url==null)return;
            Process.Start(new ProcessStartInfo(target.url){UseShellExecute=true});
        }catch{
            // Never forward a browser exception containing the login URL to the UI.
            if(!lifetime.IsCancellationRequested)Send("accountNotice","browser");
        }finally{
            await doubleClick;
            openingAccount=false;
        }
    }
    bool Found=>!string.IsNullOrEmpty(folder)&&File.Exists(Path.Combine(folder,"PES2018.exe"));
    void Game(){
        Send("game",new{folder,found=Found,strict=cfg.requireCatalogForOnline,community=cfg.HasCommunity,ip=cfg.server,port=cfg.httpPort,gate=cfg.gatePort,stun=cfg.stunPort,relay=cfg.relayPort,backup=Network.HasBackup()});
    }
    CancellationTokenSource localScan;
    string scanFolder;
    Pack[] scanCatalog;
    void Packages(bool refresh=false){
        Send("packages",patches.List(folder));
        var catalog=patches.CatalogSnapshot();
        // A periodic catalog poll must not restart the same long-running file hash.
        if(refresh&&localScan!=null&&scanFolder==folder&&scanCatalog.Length==catalog.Length&&
            catalog.Select((p,i)=>PendingJob.Same(p,scanCatalog[i])).All(same=>same))return;
        localScan?.Cancel();
        if(Found)_=ScanPackages(folder,catalog);
    }
    async Task ScanPackages(string gameFolder,Pack[] catalog){
        using var scan=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        localScan=scan;scanFolder=gameFolder;scanCatalog=catalog;
        try{
            var rows=await Task.Run(()=>patches.ScanLocal(gameFolder,catalog,scan.Token),scan.Token);
            if(!scan.IsCancellationRequested)Send("localPacks",rows);
        }catch{
            if(!scan.IsCancellationRequested)Send("localPacks",null);
        }finally{if(localScan==scan)localScan=null;}
    }
    async Task<bool> AskLocal(string message,string name){
        string result=await view.CoreWebView2.ExecuteScriptAsync("tr("+Program.Json.Serialize(message)+")");
        string prompt=Program.Json.Deserialize<string>(result);
        return !string.IsNullOrWhiteSpace(prompt)&&Confirm(prompt+"\n\n"+name);
    }
    async Task InstallLocal(string id){
        preparing=true;
        try{
            var pack=patches.Get(id);
            var row=await Task.Run(()=>patches.CheckLocal(folder,pack,lifetime.Token));
            if(row.conflict){Packages();return;}
            if(row.duplicates.Length>0&&!await AskLocal("Duplikat ditemukan. Lanjutkan?",string.Join("\n",row.duplicates)))return;
            if(!await AskLocal(row.identical?"Daftarkan file yang sudah ada?":"Pasang paket ini?",id))return;
            findings=null;Send("scan",null);
            await Modify(()=>patches.Apply(folder,id,false,adopt:row.identical));
        }finally{preparing=false;}
    }
    bool PickGame(){
        using var picker=new OpenFileDialog{Title="Pilih PES2018.exe",Filter="PES 2018|PES2018.exe",CheckFileExists=true,RestoreDirectory=true};
        if(Found)picker.InitialDirectory=folder;
        if(picker.ShowDialog(this)!=DialogResult.OK)return false;
        if(!Path.GetFileName(picker.FileName).Equals("PES2018.exe",StringComparison.OrdinalIgnoreCase))throw new Exception("Pilih PES2018.exe.");
        findings=null;Send("scan",null);folder=Path.GetDirectoryName(picker.FileName);
        File.WriteAllText(pref,folder);Game();Packages();
        return true;
    }
    async Task Check(){
        if(testing)return;
        testing=true;Send("checking",true);
        try{ Game();Send("status",await Task.Run(()=>Network.Probe(cfg))); }
        finally {testing=false;Send("checking",false);}
    }
    static readonly string[] CommunityFeedKeys={"live","leaderboards","competitions","pvp","vscom"};
    async Task Feeds(){
        if(fetching)return;
        fetching=true;
        try {
            if(!cfg.HasCommunity)
                foreach(var key in CommunityFeedKeys)Send("feed",new{name=key,items=(object)null});
            var feeds=cfg.Endpoints().Select(async pair=>{
                object result=null;
                try{
                    result=pair.Key=="status"?await WebApi.ReadStatusFeed(pair.Value,lifetime.Token)
                        :pair.Key=="news"?await WebApi.ReadChangelogFeed(pair.Value,lifetime.Token)
                        :await WebApi.ReadItemsFeed(pair.Value,lifetime.Token);
                }catch{}
                Send("feed",new{name=pair.Key,items=result});
            });
            await Task.WhenAll(feeds);
        } finally {fetching=false;}
    }
    async Task<bool> RefreshPacks(){
        if(transfer!=null||changing||catalogLoading)return false;
        catalogLoading=true;
        try{await patches.Refresh(lifetime.Token);Send("catalog",true);return true;}
        catch(Exception){Send("catalog",false);return false;}
        finally{catalogLoading=false;Packages(refresh:true);}
    }
    async void OnCommand(object sender,CoreWebView2WebMessageReceivedEventArgs e){
        if(e.Source!=Root+"index.html"||lifetime.IsCancellationRequested)return;
        try{
            string[] parts=e.TryGetWebMessageAsString().Split(':');
            var command=parts[0];string id=parts.Length==2?parts[1]:"";
            if(Program.Verify){
                if(command=="ready"){
                    Game();Packages();Send("catalog",false);Send("checking",false);Send("status",new Status());
                    foreach(var key in cfg.Endpoints().Keys)Send("feed",new{name=key,items=(object)null});
                }
                return;
            }
            if(command=="accountAnswer"){
                if(parts.Length==3&&parts[1]==accountStep)accountAnswer?.TrySetResult(parts[2]=="yes");
                return;
            }
            if(changing||launching||preparing)return;
            if(initializing&&command!="ready"&&command!="offline"){Notify("Launcher sedang menyiapkan sesi.");return;}
            if(command=="cancel"||command=="pause"){StopJob(command=="cancel");return;}
            if(job!=null&&transfer==null&&new[]{"download","replace","required","update","install","remove","folder","repair","verify"}.Contains(command)){
                Notify("Lanjutkan atau batalkan antrean tersimpan dahulu.");return;
            }
            if(transfer!=null&&command=="catalog")return;
            if(transfer!=null&&command!="refresh"&&command!="check"){
                Notify("Tunggu proses patch selesai.");return;
            }
            if(catalogLoading&&(command=="resume"||command=="verify"||command=="repair"||command=="download"||command=="replace"||command=="install"||command=="remove"||command=="update"||command=="play"||command=="required")){
                Notify("Tunggu pemeriksaan katalog selesai.");return;
            }
            switch(command){
                case "ready":
                    await InitSession();break;
                case "refresh": await Task.WhenAll(Check(),Feeds(),RefreshPacks(),CheckVersion());break;
                case "version": await CheckVersion();break;
                case "upgrade": await UpgradeLauncher();break;
                case "resume": await Resume();break;
                case "verify": await InspectGame();break;
                case "repair": await Transfer("repair",id);break;
                case "check": await Check();break;
                case "catalog":await RefreshPacks();break;
                case "folder": PickGame();break;
                case "credits":
                    string credits=Path.Combine(Program.Data,"Credits.txt");
                    File.WriteAllText(credits,Program.Read("Credits.txt"),Encoding.UTF8);
                    Process.Start(new ProcessStartInfo(credits){UseShellExecute=true});break;
                case "account":await OpenAccount();break;
                case "rankings":
                    Process.Start(new ProcessStartInfo(cfg.portal.TrimEnd('/')+"/id/"+command+"/"){UseShellExecute=true});break;
                case "play":case "offline":
                    launching=true;
                    try{await Launch(command=="play");}
                    finally{launching=false;}
                    break;
                case "connect":case "disconnect":
                    bool undo=command=="disconnect";
                    if(!undo&&!Found&&!PickGame())return;
                    if(!Confirm(undo?"Pulihkan HOSTS dari cadangan Revived?":"Arahkan 8 domain PES 2018 ke "+cfg.server+"? Pengaturan tersimpan sampai Disconnect."))return;
                    await Modify(()=>Network.Change(cfg,undo));
                    await Check();break;

                case "download":case "replace":case "update":case "required":
                    await Transfer(command,id);break;
                case "install":
                    if(Found)await InstallLocal(id);
                    break;
                case "remove":
                    if(!Found||transfer!=null)return;
                    string name=patches.Title(id);
                    if(!Confirm("Copot "+name+"?\n"+folder+"\nTutup game lebih dulu. File yang diubah akan dicadangkan."))return;
                    findings=null;Send("scan",null);await Modify(()=>patches.Apply(folder,id,true));break;
            }
        }catch(OperationCanceledException){Notify("Dibatalkan.");}
        catch(Exception ex){Notify(ex.GetBaseException().Message);}
    }
    async Task Launch(bool online){
        if(!Found){Game();throw new Exception("Pilih PES2018.exe dulu.");}
        if(online){
            if(versionBusy)throw new IOException("Tunggu pemeriksaan versi selesai.");
            await CheckVersion();
            if(policy==null)throw new IOException("Versi belum dapat diperiksa. Gunakan Play Offline.");
            if(policy.release.Mandatory)throw new IOException("Perbarui launcher dahulu.");
            bool fresh=await RefreshPacks();
            if(!fresh&&cfg.requireCatalogForOnline)throw new IOException("Katalog belum tersedia. Coba lagi atau gunakan Play Offline.");
            var needed=patches.RequiredMissing(folder);
            if(needed!=null)throw new IOException("Paket wajib berubah. Pilih Update di Beranda: "+needed);
            var result=await Task.Run(()=>Network.Probe(cfg));
            Send("status",result);
            if(!result.online||result.routes!=8||!result.gate)throw new Exception("Koneksi berubah. Periksa menu Koneksi.");
        }
        if(lifetime.IsCancellationRequested)return;
        string path=Path.Combine(folder,"PES2018.exe");
        if(!File.Exists(path))throw new Exception("PES2018.exe tidak ditemukan.");
        bool steam=File.Exists(Path.GetFullPath(Path.Combine(folder,@"..\..\appmanifest_592580.acf")));
        Process.Start(new ProcessStartInfo(steam?"steam://rungameid/592580":path){UseShellExecute=true,WorkingDirectory=folder});
        Notify("Membuka PES 2018…");
    }
    bool Confirm(string prompt)=> MessageBox.Show(this,prompt,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    async Task Modify(Action job){
        changing=true;Send("busy",true);
        try {await Task.Run(job);}
        finally{changing=false;Send("busy",false);Game();Packages();}
        Notify("Perubahan berhasil disimpan.");
    }
}
}
