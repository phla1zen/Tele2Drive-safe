#if DEBUG
using System.Net;
using System.Net.Http;
namespace TeleDrive;
static class UpdateTests {
    static void Assert(bool ok){if(!ok)throw new Exception("Update assertion failed");}
    sealed class GitHub(byte[] payload,byte[] sums,string tag,Version version):HttpMessageHandler {
        public string Mode="";
        public int Downloads;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken ct){
            string url=message.RequestUri.AbsoluteUri;
            var name=$"tele2drive-safe-Setup-{version}-x64.exe";
            var root=Updates.Releases+"/download/"+tag+"/";
            var reply=new HttpResponseMessage(HttpStatusCode.OK);
            var signed=Mode=="unsigned"?Encoding.ASCII.GetBytes("hash only"):
                Mode=="tamper"?sums.Select((x,i)=>i==0?(byte)(x^1):x).ToArray():sums;
            object Asset(string file,byte[] data)=>new{name=file,size=data.Length,state="uploaded",
                digest="sha256:"+Store.Hex(SHA256.HashData(data)),browser_download_url=root+file};
            if(url==Updates.Latest){
                var json=new{tag_name=tag,prerelease=Mode=="preview",draft=Mode=="draft",assets=new[]{Asset(name,payload),Asset("SHA256SUMS.txt",signed)}};
                reply.Content=new StringContent(JsonSerializer.Serialize(json));
            }else if(url==root+"SHA256SUMS.txt")reply.Content=new ByteArrayContent(signed);
            else if(url==root+name){
                reply.StatusCode=HttpStatusCode.Found;
                reply.Headers.Location=new Uri(Mode=="external"?"https://example.org/file":"https://release-assets.githubusercontent.com/file");
            }else if(url=="https://release-assets.githubusercontent.com/file"){
                Downloads++;
                reply.Content=new ByteArrayContent(Mode=="corrupt"?new byte[payload.Length]:payload);
            }else throw new Exception("Unexpected request");
            return Task.FromResult(reply);
        }
    }
    public static async Task<int> Run(bool live){
        try{
            if(live){
                using var http=new HttpClient();
                http.DefaultRequestHeaders.UserAgent.ParseAdd("tele2drive-safe/"+Updates.Current);
                var info=JsonNode.Parse(await http.GetStringAsync(Updates.Latest));
                var latest=Updates.ParseTag(info["tag_name"].GetValue<string>());
                Check.Log($"Live GitHub stable {latest}, installed {Updates.Current}, newer {latest>Updates.Current}");
                return 0;
            }
            foreach(var tag in new[]{"v.2.1.10","v2.1.10","2.1.10"})Assert(Updates.ParseTag(tag)>new Version("2.1.9"));
            foreach(var tag in new[]{"v2.2.0-rc1","v.2.0","../2.1.5","v2.0.3.exe"})
                try{Updates.ParseTag(tag);throw new Exception("Bad version accepted");}catch(InvalidDataException){}
            using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var publicKey=Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
            var bytes=Store.Random(100000);
            string line=Store.Hex(SHA256.HashData(bytes))+"  tele2drive-safe-Setup-2.1.10-x64.exe";
            var sig=key.SignData(Encoding.ASCII.GetBytes(line),HashAlgorithmName.SHA256);
            byte[] sums=Encoding.ASCII.GetBytes(line+"\r\n# tele2drive-safe-v1 "+Convert.ToBase64String(sig)+"\r\n");
            var service=new GitHub(bytes,sums,"v.2.1.10",new Version("2.1.10"));
            using var client=new HttpClient(service);
            Updates Create(string current)=>new(client,"test-updates",publicKey,new Version(current));
            var updater=Create("2.1.9");
            async Task<UpdatePackage> CheckNow(Updates app)=>await app.Check(_=>{},CancellationToken.None);
            foreach(var mode in new[]{"preview","draft"}){service.Mode=mode;Assert(await CheckNow(updater)==null);}
            service.Mode="";Assert(await CheckNow(Create("2.1.10"))==null&&await CheckNow(Create("2.2.0"))==null);
            foreach(var mode in new[]{"unsigned","tamper","external","corrupt"}){
                service.Mode=mode;
                try{await CheckNow(updater);throw new Exception("Accepted "+mode);}catch(InvalidDataException){}
            }
            Assert(!Directory.EnumerateFiles("test-updates").Any());
            Check.Log("Rejected drafts, previews, downgrades, unsigned metadata, tampering, external redirects and bad bytes");
            service.Mode="";
            var ready=await CheckNow(updater);
            int count=service.Downloads;
            Assert(File.ReadAllBytes(ready.Path).SequenceEqual(bytes));
            await CheckNow(updater);Assert(service.Downloads==count);
            File.WriteAllText("test-updates/user.tgd","keep");
            updater.Cleanup();Assert(File.Exists(ready.Path));
            Create("2.1.10").Cleanup();Assert(!File.Exists(ready.Path)&&File.ReadAllText("test-updates/user.tgd")=="keep");
            Check.Log("Verified signed download, cache reuse and limited cleanup");
            string exe=Path.Combine(AppContext.BaseDirectory,$"tele2drive-safe-Setup-{Updates.Current}-x64.exe");
            if(File.Exists(exe)){
                var data=File.ReadAllBytes(exe);
                var signed=File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"SHA256SUMS.txt"));
                using var test=new HttpClient(new GitHub(data,signed,"v."+Updates.Current,Updates.Current));
                var local=new Updates(test,"test-release",Updates.PublicKey,new Version("2.1.1"));
                var actual=await CheckNow(local);
                Assert(actual.Version==Updates.Current&&actual.Size==data.Length);
                new Updates(test,"test-release",Updates.PublicKey,Updates.Current).Cleanup();
                Check.Log("PASS signed release with built-in public key, no installer started");
            }
            Check.Log("PASS updater");return 0;
        }catch(Exception ex){Check.Log(ex.ToString());return 1;}
    }
}
#endif
