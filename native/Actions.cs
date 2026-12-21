using Microsoft.Win32;
namespace TeleDrive;
sealed partial class MainWindow {
    async Task Toggle(){
        Say("");
        if(drive!=null){await drive.Stop();drive=null;UpdateDisk();return;}
        if(!Confirm(L($"Підключити диск і автоматично надсилати нові та відкладені файли боту @{cloud.Name}?\n\nВміст і назви буде видно в Telegram. Інші програми на ПК матимуть доступ до диска. 1 ПБ — віртуальний розмір. Черга потребує вільного місця біля каталогу.",
        $"Mount the drive and automatically send new and queued files to @{cloud.Name}?\n\nNames and contents will be visible in Telegram. Other apps on this PC can access the drive. 1 PB is virtual. The queue needs local space beside the catalog.")))return;
        Say(L("Підключаю диск…","Mounting drive…"));
        var d=new Mount(vault);await Task.Run(()=>d.Start());drive=d;vault.Resume();UpdateDisk();
        Say(L("Відкрий «Цей ПК» у Провіднику.","Open This PC in File Explorer."));
        await Task.Delay(500);d.Announce();
    }
    async Task SignOut(bool quit){
        Say("");
        if(vault==null)return;
        if(vault.Writing||vault.Sending)throw new Notice(L("Дочекайся завершення передачі або згорни програму в трей.","Let transfers finish or hide the app to the tray."));
        if(vault.Pending>0&&!Confirm(L("Зберегти чергу на цьому ПК? Не переміщуй .tgd та .uploads.","Keep the queue on this PC? Leave .tgd and .uploads together.")))return;
        if(drive!=null){await drive.Stop();drive=null;}
        if(vault.Sending||vault.Writing)throw new Notice(L("Триває надсилання. Повтори після завершення.","Sending files. Try again when finished."));
        vault.Dispose();vault=null;cloud.Dispose();cloud=null;displayed=null;tray?.Dispose();tray=null;
        if(quit){exit=true;Close();}else Login();
    }
    async Task Upload(){
        Say("");
        var d=new OpenFileDialog{Multiselect=true,Title=L("Додати файли","Upload files")};
        if(d.ShowDialog(this)!=true)return;
        if(!Confirm(L($"Надіслати файли ({d.FileNames.Length}) і чергу боту @{cloud.Name}? Назви й вміст буде видно в чаті без додаткового шифрування.",
            $"Send {d.FileNames.Length} files and any queued items to @{cloud.Name}? Names and contents will be visible in the chat without extra encryption.")))return;
        vault.Resume();
        foreach(var file in d.FileNames){
            if(file.Equals(vault.FileName,StringComparison.OrdinalIgnoreCase)||file.StartsWith(vault.FileName+".",StringComparison.OrdinalIgnoreCase))
                throw new Notice(L("Для каталогу скористайся резервною копією.","Use Back up catalog for this file."));
            await Task.Run(async()=>{
                using var input=File.OpenRead(file);
                await vault.Stage(folder+"/"+Path.GetFileName(file),input,input.Length);
            });
        }
        Say(L("Файли додано. Перевір стан передачі перед виходом.","Files added. Check the transfer status before exiting."));
    }
    Task Resume(){
        Say("");
        if(Confirm(L($"Надіслати чергу боту @{cloud.Name}? Вміст нових файлів буде видно в чаті.",$"Send queued files to @{cloud.Name}? Their contents will be visible in chat.")))vault.Resume();
        return Task.CompletedTask;
    }
    async Task OpenFile(){
        if(table.SelectedItem is not ListBoxItem row||!vault.Data.items.TryGetValue((string)row.Tag,out var item))
            throw new Notice(L("Вибери файл зі списку.","Select a file from the list."));
        var name=(string)row.Tag;
        if(item.dir){folder=name;query="";Dashboard();return;}
        Vault.Valid(name);
        string[] supported=[".txt",".log",".pdf",".jpg",".jpeg",".png",".webp",".gif",".bmp",".tiff",".heic",
            ".mp4",".avi",".webm",".mov",".mkv",".m4v",".wmv",".mp3",".wav",".flac",".opus",".ogg",".m4a",".aac",".docx",".xlsx",".pptx"];
        if(!supported.Contains(Path.GetExtension(name),StringComparer.OrdinalIgnoreCase)){
            await Download();return;
        }
        if(drive==null)await Toggle();
        if(drive?.Letter==null)return;
        if(Path.GetExtension(name).ToLowerInvariant() is ".mp4" or ".avi" or ".webm" or ".mov" or ".mkv" or ".m4v" or ".wmv"){
            Say(L("Буферизація відео…","Buffering video…"));
            await vault.PrepareVideo(item);
        }
        var path=Path.GetFullPath(drive.Letter+name.Replace('/','\\'));
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true,Verb="open"});
        Say("");
    }
    async Task Download(){
        Say("");
        if(table.SelectedItem is not ListBoxItem row||!vault.Data.items.TryGetValue((string)row.Tag,out var item))
            throw new Notice(L("Вибери файл зі списку.","Select a file from the list."));
        var name=(string)row.Tag;
        if(item.dir){folder=name;query="";Dashboard();return;}
        var d=new SaveFileDialog{FileName=Path.GetFileName(name),OverwritePrompt=true};
        if(d.ShowDialog(this)!=true)return;
        if(File.Exists(d.FileName))throw new Notice(L("Обери нову назву файлу.","Choose a new file name."));
        Say(L("Завантажую й перевіряю дані…","Downloading and verifying…"));
        await Task.Run(()=>vault.Download(item,d.FileName));
        Say(L("Файл збережено й перевірено.","File saved and verified."));
    }
    async Task Mkdir(){
        Say("");var f=new Form(this,L("Нова папка","New folder"),folder==""?Brand:folder,"\uE8F4");
        var name=f.Text(L("Назва","Name"));
        if(!f.Show(L("Створити","Create")))return;
        string full=folder+"/"+name.Text.Trim();
        if(name.Text.Contains('/'))throw new Notice(L("Вкажи лише назву.","Enter just the folder name."));
        await Task.Run(()=>vault.Folder(full));query="";Dashboard();
    }
    async Task Backup(){
        Say("");
        var d=new SaveFileDialog{Filter=TgdFilter,DefaultExt="tgd",FileName="Backup "+DateTime.Now.ToString("yyyy-MM-dd HHmmss")+".tgd"};
        if(d.ShowDialog(this)!=true)return;
        await Task.Run(()=>vault.Backup(d.FileName));Say(L("Копію каталогу збережено.","Catalog backup saved."));
    }
    async Task Large(){
        Say("");
        if(vault.Sending||vault.Writing||drive!=null&&cloud.Large)throw new Notice(L("Перед зміною ключів дочекайся завершення копіювання й відключи диск.","Finish transfers and unmount the drive before replacing keys."));
        var f=new Form(this,L("Великі файли","Large files"),L("Візьми App ID та App Hash на my.telegram.org в API development tools. Windows запам’ятає їх після підключення. Документи понад 2 ГБ будуть розділені.",
            "Get App ID and App Hash from API development tools on my.telegram.org. Windows remembers them after connection. Files over 2 GB are split."),"\uE898");
        var saved=Pref.Secret(Pref.Api).Split(':');var id=f.Text("App ID",saved[0]);
        var hash=f.Secret("App Hash",saved.Length==2?saved[1]:"");
        f.Body.Add(Btn(L("Забути ключі","Forget keys"),()=>{
            Pref.Save(Pref.Api,"");id.Clear();hash.Clear();Say(L("Ключі видалено з Windows.","Keys removed from Windows."));f.Win.DialogResult=false;
        },"","flat",32));
        if(!f.Show(L("Підключити бота","Connect bot")))return;
        var keys=id.Text.Trim()+":"+hash.Password.Trim().ToLowerInvariant();
        Say(L("Підключаю Telegram API…","Connecting to Telegram API…"));
        await Task.Run(()=>((Telegram)cloud).Connect(keys));
        Dashboard();Pref.Save(Pref.Api,keys);Say(L("Великі файли підключено.","Large files connected."));
        if(vault.Pending>0)await Resume();
    }
    async Task Join(){
        Say("");
        var d=new OpenFileDialog{Filter=L("Перша частина","First part")+"|*.part 001"};
        if(d.ShowDialog(this)!=true)return;
        if(!d.FileName.EndsWith(".part 001"))throw new Notice(L("Вибери файл .part 001.","Choose the .part 001 file."));
        var f=new Form(this,L("Зібрати частини","Join parts"),L("Збережи всі частини з Telegram поруч і введи кількість із підпису. Без каталогу перевіряються лише розміри.","Save all parts from Telegram together and enter the count from the caption. Without a catalog only sizes are checked."),"\uE8C8");
        var n=f.Text(L("Кількість частин","Number of parts"));
        if(!f.Show(L("Далі","Next"))||!int.TryParse(n.Text,out var count)||count<2||count>99999)return;
        var dest=new SaveFileDialog{FileName=Path.GetFileName(d.FileName)[..^9]};
        if(dest.ShowDialog(this)!=true)return;
        var temp=dest.FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){
                for(int i=1;i<=count;i++){
                    Say($"{i} / {count}");
                    using var input=File.OpenRead(d.FileName[..^3]+i.ToString("000"));
                    if(input.Length<1||input.Length>Vault.Document||(i<count&&input.Length!=Vault.Document))throw new Notice(L("Неправильний розмір частини.","Invalid part size."));
                    await input.CopyToAsync(output);
                }
            }
            File.Move(temp,dest.FileName);Say(L("Файл зібрано.","Parts joined."));
        }finally{File.Delete(temp);}
    }
}
