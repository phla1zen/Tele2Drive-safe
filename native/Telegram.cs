using System.Net.Http;
using System.Net.Http.Headers;
using TL;
using WTelegram;
namespace TeleDrive;
interface ICloud:IDisposable {
    long Id {get;}
    string Name {get;}
    bool Large {get;}
    Task<string> Small(long chat,string name,byte[] bytes,string caption);
    Task<byte[]> Fetch(string fid);
    Task Chunk(long id,int index,int total,byte[] bytes);
    Task<(int mid,long doc)> Publish(long owner,string name,string caption,long id,int count,long size);
    Task<byte[]> Read(long owner,int mid,long doc,long size,long offset,int length);
}
sealed class Telegram:ICloud {
    readonly string token;
    public long Id {get;private set;}
    public string Name {get;private set;}
    readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(120),MaxResponseContentBufferSize=21_000_000};
    Client mt;
    public bool Large=>mt!=null;
    public Telegram(string t){
        if(!Regex.IsMatch(t,@"^[1-9][0-9]{4,19}:[a-zA-Z0-9_-]{24,100}$"))throw new Notice(L("Перевір токен від @BotFather.","Check the token from @BotFather."));
        token=t;
    }
    async Task<JsonElement> Call(string method,object data=null,HttpContent content=null){
        using var req=content??new StringContent(JsonSerializer.Serialize(data??new{}),Encoding.UTF8,"application/json");
        using var resp=await client.PostAsync($"https://api.telegram.org/bot{token}/{method}",req);
        using var json=JsonDocument.Parse(await resp.Content.ReadAsByteArrayAsync());
        if(!json.RootElement.GetProperty("ok").GetBoolean()){
            int code=(int)resp.StatusCode;
            throw new Notice(code switch{
                401=>L("Токен недійсний. Зміни бота.","Invalid token. Switch bots."),
                403=>L("Натисни «Запустити» у своєму боті.","Press Start in your bot chat."),
                429=>L("Ліміт Telegram. Віднови чергу пізніше.","Telegram rate limit. Resume later."),
                _=>L("Telegram відхилив запит.","Telegram rejected the request.")+" "+code
            });
        }
        return json.RootElement.GetProperty("result").Clone();
    }
    public async Task Verify(){
        var me=await Call("getMe");
        Id=me.GetProperty("id").GetInt64();Name=me.GetProperty("username").GetString();
        if(!me.GetProperty("is_bot").GetBoolean()||(await Call("getWebhookInfo")).GetProperty("url").GetString()!="")
            throw new Notice(L("Використай окремого бота без вебхуків.","Use a dedicated bot with no webhook."));
    }
    public async Task<long> Pair(string code){
        var result=await Call("getUpdates",new{timeout=0,limit=100,allowed_updates=new[]{"message"}});
        HashSet<long> ids=[];
        foreach(var upd in result.EnumerateArray()){
            if(!upd.TryGetProperty("message",out var m)||!m.TryGetProperty("text",out var text)||text.GetString()!=code||
               m.TryGetProperty("forward_origin",out _)||!m.TryGetProperty("from",out var user))continue;
            var chat=m.GetProperty("chat");long id=chat.GetProperty("id").GetInt64();
            if(chat.GetProperty("type").GetString()=="private"&&user.GetProperty("id").GetInt64()==id)ids.Add(id);
        }
        if(ids.Count!=1)throw new Notice(L("Надішли код у приватний чат із ботом і повтори.","Send the code privately to your bot and retry."));
        return ids.Single();
    }
    public async Task Connect(string api){
        var a=api.Split(':');
        if(a.Length!=2||!int.TryParse(a[0],out var n)||n<=0||!Regex.IsMatch(a[1],"^[a-fA-F0-9]{32}$"))
            throw new Notice(L("Перевір App ID та App Hash.","Check your App ID and App Hash."));
        var next=new Client(k=>k switch{"api_id"=>a[0],"api_hash"=>a[1],"bot_token"=>token,"device_model"=>Brand,"app_version"=>"2.0",_=>null},new MemoryStream());
        try{
            var who=await next.LoginBotIfNeeded(token).WaitAsync(TimeSpan.FromSeconds(60));
            if(who.id!=Id||!who.IsBot)throw new Notice(L("Не вдалося підтвердити бота.","Could not verify the bot."));
        }catch{next.Dispose();throw;}
        mt?.Dispose();mt=next;
    }
    public async Task<string> Small(long chat,string name,byte[] bytes,string caption){
        if(name.IndexOfAny(['\r','\n','"','\\','/'])>=0)throw new InvalidDataException();
        using var data=new MultipartFormDataContent{HeaderEncodingSelector=(_,_)=>Encoding.UTF8};
        data.Add(new StringContent(chat.ToString()),"chat_id");
        data.Add(new StringContent("true"),"disable_notification");
        data.Add(new StringContent("true"),"disable_content_type_detection");
        if(caption!=null)data.Add(new StringContent(caption),"caption");
        var file=new ByteArrayContent(bytes);
        file.Headers.ContentType=new MediaTypeHeaderValue("application/octet-stream");
        file.Headers.TryAddWithoutValidation("Content-Disposition",$"form-data; name=\"document\"; filename=\"{name}\"");
        data.Add(file);
        var msg=await Call("sendDocument",content:data);
        var doc=msg.GetProperty("document");
        if(msg.GetProperty("chat").GetProperty("id").GetInt64()!=chat||doc.GetProperty("file_size").GetInt64()!=bytes.Length)throw new InvalidDataException();
        return doc.GetProperty("file_id").GetString();
    }
    public async Task<byte[]> Fetch(string fid){
        string path=(await Call("getFile",new{file_id=fid})).GetProperty("file_path").GetString();
        if(!Regex.IsMatch(path,@"^[a-zA-Z0-9_./-]+$")||path.Contains(".."))throw new InvalidDataException();
        return await client.GetByteArrayAsync($"https://api.telegram.org/file/bot{token}/{path}");
    }
    Client Api=>mt??throw new Notice(L("Підключи «Великі файли» й продовж чергу.","Connect Large files and resume the queue."));
    public async Task Chunk(long id,int index,int total,byte[] bytes){
        if(!await Api.Upload_SaveBigFilePart(id,index,total,bytes).WaitAsync(TimeSpan.FromMinutes(3)))throw new IOException();
    }
    public async Task<(int mid,long doc)> Publish(long owner,string name,string caption,long id,int count,long size){
        var input=new InputFileBig{id=id,name=name,parts=count};
        var msg=await Api.SendMediaAsync(new InputPeerUser(owner,0),caption,input,"application/octet-stream");
        if(msg.peer_id.ID!=owner||msg.media is not MessageMediaDocument {document:Document d}||d.size!=size)throw new InvalidDataException();
        return (msg.id,d.id);
    }
    public async Task<byte[]> Read(long owner,int mid,long doc,long size,long offset,int length){
        var messages=await Api.Messages_GetMessages([new InputMessageID{id=mid}]);
        if(messages.Messages.FirstOrDefault() is not TL.Message m||m.peer_id.ID!=owner||
           m.media is not MessageMediaDocument {document:Document d}||d.id!=doc||d.size!=size)
            throw new Notice(L("Документ змінено або видалено в Telegram.","Telegram document changed or missing."));
        var location=new InputDocumentFileLocation{id=d.id,access_hash=d.access_hash,file_reference=d.file_reference,thumb_size=""};
        var dc=await Api.GetClientForDC(d.dc_id);
        using var stream=new MemoryStream(length);
        while(stream.Length<length){
            if(await dc.Upload_GetFile(location,offset+stream.Length,524288) is not Upload_File chunk||chunk.bytes.Length==0)throw new InvalidDataException();
            stream.Write(chunk.bytes,0,Math.Min(length-(int)stream.Length,chunk.bytes.Length));
        }
        return stream.ToArray();
    }
    public void Dispose(){mt?.Dispose();client.Dispose();}
}
