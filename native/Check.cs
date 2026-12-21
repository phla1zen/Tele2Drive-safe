#if DEBUG
namespace TeleDrive;
sealed class Fake:ICloud{
    public long Id=>12345;public string Name=>"example_bot";public bool Large=>true;
    public Dictionary<string,byte[]> Files=new();
    public MemoryStream ms=new();
    public Task<string> Small(long c,string name,byte[] data,string caption){Files[name]=data;return Task.FromResult(name);}
    public Task<byte[]> Fetch(string name)=>Task.FromResult(Files[name]);
    public Task Chunk(long id,int index,int total,byte[] bytes){
        if(ms.Length!=index*524288L)throw new IOException();
        ms.Write(bytes);return Task.CompletedTask;
    }
    public Task<(int,long)> Publish(long owner,string name,string caption,long id,int count,long size){
        if(ms.Length!=size)throw new IOException();
        Files["big"]=ms.ToArray();ms.SetLength(0);ms.Position=0;return Task.FromResult((45,987L));
    }
    public Task<byte[]> Read(long owner,int mid,long doc,long size,long offset,int len)=>Task.FromResult(Files["big"].AsSpan((int)offset,len).ToArray());
    public void Dispose(){}
}
static class Check {
    public static void Log(string text)=>File.AppendAllText("result.log",text+"\n");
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
                await Task.Delay(350);await Wait(vault);
                Ok(fake.Files["big"].SequenceEqual(big));
                Ok(File.ReadAllBytes(root+"Video.mp4").SequenceEqual(big));Log("large read");
                vault.Backup("backup.tgd");
            }finally{await Task.Delay(500);Log(mount.ErrorText);if(mount.Letter!=null)await mount.Stop();}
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
            English=true;Login();await Save("start");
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
            view=2;Dashboard();await Save("settings");
            Width=890;Height=610;Switch();await Save("small");
            await SignOut(false);await Save("login-en");
            Check.Log("PASS preview");
        }catch(Exception x){Check.Log(x.ToString());}
        finally{exit=true;Close();}
    }
}
#endif
