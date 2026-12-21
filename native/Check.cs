#if DEBUG
namespace TeleDrive;
sealed class Fake:ICloud{
    public long Id=>12345;public string Name=>"example_bot";public bool Large=>true;
    public Dictionary<string,byte[]> Files=new();
    public MemoryStream ms=new();
    public bool Huge;
    public List<string> Names=new();
    readonly Dictionary<long,long> sizes=new();
    public int FetchCount;
    public bool SimulateLink;
    public long ReadBytes;
    public bool Reject;
    public long Confirmation;
    public static byte[] Region(long start,int len){
        var b=new byte[len];
        foreach(var point in new[]{(0L,9),(Vault.Document-1,12),(Vault.Document,37),(2999999999L,80)})
            if(point.Item1>=start&&point.Item1<start+len)b[point.Item1-start]=(byte)point.Item2;
        return b;
    }
    public Task<string> Small(long c,string name,byte[] data,string caption){if(Reject)throw new Notice("Simulated upload failure");Files[name]=data;return Task.FromResult(name);}
    public Task<byte[]> Fetch(string name)=>Task.FromResult(Files[name]);
    public Task Chunk(long id,int index,int total,byte[] bytes){
        if(Huge){
            var pos=sizes.GetValueOrDefault(id);
            long start=pos+(sizes.Keys.FirstOrDefault(id)==id?0:Vault.Document);
            if(pos!=index*524288L||!Region(start,bytes.Length).AsSpan().SequenceEqual(bytes))throw new InvalidDataException();
            sizes[id]=pos+bytes.Length;
            return Task.CompletedTask;
        }
        if(ms.Length!=index*524288L)throw new IOException();
        ms.Write(bytes);return Task.CompletedTask;
    }
    public Task<(int,long)> Publish(long owner,string name,string caption,long id,int count,long size){
        if(Huge){
            if(sizes[id]!=size)throw new IOException();
            Names.Add(name);Thread.Sleep(300);Confirmation=Environment.TickCount64;
            Check.Log($"Confirmed {name} {size} at {Confirmation}");
            return Task.FromResult((100+Names.Count,(long)Names.Count));
        }
        if(ms.Length!=size)throw new IOException();
        Thread.Sleep(900);Confirmation=Environment.TickCount64;Check.Log("Publish confirmed "+Confirmation);
        Files["big"]=ms.ToArray();ms.SetLength(0);ms.Position=0;return Task.FromResult((45,987L));
    }
    public Task<byte[]> Read(long owner,int mid,long doc,long size,long offset,int len){
        Interlocked.Increment(ref FetchCount);
        Interlocked.Add(ref ReadBytes,len);
        if(SimulateLink)return DelayRead(offset,len);
        return Task.FromResult(doc is 1 or 2?Region((doc-1)*Vault.Document+offset,len):Files["big"].AsSpan((int)offset,len).ToArray());
    }
    async Task<byte[]> DelayRead(long offset,int len){
        Check.Log($"read {offset} +{len}");
        await Task.Delay(40+len/4096);
        return Files["big"].AsSpan((int)offset,len).ToArray();
    }
    public void Dispose(){}
}
static class Check {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct ShellOp{
        public IntPtr hwnd;
        public uint op;
        public string from,to;
        public ushort flags;
        public int aborted;
        public IntPtr mappings,title;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern int SHFileOperationW(ref ShellOp operation);

