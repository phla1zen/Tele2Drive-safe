namespace TeleDrive;
sealed partial class Vault {
    const int Step=512*1024;
    public readonly SemaphoreSlim Writer=new(1);
    public bool Writing=>Writer.CurrentCount==0;
    public int Pending=>Data.items.Count(p=>p.Value.pending!=null);
    public volatile bool Sending;
    public volatile string Status="",Failure="";
    public volatile int Percent;
    public long Copied,Sent;
    volatile bool enabled;
    readonly object sendLock=new();
    public string Spool=>FileName+".uploads";
    string StageName(Entry f){
        if(!Regex.IsMatch(f.pending??"","^[0-9a-f]{32}$"))throw new InvalidDataException();
        return Path.Combine(Spool,f.pending+".bin");
    }
    public void Resume(){lock(sendLock){enabled=true;Failure="";Kick();}}
    void Kick(){
        lock(sendLock){
            if(!enabled||Sending||Failure!=""||Pending==0)return;
            Sending=true;
            _=Task.Run(SendQueue);
        }
    }
    sealed class Prefix {
        public long Id=BitConverter.ToInt64(Store.Random(8));
        public int Count;
        public long Available;
        public volatile bool End;
        public Task Task;
    }
    Prefix prefix;
    string earlyKey;
    async Task Begin(Entry entry,Prefix p,byte[] first){
        var block=first;
        while(!p.End&&(long)(p.Count+1)*Step<Document){
            var pos=(long)p.Count*Step;
            if(pos>0&&pos%Block==0){
                var ready=Interlocked.Read(ref p.Available);
                if(ready<pos+Block){await Task.Delay(40);continue;}
                block=Staged(entry with{size=ready},pos/Block);
            }
            await Cloud.Chunk(p.Id,p.Count,-1,block.AsSpan((int)(pos%Block),Step).ToArray());
            p.Count++;Sent=(long)p.Count*Step;
        }
    }
    public async Task Stage(string path,Stream input,long? size,CancellationToken cancel=default){
        await Writer.WaitAsync(cancel);
        string temp=null;
        Prefix p=null;
        try{
            lock(gate)Check(path,true);
            Copied=Sent=0;Percent=0;
            var item=new Entry{original=Path.GetFileName(path),docsize=Document,key=Store.Hex(Store.Random(32)),pending=Store.Hex(Store.Random(16))};
            Directory.CreateDirectory(Spool);
            temp=StageName(item);
            long total=0;
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){
                while(!size.HasValue||total<size.Value){
                    var len=(int)Math.Min(Block,(size??long.MaxValue)-total);
                    byte[] buf=new byte[len];int got=0;
                    while(got<len){
                        int n=await input.ReadAsync(buf.AsMemory(got),cancel);
                        if(n==0)break;
                        got+=n;
                    }
                    if(got<len&&size.HasValue)throw new EndOfStreamException();
                    if(got==0)break;
                    if(total==0&&got==Block&&(size==null||size>Block)&&Cloud.Large&&enabled&&!Sending&&Pending==0&&Failure==""&&prefix==null){
                        p=new Prefix();var stable=item;
                        p.Task=Task.Run(()=>Begin(stable,p,buf));
                    }
                    var sealedBlock=Store.Seal(Convert.FromHexString(item.key),buf.AsSpan(0,got),Store.AAD(total/Block));
                    await output.WriteAsync(sealedBlock,cancel);
                    total+=got;Copied=total;
                    if(p!=null){await output.FlushAsync(cancel);Interlocked.Exchange(ref p.Available,total);}
                    if(got<len)break;
                }
                output.Flush(true);
            }
            if(p!=null)p.End=true;
            item=item with {size=total,empty=total==0,pending=total==0?null:item.pending};
            lock(gate){
                Check(path,true);
                if(p!=null&&total>Block){prefix=p;earlyKey=item.pending;}
                Commit(Data with{items=new(Data.items){[path]=item}});
            }
            if(total==0)File.Delete(temp);
            temp=null;
        }finally{
            if(p!=null)p.End=true;
            if(temp!=null){
                if(prefix==p){prefix=null;earlyKey=null;}
                try{File.Delete(temp);}catch{}
            }
            Copied=Sent=0;
            Writer.Release();
        }
        Kick();
    }
    byte[] Staged(Entry f,long index,bool encrypted=false){
        var len=checked((int)Math.Min(Block,f.size-index*Block));
        using var input=new FileStream(StageName(f),FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        input.Position=index*(Block+28L);
        byte[] b=new byte[len+28];input.ReadExactly(b);
        var raw=Store.Open(Convert.FromHexString(f.key),b,Store.AAD(index));
        return encrypted?b:raw;
    }
    async Task SendQueue(){
        try{
            while(enabled){
                var f=Data.items.Values.FirstOrDefault(e=>e.pending!=null);
                if(f==null)break;
                long width=f.docsize??Block;
                int count=checked((int)((f.size+width-1)/width)),part=f.parts.Length;
                long start=width*part,len=Math.Min(width,f.size-start);
                string name=f.original??"data.bin";
                Status=$"{part+1}/{count}  ·  {name}";Percent=0;
                JsonElement result;
                if(f.docsize==null){
                    result=JsonSerializer.SerializeToElement(await Cloud.Small(Data.chat,Store.Hex(Store.Random(8))+".bin",Staged(f,part,true),null));
                }else{
                    var suffix=count==1?"":$".part {part+1:000}";
                    var filename=name[..Math.Min(name.Length,240-suffix.Length)]+suffix;
                    var caption=count==1?name:$"{name}  •  part {part+1:000} / {count:000}";
                    var hashes=new List<string>();
                    if(len<=Block){
                        byte[] bytes=ReadLocal(f,start,(int)len);
                        hashes.Add(Store.Hex(SHA256.HashData(bytes)));
                        string fid=await Cloud.Small(Data.chat,filename,bytes,caption);
                        result=JsonSerializer.SerializeToElement(new{fid,size=len,name=filename,hashes});
                    }else{
                        var p=earlyKey==f.pending?prefix:null;
                        if(p!=null){
                            prefix=null;earlyKey=null;
                            await p.Task;
                        }
                        var id=p?.Id??BitConverter.ToInt64(Store.Random(8));
                        int chunks=(int)((len+Step-1)/Step);
                        for(long pos=0;pos<len;pos+=Block){
                            var buf=ReadLocal(f,start+pos,(int)Math.Min(Block,len-pos));
                            hashes.Add(Store.Hex(SHA256.HashData(buf)));
                            for(int j=0;j<buf.Length;j+=Step){
                                int i=(int)((pos+j)/Step);
                                if(i>=(p?.Count??0))await Cloud.Chunk(id,i,i+1==chunks?chunks:-1,buf.AsSpan(j,Math.Min(Step,buf.Length-j)).ToArray());
                                Percent=(int)(100L*(i+1)/chunks);
                            }
                        }
                        var rec=await Cloud.Publish(Data.chat,filename,caption,id,chunks,len);
                        result=JsonSerializer.SerializeToElement(new{rec.mid,rec.doc,size=len,name=filename,hashes});
                    }
                }
                lock(gate){
                    var current=Data.items.Single(k=>k.Value.pending==f.pending);
                    var updated=current.Value with{parts=[..f.parts,result],pending=part+1==count?null:f.pending};
                    Commit(Data with{items=new(Data.items){[current.Key]=updated}});
                    if(updated.pending==null)try{File.Delete(StageName(f));}catch{}
                }
                await Task.Delay(1100);
            }
        }catch(Exception x){Failure=Error(x);}
        finally{lock(sendLock){Sending=false;Status="";Percent=0;Kick();}}
    }
    byte[] ReadLocal(Entry f,long offset,int n){
        var b=Staged(f,offset/Block);int start=(int)(offset%Block);
        if(start==0&&b.Length==n)return b;
        var res=new byte[n];int first=Math.Min(n,b.Length-start);
        Array.Copy(b,start,res,0,first);
        if(first<n)Array.Copy(Staged(f,offset/Block+1),0,res,first,n-first);
        return res;
    }
    public async Task Read(Entry f,Stream output,long first,long end,CancellationToken ct=default){
        long pos=first;
        while(pos<end){
            ct.ThrowIfCancellationRequested();
            byte[] buf=null;
            long offset=pos%Block;
            if(f.pending!=null){
                lock(gate){
                    f=Data.items.Values.FirstOrDefault(e=>e.key==f.key)??f;
                    if(f.pending!=null)buf=Staged(f,pos/Block);
                }
            }
            if(buf==null&&f.docsize==null){
                var id=f.parts[(int)(pos/Block)].GetString();
                buf=Store.Open(Convert.FromHexString(f.key),await Cloud.Fetch(id),Store.AAD(pos/Block));
            }else if(buf==null){
                long width=f.docsize.Value;
                int i=(int)(pos/width),j=(int)((pos%width)/Block);
                var rec=f.parts[i];long size=rec.GetProperty("size").GetInt64();
                int n=(int)Math.Min(Block,size-(long)j*Block);
                buf=rec.TryGetProperty("fid",out var fid)?await Cloud.Fetch(fid.GetString()):
                    await Cloud.Read(Data.chat,rec.GetProperty("mid").GetInt32(),rec.GetProperty("doc").GetInt64(),size,(long)j*Block,n);
                if(buf.Length!=n||Store.Hex(SHA256.HashData(buf))!=rec.GetProperty("hashes")[j].GetString())throw new CryptographicException();
                offset=pos%width%Block;
            }
            int take=(int)Math.Min(end-pos,buf.Length-offset);
            if(take<=0)throw new InvalidDataException();
            await output.WriteAsync(buf.AsMemory((int)offset,take),ct);pos+=take;
        }
    }
    public async Task Download(Entry f,string path){
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var dst=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))await Read(f,dst,0,f.size);
            File.Move(tmp,path);
        }finally{File.Delete(tmp);}
    }
}
