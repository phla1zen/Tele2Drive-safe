using Microsoft.Win32;
using System.Diagnostics;
using System.Windows.Controls.Primitives;
namespace TeleDrive;
sealed partial class MainWindow {
    int view;
    TextBlock driveName,driveHint,transfer,stats,headline;
    Button mountBtn,continueBtn;
    ProgressBar progress;
    ListBox table;
    Catalog displayed;
    StackPanel empty;
    DateTime missing,lastRestart;
    string driveState;
    void Dashboard(){
        ResetStage();opening=false;displayed=null;table=null;stats=null;empty=null;headline=null;
        var columns=stage.Add(GridOf("224,*"));
        var nav=columns.At(GridOf("*","a,*,a"));nav.Background=Gradient("#132A50","#0B1935",80);
        var top=nav.At(Stack().Pad(15,25,15));
        top.Add(Logo(true).Pad(5,0,0,29));
        top.Add(Btn(L("Додати файли","Upload files"),()=>Run(Upload),"\uE898","main",46).Pad(0,0,0,23));
        void Page(string name,string icon,int n){
            top.Add(Btn(name,()=>{view=n;folder=query="";Dashboard();},icon,view==n?"active":"nav",43).Pad(0,2));
        }
        Page(L("Мій диск","My drive"),"\uE80F",0);
        Page(L("Передачі","Transfers"),"\uE895",1);
        top.Add(Btn(L("Великі файли","Large files"),()=>Run(Large),"\uE8F1","nav",43).Pad(0,2));
        top.Add(Btn(L("Зібрати частини","Join parts"),()=>Run(Join),"\uE8C8","nav",43).Pad(0,2));
        Page(L("Налаштування","Settings"),"\uE713",2);
        var foot=nav.At(Stack().Pad(15,0,15,16),0,2);
        var account=Stack();
        account.Add(Txt("@"+cloud.Name,13,White,true));
        account.Add(Txt(Path.GetFileName(vault.FileName),12,"#B1C9EF").Pad(0,4));
        var ab=foot.Add(Box(account,"#1D365F",12,13).Pad(0,0,0,8));ab.ToolTip=vault.FileName;
        foot.Add(Btn(L("У фон","Hide to tray"),HideToTray,"\uE921","nav",38));
        foot.Add(Btn(L("Закрити каталог","Lock catalog"),()=>Run(()=>SignOut(false)),"\uE72E","nav",38));
        var area=columns.At(GridOf("*","a,*,a").Pad(26,20,26,16),1);
        var head=area.At(GridOf("*,a").Pad(0,0,0,16));
        var titles=head.At(Stack());
        headline=titles.Add(Txt(view switch{1=>L("Передачі","Transfers"),2=>L("Налаштування","Settings"),_=>L("Мій диск","My drive")},27,Ink,true));
        stats=titles.Add(Txt("",13,Gray).Pad(0,3));stats.ToolTip=catalog;
        if(view==0){
            var tools=head.At(Stack(true),1);
            tools.VerticalAlignment=VerticalAlignment.Center;
            tools.Add(Btn(L("Нова папка","New folder"),()=>Run(Mkdir),"\uE8F4","line").Pad(0,0,8));
            tools.Add(Btn(L("Відкрити","Open"),()=>Run(OpenFile),"\uE8A7","line").Pad(0,0,8));
            tools.Add(Btn(L("Зберегти на ПК","Download"),()=>Run(Download),"\uE896","main"));
        }else head.At(Btn(L("Копія каталогу","Back up catalog"),()=>Run(Backup),"\uE74E","line"),1);
        var status=area.At(Stack().Pad(0,12,0),0,2);
        var lower=GridOf("a,*,a");
        lower.At(Mark("\uE895",Blue,Light,34).Pad(0,0,12));
        var st=lower.At(Stack(),1);st.VerticalAlignment=VerticalAlignment.Center;
        transfer=st.Add(Txt("",13,Ink,true));
        progress=st.Add(new ProgressBar{Height=4,BorderThickness=new(0),Foreground=B(Blue),Background=B("#E2EBF9"),Maximum=100}.Pad(0,7));
        continueBtn=lower.At(Btn(L("Продовжити","Resume"),()=>Run(Resume),"\uE768","soft",34).Pad(10),2);
        status.Add(Box(lower,White,13,12,Line));
        status.Add(notice.Pad(2,6,2));
        if(view==2){
            stats.Text=catalog;
            var scroll=area.At(new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto},0,1);
            var p=Stack();scroll.Content=p;
            void Row(string label,string descr,string icon,string action,Action fn){
                var r=GridOf("a,*,a");
                r.At(Mark(icon).Pad(0,0,14));var text=r.At(Stack().Pad(0,0,12),1);
                text.Add(Txt(label,15,Ink,true));text.Add(Txt(descr,13,Gray,false,true).Pad(0,4));
                r.At(Btn(action,fn,"","line",36),2);p.Add(Box(r,White,14,16,Line).Pad(0,0,0,10));
            }
            Row(L("Автооновлення","Automatic updates"),autoUpdates?
                L("GitHub перевіряється під час запуску й кожні 6 годин. Встановлення після виходу.","Check GitHub at startup and every 6 hours. Install on exit."):
                L("Для ручної перевірки натисни «Оновлення» вгорі.","Click Updates in the title bar to check manually."),
                "\uE895",autoUpdates?L("Вимкнути","Turn off"):L("Увімкнути","Turn on"),ToggleUpdates);
            Row(L("Пароль каталогу","Catalog password"),L("Зміни пароль без повторного завантаження файлів.","Change the password without uploading files again."),"\uE72E",L("Змінити","Change"),()=>Run(ChangePassword));
            Row(L("Відновлення доступу","Password recovery"),vault.CanRecover?L("Файл .recovery створено. Код зберігай окремо.","Recovery file created. Keep the code separately."):L("Створи код зараз, щоб скинути забутий пароль.","Create a code now to reset a forgotten password."),"\uE8D7",L("Створити код","Create code"),()=>Run(RecoveryCode));
            Row(L("Великі файли","Large files"),cloud.Large?L("Підключено. Документи до 2 ГБ кожен.","Connected. Up to 2 GB per document."):L("Збережені App ID та App Hash можна підставити з Windows.","Use App ID and App Hash from Windows."),"\uE898",L("Керувати","Manage"),()=>Run(Large));
            Row(L("Тема","Appearance"),Dark?L("Темна","Dark"):L("Світла","Light"),"\uE706",Dark?L("Світла","Light"):L("Темна","Dark"),Theme);
            Row(L("Мова інтерфейсу","Interface language"),L("Українська","English"),"\uE774",L("English","Українська"),Switch);
            Row(L("Завершити роботу","Exit application"),L("Відключити диск і вийти з програми.","Disconnect the drive and exit the app."),"\uE7E8",L("Вийти","Exit"),()=>Run(()=>SignOut(true)));
            p.Add(Txt("WinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos",12,Gray,false,true).Pad(6,8));
            p.Add(Btn("https://github.com/winfsp/winfsp",()=>Process.Start(new ProcessStartInfo("https://github.com/winfsp/winfsp"){UseShellExecute=true}),"","flat",32)).HorizontalAlignment=HorizontalAlignment.Left;
        }else{
            var center=area.At(GridOf("*","a,a,*"),0,1);
            var disk=GridOf("a,*,a");
            disk.At(Mark("\uEDA2",White,Accent,46).Pad(0,0,15));
            var text=disk.At(Stack().Pad(0,0,9),1);text.VerticalAlignment=VerticalAlignment.Center;
            driveName=text.Add(Txt("",16,Ink,true));driveHint=text.Add(Txt("",13,Gray).Pad(0,3));
            mountBtn=disk.At(Btn("",()=>Run(Toggle),"","soft"),2);
            center.At(Box(disk,"#E8F1FF",15,16,"#DCEAFF"));
            var bar=center.At(GridOf("a,*,a").Pad(0,14,0,12),0,1);
            if(view==0){
                var up=bar.At(Btn("",()=>{folder=Vault.Parent(folder);query="";Dashboard();},"\uE74A","line"));
                up.Width=42;up.IsEnabled=folder.Length>0;up.ToolTip=L("Вгору","Up");
            }
            var search=Editor(new TextBox{Text=query,FontSize=14});search.Height=34;
            var find=Field(search,"\uE721",Btn("",()=>search.Clear(),"\uE894","flat",28));
            find.Background=B(Surface);find.ToolTip=L("Пошук за назвою","Search by name");
            var hint=Txt(L("Пошук за назвою","Search by name"),13,Gray);hint.IsHitTestVisible=false;
            ((Grid)find.Child).At(hint,1);
            hint.Visibility=query==""?Visibility.Visible:Visibility.Collapsed;
            search.TextChanged+=(_,_)=>{query=search.Text;hint.Visibility=query==""?Visibility.Visible:Visibility.Collapsed;ListFiles();};
            bar.At(find.Pad(view==0?9:0,0,9),1);
            bar.At(Btn(L("Копія каталогу","Back up catalog"),()=>Run(Backup),"\uE74E","line"),2);
            var content=GridOf("*","a,*");
            var cols=content.At(GridOf("*,100,132").Pad(17,12,17,10));
            cols.At(Txt(L("Назва","Name"),12,Gray,true));
            cols.At(Txt(L("Розмір","Size"),12,Gray,true),1);
            cols.At(Txt(L("Додано","Added"),12,Gray,true),2);
            table=content.At(new ListBox{BorderThickness=new Thickness(0,1,0,0),BorderBrush=B(Line),Background=B("Transparent"),
                HorizontalContentAlignment=HorizontalAlignment.Stretch},0,1);
            ScrollViewer.SetHorizontalScrollBarVisibility(table,ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetIsVirtualizing(table,true);
            table.MouseDoubleClick+=(_,_)=>{if(table.SelectedItem!=null)Run(OpenFile);};
            table.KeyDown+=(_,e)=>{if(e.Key==Key.Enter)Run(OpenFile);};
            empty=content.At(Stack(),0,1);empty.VerticalAlignment=VerticalAlignment.Center;empty.IsHitTestVisible=false;
            center.At(Box(content,White,14,3,Line),0,2);
            ListFiles();UpdateDisk();
        }
        TickStatus();
        if(view==0&&!vault.CanRecover)Say(L("Створи код відновлення в налаштуваннях, поки пам’ятаєш пароль.","Create a recovery code in Settings while you know your password."));
    }
    static readonly ControlTemplate DarkRow=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ListBoxItem">
          <Border Name="row" CornerRadius="7" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}">
            <ContentPresenter/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="row" Property="Background" Value="#213859"/></Trigger>
            <Trigger Property="IsSelected" Value="True"><Setter TargetName="row" Property="Background" Value="#285085"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);
    void ListFiles(){
        if(view==2||table==null)return;
        string sel=(table.SelectedItem as ListBoxItem)?.Tag as string;
        displayed=vault.Data;
        while(folder!=""&&!displayed.items.ContainsKey(folder))folder=Vault.Parent(folder);
        var items=displayed.items.Where(x=>(view==1?x.Value.pending!=null:Vault.Parent(x.Key)==folder)&&Path.GetFileName(x.Key).Contains(query,StringComparison.OrdinalIgnoreCase)).OrderByDescending(x=>x.Value.dir).ThenBy(x=>x.Key,StringComparer.CurrentCultureIgnoreCase).ToArray();
        if(view==0){headline.Text=folder==""?L("Мій диск","My drive"):Path.GetFileName(folder);headline.ToolTip=folder;}
        stats.Text=(view==1?L("У черзі","Queued"):L("Об’єктів","Items"))+"   "+items.Length+"    ·    "+Size(items.Sum(p=>p.Value.size));
        table.Items.Clear();empty.Children.Clear();empty.Visibility=items.Length==0?Visibility.Visible:Visibility.Collapsed;
        if(items.Length==0){
            empty.Add(Mark(query!=""?"\uE721":view==1?"\uE73E":"\uE8E5",Blue,Light,48)).HorizontalAlignment=HorizontalAlignment.Center;
            void Center(string t,int s,string color,bool bold){var x=empty.Add(Txt(t,s,color,bold,true).Pad(12,8,12));x.TextAlignment=TextAlignment.Center;}
            Center(query!=""?L("Нічого не знайдено","No matches"):view==1?L("Черга порожня","Queue empty"):L("Тут будуть твої файли","Your files will appear here"),16,Ink,true);
            Center(query!=""?L("Зміни запит.","Try another search."):view==1?L("Нові передачі з’являться тут.","New uploads will appear here."):L("Додай файли або підключи диск у Провіднику.","Upload files or mount the drive in File Explorer."),13,Gray,false);
        }
        foreach(var (path,f) in items){
            var row=GridOf("*,100,132");row.Height=51;
            var label=row.At(GridOf("a,*"));
            var (glyph,color,background)=f.dir?("\uE8B7","#B87A10","#FFF2D8"):Path.GetExtension(path).ToLowerInvariant() switch{
                ".mov" or ".mkv" or ".webm" or ".mp4"=>("\uE714","#7244CF","#F0E9FF"),
                ".jpg" or ".png" or ".webp" or ".jpeg"=>("\uE91B",Green,"#E1F7EF"),
                ".pdf"=>("\uEA90","#CB4256","#FDE7EC"),
                ".mp3" or ".wav"=>("\uE8D6","#AD418C","#FFECF9"),
                _=>("\uE8A5",Blue,Light)};
            label.At(Mark(glyph,color,background,32).Pad(0,0,11));
            var name=label.At(Txt((f.pending!=null?"↑  ":"")+Path.GetFileName(path),14,f.pending!=null?Amber:Ink,true).Pad(0,0,12),1);
            name.ToolTip=path;
            row.At(Txt(f.dir?L("Папка","Folder"):Size(f.size),13,Gray),1);
            row.At(Txt(DateTimeOffset.FromUnixTimeSeconds(f.time).LocalDateTime.ToString("dd.MM.yy   HH:mm"),13,Gray),2);
            var item=new ListBoxItem{Tag=path,Content=row,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new(14,0,9,0)};
            if(Dark){
                item.Template=DarkRow;
                item.Background=B("Transparent");
            }
            table.Items.Add(item);if(sel==path)table.SelectedItem=item;
        }
    }
    void UpdateDisk(){
        if(view==2||vault==null)return;
        bool connected=drive?.Letter!=null;
        driveName.Text=connected?Brand+"  ("+drive.Letter+")":L("Диск у Провіднику","Drive in File Explorer");
        driveHint.Text=connected?L("Підключено   ·   1 ПБ віртуально","Mounted   ·   1 PB virtual"):L("Відключено   ·   1 ПБ віртуально","Disconnected   ·   1 PB virtual");
        mountBtn.Content=Txt(connected?L("Відключити","Disconnect"):L("Підключити","Mount drive"),14,Blue,true);
        driveState=drive?.Letter;
    }
    void TickStatus(){
        if(vault==null)return;
        if(displayed!=vault.Data&&view!=2)ListFiles();
        if(driveState!=drive?.Letter&&view!=2)UpdateDisk();
        var failure=vault.Failure;
        int count=vault.Pending;bool paused=count!=0&&(failure!=""||!vault.Sending);
        continueBtn.Visibility=paused?Visibility.Visible:Visibility.Collapsed;
        string text=failure!=""?failure:vault.Writing?
            L($"Копіювання   {Size(vault.Copied)}   ·   Передано   {Size(vault.Sent)}",$"Copying   {Size(vault.Copied)}   ·   Sent   {Size(vault.Sent)}"):
            vault.Sending?L("Надсилаю","Uploading")+$"   {vault.Percent}%   ·   {vault.Status}":
            paused?L($"У черзі {count}. Підтвердь надсилання.",$"{count} queued. Confirm to upload."):
            L("Черга порожня","Queue empty")+"    ·    "+(cloud.Large?L("Великі файли підключено","Large files connected"):L("Для файлів понад 16 МіБ підключи «Великі файли»","Connect Large files for files over 16 MiB"));
        transfer.Text=text;transfer.ToolTip=text;transfer.Foreground=B(paused?Amber:Ink);
        progress.Visibility=vault.Writing||vault.Sending?Visibility.Visible:Visibility.Collapsed;
        long expected=Interlocked.Read(ref vault.Expected);
        progress.IsIndeterminate=vault.Writing?expected<=0:vault.Sending&&vault.Percent==0;
        progress.Value=vault.Writing&&expected>0?Math.Min(99,100d*vault.Sent/expected):vault.Percent;
    }
    void Tick(){
        if(opening||vault==null)return;
        TickStatus();
        if(busy||drive==null)return;
        if(drive.ErrorText!=""){Say(drive.ErrorText,true);drive.ErrorText="";}
        if(!drive.Lost){missing=default;return;}
        if(missing==default)missing=DateTime.UtcNow;
        if((DateTime.UtcNow-missing).TotalSeconds<4||vault.Writing)return;
        missing=default;
        Run(async()=>{
            var old=drive.Letter;await drive.Stop();drive=null;
            if((DateTime.UtcNow-lastRestart).TotalSeconds<30)throw new Notice(L("Підключи диск знову.","Mount the drive again."));
            lastRestart=DateTime.UtcNow;
            var m=new Mount(vault);await m.Start(old);drive=m;Say(L("Диск відновлено. Перевір незавершені копії.","Drive restored. Check interrupted copies."));
        });
    }
}
