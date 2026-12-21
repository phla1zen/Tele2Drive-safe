global using System;
global using System.IO;
global using System.Linq;
global using System.Text;
global using System.Collections.Generic;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Security.Cryptography;
global using System.Text.RegularExpressions;
global using System.Text.Json;
global using System.Text.Json.Nodes;
global using System.Runtime.InteropServices;
global using static TeleDrive.Words;
using System.Buffers.Binary;
using System.Text.Json.Serialization;
namespace TeleDrive;
sealed class Notice(string message):Exception(message);
static class Words {
    public const string Brand="tele2drive-safe";
    public static bool English;
    public static string L(string ua,string en)=>English?en:ua;
    public static string Size(long n) {
        string[] units=English?["B","KiB","MiB","GiB","TiB"]:["Б","КіБ","МіБ","ГіБ","ТіБ"];
        int i=0;double v=n;
        while(i<4 && v>=1024){v/=1024;i++;}
        return $"{v:0.##} {units[i]}";
    }
    public static string Error(Exception x)=>x switch {
        Notice=>x.Message,
        CryptographicException=>L("Неправильний пароль або пошкоджений каталог.","Incorrect password or damaged catalog."),
        UnauthorizedAccessException=>L("Немає доступу до папки. Перевір права запису.","Access denied. Check folder permissions."),
        IOException=>L("Перевір вільне місце, шлях і доступ до файлу.","Check disk space, path and file access."),
        _=>L("Операція не вдалася. Перевір інтернет і параметри бота.","Operation failed. Check your network and bot settings.")+" ("+x.GetType().Name+")"
    };
}
static class Pref {
    public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SviiDysk");
    public static string Get(string file){try{return File.ReadAllText(Path.Combine(Root,file)).Trim();}catch{return "";}}
    public static void Put(string file,string s){Directory.CreateDirectory(Root);Store.Write(Path.Combine(Root,file),Encoding.UTF8.GetBytes(s));}
    public const string Token="SviiDysk/TelegramBot/v1", Api="SviiDysk/TelegramApp/v1";
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Cred {
        public uint flags,type;
        public string target,comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME time;
        public uint length;
        public IntPtr blob;
        public uint persist,count;
        public IntPtr attributes;
        public string alias,user;
    }
    [DllImport("advapi32",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CredReadW(string target,uint type,uint flags,out IntPtr value);
    [DllImport("advapi32",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CredWriteW(ref Cred value,uint flags);
    [DllImport("advapi32",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CredDeleteW(string target,uint type,uint flags);
    [DllImport("advapi32")]static extern void CredFree(IntPtr ptr);
#if DEBUG
    public static bool Test;
#endif
    public static string Secret(string name) {
#if DEBUG
        if(Test)return "";
#endif
        if(!CredReadW(name,1,0,out var ptr))return "";
        try{var c=Marshal.PtrToStructure<Cred>(ptr);return Marshal.PtrToStringUni(c.blob,(int)c.length/2)??"";}
        finally{CredFree(ptr);}
    }
    public static void Save(string name,string secret) {
#if DEBUG
        if(Test)return;
#endif
        bool ok;
        if(string.IsNullOrEmpty(secret))ok=CredDeleteW(name,1,0)||Marshal.GetLastWin32Error()==1168;
        else {
            var c=new Cred{target=name,type=1,user="Telegram Bot",persist=2,length=(uint)secret.Length*2,blob=Marshal.StringToCoTaskMemUni(secret)};
            try{ok=CredWriteW(ref c,0);}finally{Marshal.ZeroFreeCoTaskMemUnicode(c.blob);}
        }
        if(!ok)throw new Notice(L("Перевір диспетчер облікових даних Windows.","Check Windows Credential Manager."));
    }
}
static class Store {
    public static readonly byte[] Magic="SviiDysk\u0001"u8.ToArray();
    public static byte[] Random(int n)=>RandomNumberGenerator.GetBytes(n);
    public static string Hex(byte[] data)=>Convert.ToHexStringLower(data);
    public static byte[] AAD(long index) {
        var data=new byte[Magic.Length+8];Magic.CopyTo(data,0);
        BinaryPrimitives.WriteInt64BigEndian(data.AsSpan(Magic.Length),index);return data;
    }
    public static byte[] Seal(byte[] key,ReadOnlySpan<byte> raw,byte[] aad) {
        var blob=new byte[raw.Length+28];RandomNumberGenerator.Fill(blob.AsSpan(0,12));
        using var g=new AesGcm(key,16);g.Encrypt(blob.AsSpan(0,12),raw,blob.AsSpan(28),blob.AsSpan(12,16),aad);return blob;
    }
    public static byte[] Open(byte[] key,ReadOnlySpan<byte> blob,byte[] aad) {
        if(blob.Length<28)throw new CryptographicException();
        var raw=new byte[blob.Length-28];
        using var g=new AesGcm(key,16);g.Decrypt(blob[..12],blob[28..],blob[12..28],raw,aad);return raw;
    }
    public static void Write(string file,byte[] bytes,bool create=false) {
        var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes);f.Flush(true);}
            File.Move(tmp,file,!create);
        }finally{File.Delete(tmp);}
    }
    public static byte[] Derive(string pw,byte[] salt)=>Rfc2898DeriveBytes.Pbkdf2(pw,salt,600000,HashAlgorithmName.SHA256,32);
    public static void Validate(string pw){
        if(pw==null||pw.EnumerateRunes().Count()<4||string.IsNullOrWhiteSpace(pw))
            throw new Notice(L("Введи щонайменше 4 символи.","Enter at least 4 characters."));
    }
}
sealed record Entry {
    public bool dir {get;init;}
    public long size {get;init;}
    public long time {get;init;}=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    public string key {get;init;}
    public string original {get;init;}
    public long? docsize {get;init;}
    public string pending {get;init;}
    public bool empty {get;init;}
    public JsonElement[] parts {get;init;}=[];
    [JsonExtensionData] public Dictionary<string,JsonElement> Other{get;init;}
}
sealed record Catalog(long chat,long bot,Dictionary<string,Entry> items);
sealed partial class Vault:IDisposable {
    public readonly string FileName;
    readonly FileStream guard;
    readonly object gate=new();
    byte[] salt,key;
    public volatile Catalog Data;
    public readonly ICloud Cloud;
    public const int Block=16*1024*1024;
    public const long Document=2_000_000_000;
    static readonly JsonSerializerOptions Opt=new(){DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull};
    public string RecoveryFile=>FileName+".recovery";
    static readonly byte[] RecoveryMagic="tele2drive-safe/recovery/1"u8.ToArray();
    byte[] Wrapper(){
        using var f=File.OpenRead(RecoveryFile);
        if(f.Length!=RecoveryMagic.Length+16+60)throw new InvalidDataException();
        var buf=new byte[f.Length];f.ReadExactly(buf);
        if(!buf.AsSpan().StartsWith(RecoveryMagic))throw new InvalidDataException();
        return buf[RecoveryMagic.Length..];
    }
    public bool CanRecover {
        get{try{return File.Exists(RecoveryFile)&&Wrapper().AsSpan(0,16).SequenceEqual(salt);}catch{return false;}}
    }
    static byte[] Header(byte[] salt)=>[..Store.Magic,..salt];
    public Vault(string path,ICloud cloud,string pw,long? create=null,bool recover=false) {
        FileName=Path.GetFullPath(path); Cloud=cloud;
        if(!FileName.EndsWith(".tgd",StringComparison.OrdinalIgnoreCase))throw new Notice(L("Вибери каталог .tgd.","Select a .tgd catalog."));
        try{guard=new FileStream(FileName+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
        catch(IOException){throw new Notice(L("Каталог уже відкритий. Спершу закрий попередню версію.","Catalog in use. Close the other instance first."));}
        try{
            if(create!=null) {
                Store.Validate(pw);
                salt=Store.Random(16);key=Store.Derive(pw,salt);
                Commit(new Catalog(create.Value,cloud.Id,new()),true);
            }else{
                var raw=File.ReadAllBytes(FileName);
                int start=Store.Magic.Length;
                if(raw.Length<start+44||!raw.AsSpan().StartsWith(Store.Magic))throw new Notice(L("Це не каталог tele2drive-safe.","Not a tele2drive-safe catalog."));
                salt=raw[start..(start+16)];
                if(recover){
                    try {
                        var code=Convert.FromHexString(pw.Replace("-","").Replace(" ","").Trim());
                        if(code.Length!=32)throw new FormatException();
                        key=Store.Open(code,Wrapper().AsSpan(16),Header(salt));
                        CryptographicOperations.ZeroMemory(code);
                    }catch{throw new Notice(L("Потрібні правильний код і файл .recovery для цього каталогу.","Use the correct recovery code and matching .recovery file."));}
                }else key=Store.Derive(pw,salt);
                Data=JsonSerializer.Deserialize<Catalog>(Store.Open(key,raw.AsSpan(start+16),Header(salt)),Opt);
                if(Data?.items==null||Data.chat<=0||Data.bot!=cloud.Id)throw new Notice(L("Вибери токен початкового бота для цього каталогу.","Use the original bot token for this catalog."));
            }
        }catch{Dispose();throw;}
    }
    byte[] Encode(Catalog data,byte[] k,byte[] s){
        var head=Header(s);
        return [..head,..Store.Seal(k,JsonSerializer.SerializeToUtf8Bytes(data,Opt),head)];
    }
    void Commit(Catalog next,bool create=false){
        Store.Write(FileName,Encode(next,key,salt),create);
        Data=next;
    }
    public void Change(string current,string password,bool recovered=false){
        Store.Validate(password);
        lock(gate){
            if(!recovered&&!CryptographicOperations.FixedTimeEquals(Store.Derive(current,salt),key))throw new CryptographicException();
            var s=Store.Random(16);var k=Store.Derive(password,s);
            var raw=Encode(Data,k,s);
            _=JsonSerializer.Deserialize<Catalog>(Store.Open(k,raw.AsSpan(Header(s).Length),Header(s)),Opt);
            bool oldRecovery=CanRecover;
            Store.Write(FileName,raw);CryptographicOperations.ZeroMemory(key);key=k;salt=s;
            if(oldRecovery)try{File.Delete(RecoveryFile);}catch{}
        }
    }
    public string NewRecovery(string current){
        lock(gate){
            if(!CryptographicOperations.FixedTimeEquals(Store.Derive(current,salt),key))throw new CryptographicException();
            var code=Store.Random(32);
            if(File.Exists(RecoveryFile))_ = Wrapper();
            Store.Write(RecoveryFile,[..RecoveryMagic,..salt,..Store.Seal(code,key,Header(salt))]);
            var text=Store.Hex(code).ToUpperInvariant();CryptographicOperations.ZeroMemory(code);
            return string.Join("-",Enumerable.Range(0,8).Select(i=>text.Substring(i*8,8)));
        }
    }
    public void Backup(string path){
        lock(gate){
            if(Pending!=0||Writing)throw new Notice(L("Зачекай завершення черги.","Wait for the queue to finish."));
            Store.Write(path,File.ReadAllBytes(FileName),true);
            if(CanRecover)Store.Write(path+".recovery",File.ReadAllBytes(RecoveryFile),true);
        }
    }
    public static string Parent(string name)=>name[..name.LastIndexOf('/')];
    public static void Valid(string p){
        if(!p.StartsWith('/')||p.Split('/').Skip(1).Any(n=>string.IsNullOrWhiteSpace(n)||n.EndsWith('.')||n.EndsWith(' ')||
            n.Length>240||n.IndexOfAny(Path.GetInvalidFileNameChars())>=0||Regex.IsMatch(n,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase)))
            throw new Notice(L("Недопустима назва файлу.","Invalid file name."));
    }
    public string Find(string path)=>Data.items.Keys.FirstOrDefault(x=>x.Equals(path,StringComparison.OrdinalIgnoreCase));
    void Check(string path,bool placeholder=false){
        Valid(path);
        var parent=Parent(path);var exists=Find(path);
        if(parent!=""&&(!Data.items.TryGetValue(parent,out var folder)||!folder.dir))throw new DirectoryNotFoundException();
        if(exists!=null&&!(placeholder&&exists==path&&Data.items[exists].empty))throw new Notice(L("Така назва вже існує.","That name is already in use."));
    }
    public void Folder(string path){
        lock(gate){Check(path);Commit(Data with {items=new(Data.items){[path]=new Entry{dir=true}}});}
    }
    public void Rename(string from,string to){
        lock(gate){
            if(!Data.items.ContainsKey(from)||to.StartsWith(from+"/",StringComparison.OrdinalIgnoreCase))throw new IOException();
            if(from==to)return;
            if(!from.Equals(to,StringComparison.OrdinalIgnoreCase))Check(to);else Valid(to);
            var items=new Dictionary<string,Entry>(Data.items);
            foreach(var pair in Data.items.Where(p=>p.Key==from||p.Key.StartsWith(from+"/",StringComparison.Ordinal))){
                items.Remove(pair.Key);items.Add(to+pair.Key[from.Length..],pair.Value);
            }
            Commit(Data with {items=items});
        }
    }
    public void Dispose(){
        if(key!=null)CryptographicOperations.ZeroMemory(key);
        lock(cacheLock){closed=true;blocks.Clear();fifo.Clear();cachedBytes=0;}
        guard?.Dispose();
    }
}
