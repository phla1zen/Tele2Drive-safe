namespace TeleDrive;
sealed partial class Vault {
    const int Step=512*1024;
    public readonly SemaphoreSlim Writer=new(1);
    public bool Writing=>Writer.CurrentCount==0;
    public int Pending=>Data.items.Count(p=>p.Value.pending!=null);
    public volatile bool Sending;
    public volatile string Status="",Failure="";
    public volatile int Percent;
    public long Copied,Sent,Expected;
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
    // Upload temporary chunks as the drive receives bytes. Publish only after
    // the encrypted spool and its catalog entry have been committed.
    sealed class Prefix {
        public long Id=BitConverter.ToInt64(Store.Random(8));
        public int Count;
    }
    readonly Dictionary<(string,int),Prefix> early=new();
    async Task Feed(Entry f,long ready,Dictionary<int,Prefix> parts,CancellationToken ct){
        // Part boundaries are decimal GB, independent of spool block alignment.
        while(Sent<ready){
            ct.ThrowIfCancellationRequested();
            int part=(int)(Sent/Document);
            long pos=Sent%Document;
            int len=(int)Math.Min(Block,Math.Min(ready-Sent,Document-pos));
            if(pos==0&&len<Block)return;
            if(!parts.TryGetValue(part,out var p))parts[part]=p=new Prefix();
            var buf=ReadLocal(f with{size=ready},Sent,len);
            for(int j=0;j<len;j+=Step){
                ct.ThrowIfCancellationRequested();
                // Always leave the final chunk for SendQueue, which knows the total.
                if(pos+j+Step>=Document){
                    if(ready<(part+1)*Document)return;
                    Sent=(part+1)*Document;break;
                }
                if(j+Step>len||Sent+Step==ready)return;
                await Cloud.Chunk(p.Id,p.Count,-1,buf.AsSpan(j,Step).ToArray());
                p.Count++;Sent+=Step;
            }
        }
    }
    public async Task Stage(string path,Stream input,long? size,CancellationToken cancel=default){
        await Writer.WaitAsync(cancel);
        string temp=null;
        var parts=new Dictionary<int,Prefix>();
        bool stream=false;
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
                    if(total==0)stream=got==Block&&(size==null||size>Block)&&Cloud.Large&&enabled&&Pending==0&&Failure=="";
                    var sealedBlock=Store.Seal(Convert.FromHexString(item.key),buf.AsSpan(0,got),Store.AAD(total/Block));
                    await output.WriteAsync(sealedBlock,cancel);
                    total+=got;Copied=total;
                    if(stream&&got==Block){
                        await output.FlushAsync(cancel);
                        try{await Feed(item,total,parts,cancel);}
                        catch(Exception) when(!cancel.IsCancellationRequested){stream=false;parts.Clear();}
                    }
                    if(got<len)break;
                }
                output.Flush(true);
            }
            cancel.ThrowIfCancellationRequested();
            item=item with {size=total,empty=total==0,pending=total==0?null:item.pending};
            lock(gate){
                Check(path,true);
                if(total>Block)foreach(var pair in parts)
                    if(total-pair.Key*Document>Block)early[(item.pending,pair.Key)]=pair.Value;
                Commit(Data with{items=new(Data.items){[path]=item}});
            }
            if(total==0)File.Delete(temp);
            temp=null;
        }finally{
            if(temp!=null){
                lock(gate)foreach(var key in early.Keys.Where(k=>k.Item1==Path.GetFileNameWithoutExtension(temp)).ToArray())early.Remove(key);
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
                Entry f;lock(gate)f=Data.items.Values.FirstOrDefault(e=>e.pending!=null);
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
                        // Keep the old 16 MiB hashes for older readers. The additional
                        // hashes authenticate each independent Telegram range request.
                        var pageSha256=new List<string>();
                        Prefix p;
                        lock(gate)early.Remove((f.pending,part),out p);
                        var id=p?.Id??BitConverter.ToInt64(Store.Random(8));
                        int chunks=(int)((len+Step-1)/Step);
                        for(long pos=0;pos<len;pos+=Block){
                            var buf=ReadLocal(f,start+pos,(int)Math.Min(Block,len-pos));
                            hashes.Add(Store.Hex(SHA256.HashData(buf)));
                            for(int j=0;j<buf.Length;j+=Step){
                                int i=(int)((pos+j)/Step);
                                pageSha256.Add(Store.Hex(SHA256.HashData(buf.AsSpan(j,Math.Min(Step,buf.Length-j)))));
                                if(i>=(p?.Count??0))await Cloud.Chunk(id,i,i+1==chunks?chunks:-1,buf.AsSpan(j,Math.Min(Step,buf.Length-j)).ToArray());
                                Percent=(int)(99L*(i+1)/chunks);
                            }
                        }
                        var rec=await Cloud.Publish(Data.chat,filename,caption,id,chunks,len);
                        result=JsonSerializer.SerializeToElement(new{rec.mid,rec.doc,size=len,name=filename,hashes,pageSha256});
                    }
                }
                lock(gate){
                    var current=Data.items.Single(k=>k.Value.pending==f.pending);
                    var updated=current.Value with{parts=[..f.parts,result],pending=part+1==count?null:f.pending};
                    Commit(Data with{items=new(Data.items){[current.Key]=updated}});
                    if(updated.pending==null)try{File.Delete(StageName(f));}catch{}
                }
                if(Pending>0)await Task.Delay(1100);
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
    readonly record struct RangeKey(string File,int Part,int Index,int Width);
    const int CacheLimit=64*1024*1024;
    readonly object cacheLock=new();
    readonly SemaphoreSlim network=new(4);
    readonly Dictionary<RangeKey,byte[]> blocks=new();
    readonly Queue<RangeKey> fifo=new();
    readonly Dictionary<RangeKey,Task<byte[]>> fetching=new();
    int cachedBytes;
    bool closed;

    static RangeKey Locate(Entry f,long pos){
        var width=f.docsize??long.MaxValue;
        int part=checked((int)(pos/width));
        int page=f.docsize!=null&&f.parts[part].TryGetProperty("pageSha256",out _)?Step:Block;
        return new(f.key,part,checked((int)(pos%width/page)),page);
    }
    async Task<byte[]> LoadRange(Entry f,RangeKey key){
        int i=key.Part,j=key.Index;
        if(f.docsize==null){
            var id=f.parts[j].GetString();
            return Store.Open(Convert.FromHexString(f.key),await Cloud.Fetch(id),Store.AAD(j));
        }
        var rec=f.parts[i];long size=rec.GetProperty("size").GetInt64();
        if(size!=Math.Min(f.docsize.Value,f.size-i*f.docsize.Value))throw new InvalidDataException();
        long start=(long)j*key.Width;
        int length=checked((int)Math.Min(key.Width,size-start));
        var bytes=rec.TryGetProperty("fid",out var fid)?await Cloud.Fetch(fid.GetString()):
            await Cloud.Read(Data.chat,rec.GetProperty("mid").GetInt32(),rec.GetProperty("doc").GetInt64(),size,start,length);
        var hashes=rec.GetProperty(key.Width==Step?"pageSha256":"hashes");
        if(bytes.Length!=length||Store.Hex(SHA256.HashData(bytes))!=hashes[j].GetString())
            throw new Notice(L("Перевірка фрагмента не пройшла. Повтори відкриття.","File verification failed. Try opening the file again."));
        return bytes;
    }
    Task<byte[]> Verified(Entry f,RangeKey key){
        lock(cacheLock){
            if(closed)throw new ObjectDisposedException(nameof(Vault));
            if(blocks.TryGetValue(key,out var hit))return Task.FromResult(hit);
            if(fetching.TryGetValue(key,out var active))return active;
            // Only identical ranges wait on one another. A seek to the end of
            // a movie need not wait for a slow thumbnail reader at the start.
            var task=Task.Run(async()=>{
                await network.WaitAsync();
                try{
                    lock(cacheLock)if(closed)throw new ObjectDisposedException(nameof(Vault));
                    var bytes=await LoadRange(f,key);
                    lock(cacheLock){
                        if(!closed){
                            while(cachedBytes+bytes.Length>CacheLimit&&fifo.TryDequeue(out var old)){
                                cachedBytes-=blocks[old].Length;blocks.Remove(old);
                            }
                            if(bytes.Length<=CacheLimit){
                                blocks.Add(key,bytes);fifo.Enqueue(key);cachedBytes+=bytes.Length;
                            }
                        }
                    }
                    return bytes;
                }finally{
                    lock(cacheLock)fetching.Remove(key);
                    network.Release();
                }
            });
            fetching.Add(key,task);
            return task;
        }
    }
    public async Task PrepareVideo(Entry f){
        if(f.pending!=null||f.size==0)return;
        // MP4 indexes are often at EOF. Warm both ends before launching the
        // associated player so its open timeout does not include both requests.
        await Task.WhenAll(Verified(f,Locate(f,0)),Verified(f,Locate(f,f.size-1)));
    }
    public async Task Read(Entry f,Stream output,long first,long end,CancellationToken ct=default){
        if(first<0||end<first||end>f.size)throw new ArgumentOutOfRangeException();
        long pos=first;
        while(pos<end){
            ct.ThrowIfCancellationRequested();
            byte[] buf=null;long offset=pos%Block;
            if(f.pending!=null){
                lock(gate){
                    f=Data.items.Values.FirstOrDefault(e=>e.key==f.key)??f;
                    if(f.pending!=null)buf=Staged(f,pos/Block);
                }
            }
            if(buf==null){
                var key=Locate(f,pos);
                offset=pos%(f.docsize??long.MaxValue)%key.Width;
                var current=Verified(f,key);
                // Queue only pages explicitly covered by this read.
                if(key.Width==Step&&end-pos>Step-offset){
                    long next=pos-offset+Step;
                    var batch=new List<Task<byte[]>>{current};
                    for(int k=1;k<4&&next<end&&next<(key.Part+1)*f.docsize.Value;k++,next+=Step)
                        batch.Add(Verified(f,Locate(f,next)));
                    foreach(var page in await Task.WhenAll(batch)){
                        int size=(int)Math.Min(end-pos,page.Length-offset);
                        if(size<=0)throw new InvalidDataException();
                        await output.WriteAsync(page.AsMemory((int)offset,size),ct);
                        pos+=size;offset=0;
                    }
                    continue;
                }
                buf=await current;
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
