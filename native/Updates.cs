using System.Diagnostics;
using System.Net;
using System.Net.Http;
using Microsoft.Win32;
namespace TeleDrive;

sealed record UpdatePackage(Version Version,string Hash,long Size,string Path);
sealed class Updates {
    public const string Repository="phla1zen/Tele2Drive-safe";
    public const string Latest="https://api.github.com/repos/"+Repository+"/releases/latest";
    public const string Releases="https://github.com/"+Repository+"/releases";
    public const string PublicKey="MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEULZvlFTRhr6Nf1N7SPUYXKnD1dqSHvJTLhoZ/8Men5baVTu70v5qkOvPIpY5QXfA3r1SNV4QfUFQrLPCgw9+gw==";
    public static readonly Version Current=Version.Parse(typeof(Updates).Assembly.GetName().Version.ToString(3));
    const int Limit=256*1024*1024;
    static readonly HttpClient http=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(45)};
    readonly HttpClient client;
    readonly string root,publicKey;
    readonly Version current;
    public Updates(){
        client=http;root=Path.Combine(Pref.Root,"updates");publicKey=PublicKey;current=Current;
    }
#if DEBUG
    internal Updates(HttpClient test,string path,string key,Version installed){
        client=test;root=path;publicKey=key;current=installed;
    }
