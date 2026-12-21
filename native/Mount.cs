using Fsp;
using FI=Fsp.Interop.FileInfo;
using System.IO.Pipelines;
using System.Security.AccessControl;
using System.Security.Principal;
namespace TeleDrive;

sealed class Mount(Vault v) {
    [DllImport("kernel32")] static extern uint GetLogicalDrives();
    [DllImport("shell32",CharSet=CharSet.Unicode)]static extern void SHChangeNotify(int code,int flags,[MarshalAs(UnmanagedType.LPWStr)]string path,IntPtr none);
    public string Letter {get;private set;}
    public volatile string ErrorText="";
    public const long Capacity=1L<<50;
    public bool Lost=>Letter!=null&&(GetLogicalDrives()&(1<<(Letter[0]-65)))==0;
    public void Announce(){if(Letter!=null)SHChangeNotify(0x100,0x2005,Letter+"\\",IntPtr.Zero);}
    Action stop;
    public Task Start(string preferred="")=>Task.Run(()=>{
        try{
            var letter=(preferred.TrimEnd(':')+"TYXWVUSRQPONMLKJIHGFED").First(ch=>(GetLogicalDrives()&(1<<(ch-65)))==0)+":";
            stop=Disk.Attach(v,this,letter);
            Letter=letter;Announce();
        }catch{throw new Notice(L("Не вдалося підключити диск. Перевір WinFsp 2.2.","Could not mount the drive. Check WinFsp 2.2."));}
    });
    public Task Stop()=>Task.Run(()=>{stop?.Invoke();stop=null;Letter=null;});
}
sealed class Disk:FileSystemBase {
    readonly Vault v;
    readonly Mount mount;
    readonly byte[] sd;
    readonly Entry root=new(){dir=true};
    readonly object gate=new();
    readonly Dictionary<string,Node> active=new(StringComparer.OrdinalIgnoreCase);
    bool closing;
    int writers;
    Disk(Vault vault,Mount drive){
        v=vault;mount=drive;
        using var user=WindowsIdentity.GetCurrent();
        var sid=user.User.Value;
        var descriptor=new RawSecurityDescriptor($"O:{sid}G:{sid}D:P(A;;FA;;;{sid})(A;;FA;;;SY)");
        sd=new byte[descriptor.BinaryLength];descriptor.GetBinaryForm(sd,0);
    }
    public static Action Attach(Vault v,Mount mount,string letter){
        var disk=new Disk(v,mount);
        var host=new FileSystemHost(disk){SectorSize=512,SectorsPerAllocationUnit=8,MaxComponentLength=240,
            FileInfoTimeout=0,CasePreservedNames=true,UnicodeOnDisk=true,FileSystemName="TeleDrive",
            VolumeCreationTime=(ulong)DateTime.UtcNow.ToFileTimeUtc(),VolumeSerialNumber=0x54443231,
            FlushAndPurgeOnCleanup=true,PostCleanupWhenModifiedOnly=false};
        if(host.Mount(letter,null,false,0)<0){host.Dispose();throw new IOException();}
        return ()=>{
            lock(disk.gate){
                if(disk.writers>0||v.Writing||disk.active.Values.Any(n=>!n.File.dir&&n.Handles>0))
                    throw new Notice(L("Закрий відкриті файли й дочекайся завершення передачі.","Close open files and wait for transfers."));
                disk.closing=true;
            }
            host.Unmount();host.Dispose();
        };
    }
    public override int ExceptionHandler(Exception ex){
#if DEBUG
        Check.Log(ex.ToString());
#endif
        mount.ErrorText=Error(ex);return STATUS_IO_DEVICE_ERROR;
    }
    public override int GetVolumeInfo(out Fsp.Interop.VolumeInfo info){
        info=new(){TotalSize=Mount.Capacity,FreeSize=(ulong)Math.Max(0,Mount.Capacity-v.Data.items.Values.Sum(f=>f.size))};
        info.SetVolumeLabel(Brand);return 0;
    }
    sealed class Node(string path,Entry file){
        public string Path=path;
        public Entry File=file;
        public int Handles;
        public long Length=file.size;
        public Writer Upload;
        public readonly ulong Index=BitConverter.ToUInt64(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())))|1UL;
        public FI Info{
            get{
                var time=(ulong)DateTimeOffset.FromUnixTimeSeconds(File.time).UtcDateTime.ToFileTimeUtc();
                return new(){FileAttributes=File.dir?16u:32u,FileSize=(ulong)Length,AllocationSize=(ulong)((Length+4095)&~4095L),
                    CreationTime=time,ChangeTime=time,LastAccessTime=time,LastWriteTime=time,IndexNumber=Index};
            }
        }
    }
    static string Key(string name)=>name=="\\"?"":name.Replace('\\','/');
    static string Native(string path)=>path==""?"\\":path.Replace('/','\\');
    Node Lookup(string key){
        if(active.TryGetValue(key,out var node))return node;
        if(key=="")return new("",root);
        var path=v.Find(key);
        return path!=null&&v.Data.items.TryGetValue(path,out var item)?new(path,item):null;
    }
    public override int GetSecurityByName(string name,out uint attr,ref byte[] descriptor){
        lock(gate){
            var node=Lookup(Key(name));attr=node?.Info.FileAttributes??0;
            if(node==null)return STATUS_OBJECT_NAME_NOT_FOUND;
            if(descriptor!=null)descriptor=sd;return 0;
        }
    }
    public override int GetSecurity(object node,object desc,ref byte[] descriptor){descriptor=sd;return 0;}
    public override int Overwrite(object node,object desc,uint attr,bool replace,ulong allocation,out FI info){
        info=default;return STATUS_ACCESS_DENIED;
    }
    public override int Open(string name,uint options,uint access,out object node,out object desc,out FI info,out string normalized){
        lock(gate){
            node=desc=null;normalized=null;info=default;
            if(closing)return STATUS_ACCESS_DENIED;
            var n=Lookup(Key(name));if(n==null)return STATUS_OBJECT_NAME_NOT_FOUND;
            active[n.Path]=n;n.Handles++;node=n;normalized=Native(n.Path);info=n.Info;return 0;
        }
    }
    public override int Create(string name,uint options,uint access,uint attr,byte[] security,ulong allocation,out object node,out object desc,out FI info,out string normalized){
        lock(gate){
            node=desc=null;normalized=null;info=default;
            var path=Key(name);if(closing||path=="")return STATUS_ACCESS_DENIED;
            if(Lookup(path)!=null)return STATUS_OBJECT_NAME_COLLISION;
            var parent=Vault.Parent(path);path=(v.Find(parent)??parent)+path[parent.Length..];
            try{Vault.Valid(path);}catch(Notice){return STATUS_OBJECT_NAME_INVALID;}
            bool dir=(options&1)!=0;
            if(dir)v.Folder(path);
            else if(writers!=0||v.Writing)return STATUS_SHARING_VIOLATION;
            var n=new Node(path,dir?v.Data.items[path]:new Entry{empty=true}){Handles=1};
            if(!dir){
#if DEBUG
                Check.Log($"create {path} allocation {allocation}");
#endif
                n.Upload=new Writer(v,path);writers++;desc=n.Upload;
            }
            active[path]=n;node=n;info=n.Info;normalized=Native(path);return 0;
        }
    }
    public override int GetFileInfo(object node,object desc,out FI info){info=((Node)node).Info;return 0;}
    public override int SetBasicInfo(object node,object desc,uint attr,ulong created,ulong accessed,ulong modified,ulong changed,out FI info){
#if DEBUG
        Check.Log("basic "+((Node)node).Path);
#endif
        return GetFileInfo(node,desc,out info);
    }
    public override int SetFileSize(object node,object desc,ulong size,bool allocation,out FI info){
        var n=(Node)node;info=n.Info;
#if DEBUG
        Check.Log($"size {size} alloc {allocation}");
#endif
        if(size==(ulong)n.Length||allocation&&size>=(ulong)n.Length)return 0;
        if(desc is not Writer w||size<(ulong)n.Length||size>Mount.Capacity)return STATUS_ACCESS_DENIED;
        w.Expected=(long)size;v.Expected=w.Expected;info.FileSize=size;info.AllocationSize=(size+4095)&~4095UL;return 0;
    }
    public override int Flush(object node,object desc,out FI info){
#if DEBUG
        Check.Log("flush "+(node as Node)?.Path);
#endif
        info=(node as Node)?.Info??default;return 0;
    }
    public override int Rename(object node,object desc,string oldName,string name,bool replace){
        var n=(Node)node;
        lock(gate){
            if(writers>0||n.Upload!=null||n.Path==""||active.Keys.Any(k=>k.StartsWith(n.Path+"/",StringComparison.OrdinalIgnoreCase)))return STATUS_ACCESS_DENIED;
            var path=Key(name);
            if(Lookup(path)!=null&&!path.Equals(n.Path,StringComparison.OrdinalIgnoreCase))return STATUS_OBJECT_NAME_COLLISION;
            v.Rename(n.Path,path);active.Remove(n.Path);n.Path=path;active[path]=n;return 0;
        }
    }
    public override bool ReadDirectoryEntry(object node,object desc,string pattern,string marker,ref object context,out string name,out FI info){
        if(context==null){
            lock(gate){
                var n=(Node)node;
                var list=new List<(string,FI)>();
                if(n.Path!=""){list.Add((".",n.Info));list.Add(("..",Lookup(Vault.Parent(n.Path)).Info));}
                foreach(var kv in v.Data.items.Where(k=>Vault.Parent(k.Key)==n.Path).OrderBy(k=>k.Key,StringComparer.OrdinalIgnoreCase))
                    list.Add((Path.GetFileName(kv.Key),(active.GetValueOrDefault(kv.Key)??new Node(kv.Key,kv.Value)).Info));
                int start=0;
                if(marker!=null){
                    int found=list.FindIndex(t=>t.Item1.Equals(marker,StringComparison.OrdinalIgnoreCase));
                    start=found<0?list.Count:found+1;
                }
                context=new Queue<(string,FI)>(list.Skip(start));
            }
        }
        if(((Queue<(string,FI)>)context).TryDequeue(out var next)){(name,info)=next;return true;}
        name=null;info=default;return false;
    }
    public override int Read(object node,object desc,IntPtr buffer,ulong offset,uint len,out uint done){
        var n=(Node)node;done=0;
        if(offset>=(ulong)n.Length)return STATUS_END_OF_FILE;
        if(n.Upload!=null)return STATUS_SHARING_VIOLATION;
        var count=(int)Math.Min(len,(ulong)n.Length-offset);
        var data=new byte[count];using var stream=new MemoryStream(data);
        v.Read(n.File,stream,(long)offset,(long)offset+count).GetAwaiter().GetResult();
        Marshal.Copy(data,0,buffer,count);done=(uint)count;return 0;
    }
    sealed class Writer{
        public readonly Pipe Pipe=new(new PipeOptions(pauseWriterThreshold:1048576,resumeWriterThreshold:524288));
        public long Expected,Buffered;
        public readonly SortedDictionary<long,byte[]> Ahead=new();
        public bool Finished,Failed;
        public CancellationTokenSource Abort=new();
        public readonly Task Transfer;
        public Writer(Vault v,string path){
            Transfer=Task.Run(async()=>{
                await using var stream=Pipe.Reader.AsStream();
                await v.Stage(path,stream,null,Abort.Token);
                while(v.Pending>0&&v.Failure=="")await Task.Delay(40);
                if(v.Failure!="")throw new Notice(v.Failure);
            });
        }
    }
    public override int Write(object node,object desc,IntPtr buffer,ulong offset,uint len,bool append,bool constrained,out uint done,out FI info){
        var n=(Node)node;done=0;info=n.Info;
        if(desc is not Writer w)return STATUS_ACCESS_DENIED;
        lock(n){
            if(w.Finished||w!=n.Upload)return STATUS_ACCESS_DENIED;
            long start=append?n.Length:checked((long)offset);
            if(start<n.Length)return STATUS_ACCESS_DENIED;
            var bytes=new byte[len];Marshal.Copy(buffer,bytes,0,(int)len);
            // Windows pipelines large copies. Drain out-of-order requests in
            // file order, with a bounded reorder buffer and no sparse holes.
            if(start>n.Length){
                if(w.Buffered+len>64L*1024*1024||!w.Ahead.TryAdd(start,bytes))return STATUS_INVALID_PARAMETER;
                w.Buffered+=len;
            }else{
                while(true){
                    if(w.Pipe.Writer.WriteAsync(bytes).AsTask().GetAwaiter().GetResult().IsCompleted)return STATUS_IO_DEVICE_ERROR;
                    n.Length+=bytes.Length;
                    if(!w.Ahead.Remove(n.Length,out bytes))break;
                    w.Buffered-=bytes.Length;
                }
            }
            info=n.Info;
            if(w.Expected>0&&n.Length==w.Expected&&w.Buffered==0&&!Finish(n,w,false))return STATUS_IO_DEVICE_ERROR;
            done=len;return 0;
        }
    }
    // CopyFile usually sets EOF before writing. Its final write can return
    // a Telegram error. Streams of unknown length finish during WinFsp cleanup.
    bool Finish(Node n,Writer w,bool abort){
        if(w.Finished)return !w.Failed;
        w.Finished=true;
        if(abort)w.Abort.Cancel();
        try{
            w.Pipe.Writer.Complete();w.Transfer.GetAwaiter().GetResult();
        }catch(Exception ex){
            w.Failed=true;
            if(!abort)ExceptionHandler(ex);
        }
        return !w.Failed;
    }
    public override int CanDelete(object node,object desc,string name)=>
        desc is Writer w&&!w.Finished?0:STATUS_ACCESS_DENIED;
    public override void Cleanup(object node,object desc,string name,uint flags){
        if(desc is not Writer w)return;
        var n=(Node)node;
        bool incomplete=w.Buffered!=0||w.Expected>0&&w.Expected!=n.Length;
        Finish(n,w,incomplete||(flags&CleanupDelete)!=0);
        w.Abort.Dispose();
        lock(gate){
            writers--;n.Upload=null;v.Expected=0;
            if(v.Data.items.TryGetValue(n.Path,out var f)){n.File=f;n.Length=f.size;}
            else n.Length=0;
        }
    }
    public override void Close(object node,object desc){
        var n=(Node)node;
        lock(gate){if(--n.Handles==0)active.Remove(n.Path);}
    }
}