    public static void Log(string text){lock(typeof(Check))File.AppendAllText("result.log",text+"\n");}
    public static async Task<int> Video(){
        try{
            using var fake=new Fake();
            using var v=new Vault("video.tgd",fake,"1234",42);
            v.Resume();
            var disk=new Mount(v);
            await disk.Start();
            try{
                string path=disk.Letter+@"\Тест відео.mp4";
                await Task.Run(()=>File.Copy(Path.Combine(AppContext.BaseDirectory,"seek.mp4"),path));
                await Wait(v);
                fake.SimulateLink=true;
                var player=new MediaPlayer{IsMuted=true,ScrubbingEnabled=true};
                var ready=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                player.MediaOpened+=(_,_)=>ready.TrySetResult();
                player.MediaFailed+=(_,e)=>{Log("Playback failed "+e.ErrorException);ready.TrySetException(e.ErrorException);};
                try{
                    var watch=System.Diagnostics.Stopwatch.StartNew();
                    player.Open(new Uri(path));
                    await ready.Task.WaitAsync(TimeSpan.FromSeconds(35));
                    Log($"Windows MediaPlayer opened {player.NaturalVideoWidth}x{player.NaturalVideoHeight} in {watch.ElapsedMilliseconds} ms, {fake.ReadBytes} bytes");
                    if(fake.ReadBytes>=new FileInfo(path).Length)throw new Exception("Opening required the full video");
                    if(!player.NaturalDuration.HasTimeSpan||player.NaturalDuration.TimeSpan.TotalSeconds<23||player.NaturalVideoWidth!=960)throw new Exception("Bad media metadata");
                    player.Play();
                    foreach(var target in new[]{0,20,5}){
                        player.Position=TimeSpan.FromSeconds(target);
                        for(int i=0;i<140&&Math.Abs(player.Position.TotalSeconds-target-.55)>.38;i++)await Task.Delay(100);
                        Log($"Seek {target} => {player.Position.TotalSeconds} at {watch.ElapsedMilliseconds}ms");
                        if(Math.Abs(player.Position.TotalSeconds-target-.55)>.38)throw new Exception("seek stalled");
                    }
                }finally{player.Close();}
            }finally{await Task.Delay(800);await disk.Stop();}
            Log("PASS video");return 0;
        }catch(Exception x){Log(x.ToString());return 1;}
    }
    public static async Task<int> Test(){
        File.WriteAllText("result.log","start\n");
        try{
            using var fake=new Fake();
            string code;
            using(var initial=new Vault("demo.tgd",fake,"test-catalog-123",42))initial.Folder("/Music");
            void Ok(bool condition){if(!condition)throw new Exception("check failed");}
            string testName="tele2drive-safe/Test/"+Guid.NewGuid().ToString("N");
            try{Pref.Save(testName,"demo-value");Ok(Pref.Secret(testName)=="demo-value");}
            finally{Pref.Save(testName,"");}
            Ok(Pref.Secret(testName)==""); Log("temp Windows Credential Manager round trip OK");
            using(var newV=new Vault("new.tgd",fake,"абвг",42)){
                var pin=newV.NewRecovery("абвг");
                Ok(newV.CanRecover);
                newV.Backup("new-copy.tgd");
                using var restored=new Vault("new-copy.tgd",fake,pin,null,true);
                Ok(restored.Data.chat==42);
            }
            Log("4-letter password and recovery backup OK");
            using(var v=new Vault("demo.tgd",fake,"test-catalog-123")){
                Ok(v.Data.items["/Music"].dir);
                try{v.Change("wrong","1234");throw new Exception();}catch(CryptographicException){}
                try{v.Change("test-catalog-123","123");throw new Exception();}catch(Notice){}
                v.Change("test-catalog-123","я2б7");
                code=v.NewRecovery("я2б7");Log("test .tgd, invalid password, length, rekey ok");
            }
            try{using var invalid=new Vault("demo.tgd",fake,"test-catalog-123");throw new Exception();}catch(CryptographicException){}
            try{using var invalid=new Vault("demo.tgd",fake,Store.Hex(Store.Random(32)),null,true);throw new Exception();}catch(Notice){}
            using(var v=new Vault("demo.tgd",fake,code,null,true)){v.Change(null,"1234",true);}
            using var vault=new Vault("demo.tgd",fake,"1234");
            Ok(!File.Exists(vault.RecoveryFile));Log("recovered and reopened with PIN");
            vault.Resume();
            var mount=new Mount(vault);
            try{
                await mount.Start();Log("drive ready "+mount.Letter);
                string root=mount.Letter+"\\";
                Ok(Directory.Exists(root+"Music"));
                Directory.CreateDirectory(root+"Images");
                Directory.Move(root+"Images",root+"Фото");
                Log("directory + move");
                var raw=Store.Random(70001);
                File.WriteAllBytes(root+"Фото\\Test & 1.bin",raw);
                await Task.Delay(350);await Wait(vault);
                Ok(File.ReadAllBytes(root+"Фото\\Test & 1.bin").SequenceEqual(raw));
                Log("small copy");
                var big=Store.Random(35432000);
                using(var s=new FileStream(root+"Video.mp4",FileMode.CreateNew,FileAccess.Write)){
                    s.Write(big,0,19000000);
                    for(int i=0;i<70&&fake.ms.Length==0;i++)await Task.Delay(100);
                    Log($"during: {vault.Sending}, copied={vault.Copied}, sent={vault.Sent}");Ok(fake.ms.Length>0);Log("early upload");
                    s.Write(big,19000000,big.Length-19000000);
                }
                Log("FileStream closed "+Environment.TickCount64);Ok(fake.Confirmation>0&&vault.Pending==0);fake.Confirmation=0;
                await Task.Delay(350);await Wait(vault);
                File.WriteAllBytes("copy.mp4",big);
                File.Copy("copy.mp4",root+"Copy.mp4");Log("File.Copy done "+Environment.TickCount64);Ok(fake.Confirmation>0&&vault.Pending==0);
                await Task.Delay(350);await Wait(vault);
                Ok(fake.Files["big"].SequenceEqual(big));
                Ok(File.ReadAllBytes(root+"Video.mp4").SequenceEqual(big));Log("large read");
                fake.Confirmation=0;
                var op=new ShellOp{op=2,from=Path.GetFullPath("copy.mp4")+"\0\0",to=root+"ShellCopy.mp4\0\0",flags=0x614};
                int result=SHFileOperationW(ref op);
                Log($"Windows shell copy {result}, aborted {op.aborted}, finished {Environment.TickCount64}");
                Ok(result==0&&op.aborted==0&&fake.Confirmation>0&&vault.Pending==0);
                Ok(File.ReadAllBytes(root+"ShellCopy.mp4").SequenceEqual(big));
                File.WriteAllBytes("Retry.bin",raw);
                fake.Reject=true;
                try{File.Copy("Retry.bin",root+"Retry.bin");throw new Exception("copy succeeded after rejection");}
                catch(IOException){}
                Ok(vault.Pending==1&&vault.Failure!=""&&File.ReadAllBytes(root+"Retry.bin").SequenceEqual(raw));
                fake.Reject=false;vault.Resume();await Wait(vault);Ok(vault.Pending==0);mount.ErrorText="";
                Log("failed confirmation returned a copy error, encrypted spool read and resume OK");
                fake.Huge=true;fake.Confirmation=0;
                using(var input=new FileStream("sparse.mp4",FileMode.CreateNew,FileAccess.Write)){
                    input.SetLength(3000000000L);
                    input.WriteByte(9);input.Position=Vault.Document-1;
                    input.WriteByte(12);input.WriteByte(37);input.Position=input.Length-1;input.WriteByte(80);
                }
                try{File.Copy("sparse.mp4",root+"Movie.mp4");}finally{File.Delete("sparse.mp4");}
                Log("3 GB CopyFile finished "+Environment.TickCount64);
                Ok(fake.Confirmation>0&&vault.Pending==0&&fake.Names.SequenceEqual(new[]{"Movie.mp4.part 001","Movie.mp4.part 002"}));
                Ok(Directory.GetFiles(root,"Movie*").Length==1);
                using(var movie=new FileStream(root+"Movie.mp4",FileMode.Open,FileAccess.Read,FileShare.Read,1,FileOptions.RandomAccess)){
                    Ok(movie.Length==3000000000L);
                    void Seek(long pos,int count){
                        movie.Position=pos;var buf=new byte[count];movie.ReadExactly(buf);
                        Ok(buf.SequenceEqual(Fake.Region(pos,count)));
                    }
                    Seek(Vault.Document-29,60);var reads=fake.FetchCount;
                    Seek(Vault.Document-1,2);Ok(fake.FetchCount==reads);
                    Seek(movie.Length-90,90);Seek(0,1);
                }
                var saved=vault.Data.items["/Movie.mp4"];
                var corrupt=JsonNode.Parse(saved.parts[0].GetRawText()).AsObject();
                corrupt["pageSha256"][0]=new string('0',64);
                var wrong=saved with{key=Store.Hex(Store.Random(32)),parts=[JsonSerializer.SerializeToElement(corrupt),saved.parts[1]]};
                try{await vault.Read(wrong,Stream.Null,0,1);throw new Exception("Corrupted video accepted");}catch(Notice){}
                await vault.Read(saved with{key=wrong.key},Stream.Null,0,1);
                Log("rejected corrupt video range, retry OK");
                Log("3 GB split, single file, cross-part seek, verified cache, last and first OK");
                vault.Backup("backup.tgd");
            }finally{await Task.Delay(500);Log(mount.ErrorText);if(mount.Letter!=null)await mount.Stop();}
            using(var backup=new Vault("backup.tgd",fake,"1234")){
                var again=new Mount(backup);
                try{
                    await again.Start();
                    using var reopened=File.OpenRead(again.Letter+@"\Movie.mp4");
                    reopened.Position=Vault.Document-1;Ok(reopened.ReadByte()==12&&reopened.ReadByte()==37);
                    Log("restore and remount OK");
                    var movie=backup.Data.items["/Movie.mp4"];
                    var old=movie with{parts=movie.parts.Select(part=>{
                        var record=JsonNode.Parse(part.GetRawText()).AsObject();
                        record.Remove("pageSha256");
                        return JsonSerializer.SerializeToElement(record);
                    }).ToArray()};
                    await backup.PrepareVideo(old);
                    using var cross=new MemoryStream();
                    await backup.Read(old,cross,Vault.Document-1,Vault.Document+2);
                    Ok(cross.ToArray().SequenceEqual(Fake.Region(Vault.Document-1,3)));
                    Log("2.1.0 catalog hashes and legacy video seek OK");
                }finally{await Task.Delay(400);if(again.Letter!=null)await again.Stop();}
            }
            Log("PASS");return 0;
        }catch(Exception x){Log(x.ToString());return 1;}
    }
    static async Task Wait(Vault v){
        for(int i=0;i<200&&(v.Sending||v.Pending>0);i++){if(v.Failure!="")throw new Exception(v.Failure);await Task.Delay(100);}
        if(v.Pending>0)throw new Exception("timeout");
    }
}
#endif


#if DEBUG
sealed partial class MainWindow {
    public async Task Preview(){
        try{
            async Task Save(string name){
                await Task.Delay(300);UpdateLayout();
                void Clean(DependencyObject item){
                    if(item is TextBlock text && text.Text.Contains(Environment.CurrentDirectory,StringComparison.OrdinalIgnoreCase))
                        text.Text=text.Text.Replace(Environment.CurrentDirectory,@"C:\Demo",StringComparison.OrdinalIgnoreCase);
                    for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++) Clean(VisualTreeHelper.GetChild(item,i));
                }
                Clean((DependencyObject)Content);UpdateLayout();
                var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
                bmp.Render((System.Windows.Media.Visual)Content);
                var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
                png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
                using var f=File.Create(name+".png");png.Save(f);
            }
            English=true;Login();await Save("start");Switch();await Save("start-uk");Switch();
            var fake=new Fake();
            var file=Path.GetFullPath("demo.tgd");
            using(var v=new Vault(file,fake,"1234",42)){
                v.Folder("/Music");v.Folder("/Travel photos");
                await v.Stage("/Summer.mp4",new MemoryStream(new byte[8262457]),8262457);
                await v.Stage("/Trip itinerary.pdf",new MemoryStream(new byte[25371]),25371);
                v.Resume();while(v.Sending)await Task.Delay(50);
            }
            Pref.Put("last-catalog.txt",file);
            token="demo";pendingToken=null;tokenBox=null;catalog=Pref.Get("last-catalog.txt");Login();
            if(tokenBox!=null||!HasPath)throw new Exception("quick login");
            await Save("unlock");
            cloud=fake;vault=new Vault(catalog,fake,"1234");Dashboard();
            await Save("files");
            Switch();await Save("files-uk");Switch();
            Theme();if(Pref.Get("theme.txt")!="dark")throw new Exception("theme persistence");
            await Save("dark");Switch();await Save("dark-uk");Switch();
            view=2;Dashboard();await Save("settings");
            Width=890;Height=610;Switch();await Save("small");
            await SignOut(false);await Save("login-en");
            Check.Log("PASS preview");
        }catch(Exception x){Check.Log(x.ToString());}
        finally{exit=true;Close();}
    }
}
#endif