#endif
    public static Version ParseTag(string tag){
        var match=Regex.Match(tag??"",@"\A(?:[vV]\.?)?((?:0|[1-9][0-9]{0,4})(?:\.(?:0|[1-9][0-9]{0,4})){2})\z");
        if(!match.Success||!Version.TryParse(match.Groups[1].Value,out var version)||
           version.Major>65535||version.Minor>65535||version.Build>65535)throw new InvalidDataException();
        return version;
    }
    static string FileName(Version version)=>$"tele2drive-safe-Setup-{version}-x64.exe";
    public static bool Installed(){
        const string uninstall=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{F05746D6-0C7F-478B-8767-2285B2D4D7FA}_is1";
        using var key=Registry.CurrentUser.OpenSubKey(uninstall);
        return key?.GetValue("InstallLocation") is string folder&&Path.IsPathFullyQualified(folder)&&
            Path.GetFullPath(Path.Combine(folder,Brand+".exe")).Equals(Environment.ProcessPath,StringComparison.OrdinalIgnoreCase)&&
            key.GetValue("DisplayVersion") as string==Current.ToString();
    }
    static void Require(bool ok){if(!ok)throw new InvalidDataException();}
    async Task<HttpResponseMessage> Get(string url,CancellationToken ct){
        var uri=new Uri(url);
        for(int n=0;n<4;n++){
            using var request=new HttpRequestMessage(HttpMethod.Get,uri);
            request.Headers.UserAgent.ParseAdd("tele2drive-safe/"+Current);
            if(url==Latest)request.Headers.Accept.ParseAdd("application/vnd.github+json");
            var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
            if(response.StatusCode==HttpStatusCode.OK)return response;
            using(response){
                if((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308))
                    throw new HttpRequestException("GitHub HTTP "+(int)response.StatusCode);
                Require(url!=Latest&&response.Headers.Location!=null);
                uri=new Uri(uri,response.Headers.Location);
                Require(uri.Scheme=="https"&&uri.IsDefaultPort&&uri.UserInfo==""&&
                    uri.Host is "release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github-releases.githubusercontent.com");
            }
        }
        throw new InvalidDataException();
    }
    async Task<byte[]> Small(string url,int max,CancellationToken ct){
        using var response=await Get(url,ct);
        await response.Content.LoadIntoBufferAsync(max,ct);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }
    static (long Size,string Digest) Asset(JsonElement release,string name,string uri,long max){
        var matches=release.GetProperty("assets").EnumerateArray().Where(a=>a.GetProperty("name").GetString()==name).ToArray();
        Require(matches.Length==1);
        var asset=matches[0];long size=asset.GetProperty("size").GetInt64();
        Require(size>0&&size<=max&&asset.GetProperty("state").GetString()=="uploaded"&&asset.GetProperty("browser_download_url").GetString()==uri);
        var digest=asset.GetProperty("digest").GetString()??"";
        Require(Regex.IsMatch(digest,@"\Asha256:[0-9a-f]{64}\z"));
        return (size,digest[7..]);
    }
    public static void VerifyManifest(byte[] data,string name,string hash,string publicKey){
        var lines=Encoding.ASCII.GetString(data).Replace("\r\n","\n").TrimEnd('\n').Split('\n');
        const string prefix="# tele2drive-safe-v1 ";
        Require(lines.Length==2&&lines[0]==hash+"  "+name&&lines[1].StartsWith(prefix,StringComparison.Ordinal));
        using var verifier=ECDsa.Create();
        verifier.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey),out _);
        Require(verifier.VerifyData(Encoding.ASCII.GetBytes(lines[0]),Convert.FromBase64String(lines[1][prefix.Length..]),
            HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }
    static FileStream LockFile(UpdatePackage p){
        var file=new FileStream(p.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
        try{
            Require(file.Length==p.Size&&Store.Hex(SHA256.HashData(file))==p.Hash);
            return file;
        }catch{file.Dispose();throw;}
    }
    public void Cleanup(){
        if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return;
        foreach(string path in Directory.EnumerateFiles(root)){
            var name=Path.GetFileName(path);
            try{
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;
                var m=Regex.Match(name,@"\Asetup-([0-9.]+)-([0-9a-f]{64})\.exe\z");
                if(m.Success&&ParseTag(m.Groups[1].Value)<=current){
                    using(var file=File.OpenRead(path))
                        if(file.Length>Limit||Store.Hex(SHA256.HashData(file))!=m.Groups[2].Value)continue;
                    File.Delete(path);
                }else if(Regex.IsMatch(name,@"\A[0-9a-f]{32}\.partial\z")&&File.GetLastWriteTimeUtc(path)<DateTime.UtcNow.AddDays(-1))
                    File.Delete(path);
            }catch{}
        }
    }
    public async Task<UpdatePackage> Check(Action<int> progress,CancellationToken ct){
        using var json=JsonDocument.Parse(await Small(Latest,1024*1024,ct));
        var r=json.RootElement;
        if(r.GetProperty("draft").GetBoolean()||r.GetProperty("prerelease").GetBoolean())return null;
        var tag=r.GetProperty("tag_name").GetString();
        var version=ParseTag(tag);
        if(version<=current)return null;
        var name=FileName(version);
        var url=Releases+"/download/"+tag+"/";
        var installer=Asset(r,name,url+name,Limit);
        var manifest=Asset(r,"SHA256SUMS.txt",url+"SHA256SUMS.txt",4096);
        var sums=await Small(url+"SHA256SUMS.txt",4096,ct);
        Require(sums.Length==manifest.Size&&Store.Hex(SHA256.HashData(sums))==manifest.Digest);
        VerifyManifest(sums,name,installer.Digest,publicKey);
        Directory.CreateDirectory(root);
        Require((File.GetAttributes(root)&FileAttributes.ReparsePoint)==0);
        var path=Path.Combine(root,$"setup-{version}-{installer.Digest}.exe");
        var package=new UpdatePackage(version,installer.Digest,installer.Size,path);
        if(File.Exists(path)){
            Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0);
            try{using var cached=LockFile(package);return package;}
            catch(InvalidDataException){File.Delete(path);}
        }
        var tmp=Path.Combine(root,Guid.NewGuid().ToString("N")+".partial");
        try{
            using var response=await Get(url+name,ct);
            if(response.Content.Headers.ContentLength is long length)Require(length==installer.Size);
            await using var source=await response.Content.ReadAsStreamAsync(ct);
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using(var dest=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true)){
                var buffer=new byte[131072];long bytes=0;int last=-1;
                while(true){
                    int read=await source.ReadAsync(buffer,ct);
                    if(read==0)break;
                    bytes+=read;Require(bytes<=installer.Size);
                    hash.AppendData(buffer,0,read);await dest.WriteAsync(buffer.AsMemory(0,read),ct);
                    int pct=(int)(bytes*100/installer.Size);
                    if(last!=pct)progress(last=pct);
                }
                Require(bytes==installer.Size&&Store.Hex(hash.GetHashAndReset())==installer.Digest);
                dest.Flush(true);
            }
            ct.ThrowIfCancellationRequested();
            File.Move(tmp,path);
            return package;
        }finally{try{File.Delete(tmp);}catch{}}
    }
    public static void Install(UpdatePackage package){
#if DEBUG
        throw new InvalidOperationException("Debug builds never install updates");
#else
        Require(Installed()&&package.Version>Current);
        using var verified=LockFile(package);
        var info=new ProcessStartInfo(package.Path){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(package.Path)};
        foreach(var a in new[]{"/VERYSILENT","/NORESTART","/NOCLOSEAPPLICATIONS","/SUPPRESSMSGBOXES","/CURRENTUSER","/AUTOUPDATE=1",
            "/DIR="+Path.GetDirectoryName(Environment.ProcessPath)})info.ArgumentList.Add(a);
        using var process=Process.Start(info)??throw new IOException();
#endif
    }
}
