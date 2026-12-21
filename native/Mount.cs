using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Xml.Linq;
namespace TeleDrive;

sealed class Mount(Vault v) {
    WebApplication web;
    string origin;
    readonly string route="/"+Store.Hex(Store.Random(24));
    readonly string secret=Store.Hex(Store.Random(32));
    readonly HttpClient rc=new(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromSeconds(4)};
    Process proc;
    IntPtr job;
    int port;
    int readers;
    volatile bool closing;
    readonly SemaphoreSlim bridge=new(1);
    public string Letter {get;private set;}
    public volatile string ErrorText="";
    public bool Lost=>!closing&&proc!=null&&(proc.HasExited||(Letter!=null&&(GetLogicalDrives()&(1<<(Letter[0]-65)))==0));
    public const long Capacity=1L<<50;
    [DllImport("kernel32")]static extern uint GetLogicalDrives();
    [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern IntPtr CreateJobObjectW(IntPtr attr,string name);
    [DllImport("kernel32")]static extern bool SetInformationJobObject(IntPtr h,int kind,byte[] data,int length);
    [DllImport("kernel32")]static extern bool AssignProcessToJobObject(IntPtr h,IntPtr proc);
    [DllImport("kernel32")]static extern bool CloseHandle(IntPtr h);
    [DllImport("shell32",CharSet=CharSet.Unicode)]static extern void SHChangeNotify(int code,int flags,[MarshalAs(UnmanagedType.LPWStr)]string path,IntPtr none);
    public void Announce(){if(Letter!=null)SHChangeNotify(0x100,0x2005,Letter+"\\",IntPtr.Zero);}
    public async Task Start(string preferred=""){
        var exe=Path.Combine(AppContext.BaseDirectory,"rclone.exe");
        if(!File.Exists(exe)){
            using var resource=typeof(Mount).Assembly.GetManifestResourceStream("Drive.Rclone")??throw new FileNotFoundException();
            var directory=Path.Combine(Pref.Root,"tools","1.76.1");
            Directory.CreateDirectory(directory);
            exe=Path.Combine(directory,"rclone.exe");
            if(!File.Exists(exe)){
                string tmp=Path.Combine(directory,Guid.NewGuid().ToString("N")+".tmp");
                try{
                    using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        await resource.CopyToAsync(output);
                    File.Move(tmp,exe);
                }finally{File.Delete(tmp);}
            }
        }
        using(var f=File.OpenRead(exe))
            if(Store.Hex(await SHA256.HashDataAsync(f))!="a85e45ea173c71fba29698c784a2af6173a3baafc522e67b409c3de6c4ad80c7")
                throw new Notice(L("Перевір rclone.exe з комплекту.","Check the bundled rclone.exe."));
        var letter=(preferred.TrimEnd(':')+"TYXWVUSRQPONMLKJIHGFED").First(ch=>(GetLogicalDrives()&(1<<(ch-65)))==0)+":";
        try{
            var builder=WebApplication.CreateSlimBuilder(new WebApplicationOptions{Args=[],ContentRootPath=AppContext.BaseDirectory});
            builder.Logging.ClearProviders();
            builder.WebHost.UseKestrel(k=>{
                k.AddServerHeader=false;
                k.Limits.MaxRequestBodySize=null;
                k.Limits.MaxConcurrentConnections=32;
                k.Listen(IPAddress.Loopback,0);
            });
            web=builder.Build(); web.Run(Handle);await web.StartAsync();
            origin=web.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.Single();
            using(var tcp=new TcpListener(IPAddress.Loopback,0)){tcp.Start();port=((IPEndPoint)tcp.LocalEndpoint).Port;}
            var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
                WorkingDirectory=AppContext.BaseDirectory,RedirectStandardError=true,RedirectStandardOutput=true,RedirectStandardInput=true};
            foreach(var k in psi.Environment.Keys.ToArray())if(k.StartsWith("RCLONE_",StringComparison.OrdinalIgnoreCase))psi.Environment.Remove(k);
            psi.Environment["RCLONE_CONFIG_SVII_TYPE"]="webdav";
            psi.Environment["RCLONE_CONFIG_SVII_VENDOR"]="rclone";
            psi.Environment["RCLONE_CONFIG_SVII_URL"]=origin+route+"/";
            psi.Environment["RCLONE_RC_USER"]="svii";
            psi.Environment["RCLONE_RC_PASS"]=secret;psi.Environment["NO_PROXY"]="127.0.0.1,localhost";
            foreach(var a in new[]{"mount","svii:",letter,"--config","NUL","--volname",Brand,"--vfs-disk-space-total-size","1P","--vfs-cache-mode","off","--no-modtime","--no-checksum","--dir-cache-time","3s","--poll-interval","0","--buffer-size","4M","--vfs-read-chunk-size","16M","--attr-timeout","1s","--rc","--rc-addr","127.0.0.1:"+port,"--log-level","ERROR"})psi.ArgumentList.Add(a);
            proc=Process.Start(psi);proc.BeginErrorReadLine();proc.BeginOutputReadLine();
            job=CreateJobObjectW(IntPtr.Zero,null);
            byte[] flags=new byte[144];flags[17]=0x20;
            if(job==IntPtr.Zero||!SetInformationJobObject(job,9,flags,144)||!AssignProcessToJobObject(job,proc.Handle))throw new IOException();
            for(int i=0;i<100&&!proc.HasExited;i++){
                await Task.Delay(140);
                if((GetLogicalDrives()&(1<<(letter[0]-65)))==0)continue;
                var d=new DriveInfo(letter);
                try{if(d.DriveType==DriveType.Fixed&&d.IsReady&&d.VolumeLabel==Brand&&d.TotalSize==Capacity){
                    Letter=letter;Announce();return;
                }}catch(IOException){}
            }
            throw new Notice(L("Не вдалося підключити диск. Перевір WinFsp.","Could not mount the drive. Check WinFsp."));
        }catch{await StopCore();throw;}
    }
    async Task<string> Cmd(string name){
        using var msg=new HttpRequestMessage(HttpMethod.Post,$"http://127.0.0.1:{port}/"+name);
        msg.Headers.Authorization=new("Basic",Convert.ToBase64String(Encoding.ASCII.GetBytes("svii:"+secret)));
        msg.Content=new StringContent("{}",Encoding.UTF8,"application/json");
        using var res=await rc.SendAsync(msg);
        res.EnsureSuccessStatusCode();return await res.Content.ReadAsStringAsync();
    }
    public async Task Stop(){
        if(!bridge.Wait(0))throw new Notice(L("Триває копіювання в Провіднику.","Explorer copy in progress."));
        try{
            closing=true;
            if(readers>0||v.Writing)throw new IOException();
            if(!proc.HasExited){
                var data=JsonNode.Parse(await Cmd("vfs/stats"));
                if(data["inUse"]?.GetValue<int>()>1)throw new IOException();
            }
        }catch{closing=false;throw new Notice(L("Закрий файли на диску й дочекайся завершення копіювання.","Close open files and wait for copying to finish."));}
        finally{bridge.Release();}
        await StopCore();
    }
    async Task StopCore(){
        closing=true;
        if(proc!=null&&!proc.HasExited)try{await Cmd("core/quit");await proc.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(4));}
        catch{try{if(!proc.HasExited)proc.Kill();}catch{}}
        if(job!=IntPtr.Zero)CloseHandle(job);
        job=IntPtr.Zero;Letter=null;rc.Dispose();
        if(web!=null){await web.StopAsync();await web.DisposeAsync();}
        proc?.Dispose();
    }
    string PathOf(string raw){
        if(raw.StartsWith("http",StringComparison.OrdinalIgnoreCase)){
            if(!raw.StartsWith(origin+route+"/",StringComparison.Ordinal))throw new InvalidDataException();
            raw=raw[origin.Length..];
        }
        if(!raw.StartsWith(route+"/",StringComparison.Ordinal)&&raw!=route)throw new InvalidDataException();
        var path=Uri.UnescapeDataString(raw[route.Length..]).TrimEnd('/');
        if(path=="")return "";
        Vault.Valid(path);
        var parent=Vault.Parent(path);
        return (v.Find(parent)??parent)+path[parent.Length..];
    }
    async Task Handle(HttpContext c){
        var req=c.Request;var res=c.Response;
        res.Headers.CacheControl="no-store";
        try{
            if(closing||req.Host.Value!=origin?[7..]||req.Headers.ContainsKey("Origin")||req.Headers.ContainsKey("Sec-Fetch-Site")||req.QueryString.HasValue||!req.Path.StartsWithSegments(route)){
                res.StatusCode=403;return;
            }
            string path=PathOf(req.Path.ToUriComponent());
            var key=v.Find(path)??path;
            v.Data.items.TryGetValue(key,out var item);
            if(key=="")item=new Entry{dir=true};
            switch(req.Method){
                case "OPTIONS":
                    res.Headers["DAV"]="1";
                    res.Headers.Allow="GET, HEAD, PROPFIND, PUT, MKCOL, MOVE, OPTIONS";
                    return;
                case "PROPFIND":
                    if(item==null){res.StatusCode=404;return;}
                    XNamespace d="DAV:";
                    var root=new XElement(d+"multistatus",new XAttribute(XNamespace.Xmlns+"D",d));
                    void Add(string p,Entry e){
                        string href=route+string.Join("/",p.Split('/').Select(Uri.EscapeDataString))+(e.dir?"/":"");
                        var time=DateTimeOffset.FromUnixTimeSeconds(e.time);
                        var props=new XElement(d+"prop",new XElement(d+"displayname",p==""?Brand:Path.GetFileName(p)),
                            new XElement(d+"resourcetype",e.dir?new XElement(d+"collection"):null),
                            new XElement(d+"getcontentlength",e.size),new XElement(d+"getcontenttype",e.dir?"httpd/unix-directory":"application/octet-stream"),
                            new XElement(d+"getlastmodified",time.ToString("R")),new XElement(d+"creationdate",time.UtcDateTime.ToString("O")),
                            new XElement(d+"getetag",$"\"{e.time}-{e.size}\""));
                        root.Add(new XElement(d+"response",new XElement(d+"href",href),new XElement(d+"propstat",props,new XElement(d+"status","HTTP/1.1 200 OK"))));
                    }
                    Add(key,item);
                    if(item.dir&&req.Headers["Depth"]!="0")foreach(var pair in v.Data.items)if(Vault.Parent(pair.Key)==key)Add(pair.Key,pair.Value);
                    res.StatusCode=207;res.ContentType="application/xml; charset=utf-8";res.Headers["DAV"]="1";
                    await res.WriteAsync(root.ToString(SaveOptions.DisableFormatting));return;
                case "HEAD":case "GET":
                    if(item==null||item.dir){res.StatusCode=404;return;}
                    long start=0,end=item.size;
                    if(req.Headers.Range.Count>0){
                        var m=Regex.Match(req.Headers.Range.ToString(),@"^bytes=(\d+)-(\d*)$");
                        if(!m.Success||(start=long.Parse(m.Groups[1].Value))>=end){res.StatusCode=416;return;}
                        if(m.Groups[2].Length>0)end=Math.Min(end,long.Parse(m.Groups[2].Value)+1);
                        if(end<=start){res.StatusCode=416;return;}
                        res.StatusCode=206;res.Headers.ContentRange=$"bytes {start}-{end-1}/{item.size}";
                    }
                    res.Headers.AcceptRanges="bytes";res.Headers.LastModified=DateTimeOffset.FromUnixTimeSeconds(item.time).ToString("R");
                    res.ContentLength=end-start;res.ContentType="application/octet-stream";
                    if(req.Method=="GET"){
                        Interlocked.Increment(ref readers);
                        try{if(closing){c.Abort();return;}await v.Read(item,res.Body,start,end,c.RequestAborted);}
                        finally{Interlocked.Decrement(ref readers);}
                    }
                    return;
            }
            await bridge.WaitAsync(c.RequestAborted);
            try{
                if(closing||key==""){res.StatusCode=403;return;}
                switch(req.Method){
                    case "PUT":
                        if(req.Headers.ContainsKey("Content-Range")||item!=null&&!item.empty){res.StatusCode=412;return;}
                        await v.Stage(key,req.Body,req.ContentLength,c.RequestAborted);res.StatusCode=item==null?201:204;break;
                    case "MKCOL":
                        if(v.Find(path)!=null){res.StatusCode=405;return;}
                        v.Folder(path);res.StatusCode=201;break;
                    case "MOVE":v.Rename(key,PathOf(req.Headers["Destination"].ToString()));res.StatusCode=201;break;
                    default:res.StatusCode=405;break;
                }
            }finally{bridge.Release();}
        }catch(Exception ex){
            if(ex is not OperationCanceledException)ErrorText=Error(ex);
            if(!res.HasStarted){res.ContentLength=null;res.StatusCode=ex is Notice?409:500;}else c.Abort();
        }
    }
}
