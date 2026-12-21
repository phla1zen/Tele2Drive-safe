using Microsoft.Win32;
namespace TeleDrive;
sealed partial class MainWindow {
    PasswordBox tokenBox;
    bool alwaysToken;
    string pendingToken;
    bool HasPath=>!string.IsNullOrEmpty(catalog)&&File.Exists(catalog);
    string TgdFilter=L("Каталог tele2drive-safe","tele2drive-safe catalog")+" (*.tgd)|*.tgd";
    string TokenValue=>tokenBox==null?token:tokenBox.Password.Trim();
    static PasswordBox Pass()=>Editor(new PasswordBox{MaxLength=1024,PasswordChar='●'});
    void ResetStage(){
        Header();stage.Children.Clear();
        if(notice.Parent is Panel old)old.Children.Remove(notice);
        Say("");notice.MaxHeight=58;
    }
    void Login(){
        pendingToken=tokenBox?.Password??pendingToken;
        ResetStage();opening=true;
        var split=stage.Add(GridOf("43*,57*"));
        var hero=split.At(GridOf("*","a,*,a"));
        hero.Background=Gradient("#102953","#0B1938",65);
        hero.At(Logo(true).Pad(36,30));
        var heroCenter=hero.At(Stack().Pad(26,0,26),0,1);
        heroCenter.VerticalAlignment=VerticalAlignment.Center;
        heroCenter.Add(Art()).MaxHeight=Math.Clamp(Height*.38,190,300);
        var cap=heroCenter.Add(Txt(L("Твій диск у Telegram","Your Telegram drive"),27,White,true,true).Pad(0,12,0,9));
        cap.TextAlignment=TextAlignment.Center;
        var sub=heroCenter.Add(Txt(L("Копіюй файли в Провіднику й отримуй їх у приватному чаті з ботом.","Copy files in Explorer and find them in your private bot chat."),15,"#BED3F6",false,true));
        sub.TextAlignment=TextAlignment.Center;sub.MaxWidth=328;
        var bottom=hero.At(Stack(true).Pad(35,0,20,28),0,2);
        bottom.Add(Glyph("\uE72E",15,"#8DBBF8"));
        bottom.Add(Txt(L("Пароль не зберігається","Your password is never saved"),13,"#BAD0F4").Pad(9));
        var right=split.At(GridOf("*","*,a"),1);right.Background=B(Surface);
        var sv=right.At(new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalContentAlignment=VerticalAlignment.Center});
        var p=Stack().Pad(36,18,36,8);p.MaxWidth=430;p.VerticalAlignment=VerticalAlignment.Center;sv.Content=p;
        bool known=HasPath,needBot=alwaysToken||string.IsNullOrWhiteSpace(token);
        p.Add(Mark(known?"\uE72E":"\uE8F1",Blue,Light,50));
        p.Add(Txt(known?L("З поверненням","Welcome back"):L("Підключи свій диск","Connect your drive"),30,Ink,true,true).Pad(0,14,0,6));
        p.Add(Txt(known?L("Введи пароль, щоб відкрити каталог.","Enter your password to open the catalog."):
            L("Вибери каталог .tgd один раз. Надалі знадобиться лише пароль.","Choose your .tgd catalog once. Next time, just enter your password."),15,Gray,false,true).Pad(0,0,0,20));
        if(known){
            var card=GridOf("a,*,a");card.At(Mark("\uE8B7",Blue,Light,38));
            var details=card.At(Stack().Pad(11,0,5),1);
            details.Add(Txt(Path.GetFileName(catalog),14,Ink,true));
            details.Add(Txt(Path.GetDirectoryName(catalog),12,Gray).Pad(0,3));
            card.At(Btn(L("Змінити","Change"),PickCatalog,"","flat",34),2);
            p.Add(Box(card,Bg,12,11,Line).Pad(0,0,0,15)).ToolTip=catalog;
        }
        tokenBox=null;
        if(needBot){
            p.Add(Txt(L("Токен бота від @BotFather","Bot token from @BotFather"),13,Ink,true).Pad(0,0,0,6));
            var box=tokenBox=Pass();box.Password=pendingToken??token;
            p.Add(Field(box,"\uE8D7",Btn(L("Вставити","Paste"),()=>{try{box.Password=Clipboard.GetText().Trim();}catch{}},"","flat",32)).Pad(0,0,0,12));
            if(!known)p.Add(Txt(L("Новий бот? Надішли /newbot у @BotFather в Telegram.","Need a bot? Send /newbot to @BotFather in Telegram."),12,Gray,false,true).Pad(0,0,0,12));
        }
        if(known){
            p.Add(Txt(L("Пароль каталогу","Catalog password"),13,Ink,true).Pad(0,0,0,6));
            var pw=Pass();
            p.Add(Field(pw,"\uE72E"));
            void Open(){
                var t=TokenValue;var pwd=pw.Password;
                if(pwd.Length==0){Say(L("Введи пароль.","Enter your password."),true);return;}
                pw.Clear();Run(()=>Unlock(t,pwd),L("Відкриваю каталог…","Opening catalog…"));
            }
            var button=p.Add(Btn(L("Відкрити диск","Unlock drive"),Open,"\uE785","main",46).Pad(0,17,0,5));
            button.IsDefault=true;
            p.Add(Btn(L("Забули пароль?","Forgot password?"),()=>Run(Recover),"","flat",32));
            Dispatcher.BeginInvoke(()=>{if(needBot)tokenBox?.Focus();else pw.Focus();},DispatcherPriority.Input);
        }else{
            p.Add(Btn(L("Вибрати каталог .tgd","Choose .tgd catalog"),PickCatalog,"\uE8E5","main",46));
            if(!string.IsNullOrEmpty(catalog))Say(L("Останній каталог недоступний. Вибери його знову.","Last catalog unavailable. Locate it again."),true);
        }
        var options=p.Add(GridOf("*,a").Pad(0,6));
        options.At(Btn(L("Створити каталог","New catalog"),()=>Run(Create),"\uE710","line"));
        options.At(Btn(L("Зібрати частини","Join parts"),()=>Run(Join),"\uE8C8","flat").Pad(5),1);
        p.Add(notice.Pad(0,10));
        var foot=right.At(Stack(true).Pad(14,5,14,13),0,1);
        foot.HorizontalAlignment=HorizontalAlignment.Center;
        if(token!="")foot.Add(Btn(L("Інший бот","Switch bot"),()=>{alwaysToken=true;tokenBox=null;pendingToken="";Login();},"","flat",32));
        if(token!="")foot.Add(Btn(L("Забути токен","Forget token"),()=>{
            if(!Confirm(L("Видалити токен з Windows?","Remove token from Windows?")))return;
            Pref.Save(Pref.Token,"");token="";tokenBox=null;pendingToken=null;Login();
        },"","flat",32));
        if(catalog!="")foot.Add(Btn(L("Забути шлях","Forget path"),()=>{
            Pref.Put("last-catalog.txt","");catalog="";Login();
        },"","flat",32));
    }
    void PickCatalog(){
        var picker=new OpenFileDialog{Filter=TgdFilter,CheckFileExists=true};
        if(picker.ShowDialog(this)==true){catalog=picker.FileName;Login();}
    }
    sealed class Form {
        public Window Win;
        public StackPanel Body;
        TextBlock feedback;
        public Form(MainWindow owner,string heading,string note,string icon="\uE72E"){
            Win=new Window{Title=Brand,Owner=owner,Width=474,MaxHeight=SystemParameters.WorkArea.Height-28,SizeToContent=SizeToContent.Height,
                Background=B(Surface),WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
                FontFamily=owner.FontFamily};
            Body=Stack().Pad(28,22,28,23);
            Win.Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=Body};
            Body.Add(Mark(icon));
            Body.Add(Txt(heading,23,Ink,true,true).Pad(0,11,0,6));
            Body.Add(Txt(note,14,Gray,false,true).Pad(0,0,0,6));
        }
        public PasswordBox Secret(string name,string initial=""){
            Body.Add(Txt(name,13,Ink,true).Pad(0,10,0,5));
            var e=Pass();e.Password=initial;
            Body.Add(Field(e,"\uE72E"));return e;
        }
        public TextBox Text(string name,string initial=""){
            Body.Add(Txt(name,13,Ink,true).Pad(0,10,0,5));
            var e=Editor(new TextBox{Text=initial,MaxLength=256});Body.Add(Field(e));return e;
        }
        public void Code(string text){
            var e=Editor(new TextBox{IsReadOnly=true,Text=text,FontFamily=new("Consolas"),TextWrapping=TextWrapping.Wrap,Height=double.NaN,MinHeight=40});
            Body.Add(Field(e,"",Btn("",()=>Clipboard.SetText(text),"\uE8C8","soft",32)).Pad(0,8,0,6));
        }
        public bool Show(string ok,Func<string> validate=null,string cancel=null){
            feedback=Body.Add(Txt("",13,Amber,false,true).Pad(0,7,0,5));
            var row=Body.Add(GridOf("a,*"));
            if(cancel!="")row.At(Btn(cancel??L("Скасувати","Cancel"),()=>Win.DialogResult=false,"","line").Pad(0,0,10)).IsCancel=true;
            row.At(Btn(ok,()=>{
                var error=validate?.Invoke();if(!string.IsNullOrEmpty(error)){feedback.Text=error;return;}
                Win.DialogResult=true;
            },"","main"),1).IsDefault=true;
            var old=Mouse.OverrideCursor;Mouse.OverrideCursor=null;
            try{return Win.ShowDialog()==true;}finally{Mouse.OverrideCursor=old;}
        }
    }
    static string Weak=>L("Мінімум 4 символи. Короткий пароль легко вгадати. Краще використати 12 або більше.","At least 4 characters. Short passwords are easy to guess. Prefer 12 or more.");
    static string Match(PasswordBox a,PasswordBox b){
        if(a.Password!=b.Password)return L("Паролі не збігаються.","Passwords do not match.");
        try{Store.Validate(a.Password);return "";}catch(Notice n){return n.Message;}
    }
    async Task Create(){
        Say("");
        var t=TokenValue;
        using var bot=new Telegram(t);
        await bot.Verify();
        var code="disk-"+Store.Hex(Store.Random(8));
        var f=new Form(this,L("Підтвердь свій чат","Verify your chat"),
            L($"Запусти @{bot.Name} у Telegram і надішли цей код боту окремим повідомленням. Нікому не надсилай токен або пароль.",
            $"Start @{bot.Name} in Telegram and send this code as a separate message. Never share the token or password."),"\uE715");
        f.Code(code);
        if(!f.Show(L("Перевірити код","Verify code")))return;
        var chat=await bot.Pair(code);
        var picker=new SaveFileDialog{Filter=TgdFilter,FileName=Brand+".tgd",DefaultExt="tgd",OverwritePrompt=true};
        if(picker.ShowDialog(this)!=true)return;
        if(File.Exists(picker.FileName))throw new Notice(L("Вибери нову назву. Каталоги не перезаписуються.","Choose a new name. Catalogs are never overwritten."));
        var pw=new Form(this,L("Створи пароль","Create a password"),Weak);
        var a=pw.Secret(L("Пароль","Password"));var b=pw.Secret(L("Повтори пароль","Repeat password"));
        if(!pw.Show(L("Створити каталог","Create catalog"),()=>Match(a,b)))return;
        var path=picker.FileName;var secret=a.Password;
        using(var created=await Task.Run(()=>new Vault(path,bot,secret,chat))){}
        catalog=path;
        await Unlock(t,secret);
    }
    async Task Unlock(string t,string password){
        var bot=new Telegram(t);Vault v=null;
        try{
            await bot.Verify();
            v=await Task.Run(()=>new Vault(catalog,bot,password));
        }catch{bot.Dispose();throw;}
        token=t;tokenBox?.Clear();tokenBox=null;pendingToken=null;alwaysToken=false;
        cloud=bot;vault=v;folder=query="";view=0;
        string problem=null;
        try{Pref.Put("last-catalog.txt",catalog);Pref.Save(Pref.Token,t);}
        catch{problem=L("Windows не зберегла шлях або токен.","Windows could not remember the path or token.");}
        try{
            var api=Pref.Secret(Pref.Api);
            if(api!=""){
                Say(L("Відновлюю підключення великих файлів…","Reconnecting Large files…"));
                await Task.Run(()=>bot.Connect(api));
            }
        }catch{problem=L("Не вдалося відновити підключення. Повтори у «Великі файли».","Reconnect failed. Retry in Large files.");}
        Dashboard();
        if(problem!=null)Say(problem,true);
    }
    async Task Recover(){
        Say("");
        if(!File.Exists(catalog+".recovery")){
            Info(L("Для цього каталогу немає файла .recovery. Якщо маєш резервну копію, поверни цей файл поруч із .tgd. Без раніше створеного коду й файла відновлення скинути забутий пароль неможливо.",
            "No .recovery file found. Restore it next to the .tgd from backup. Reset requires a previously created code and recovery file."));return;
        }
        var f=new Form(this,L("Скинути пароль","Reset password"),L("Введи код відновлення для цього каталогу. Після скидання створи новий код. ","Enter your recovery code. Generate a new code after resetting. ")+Weak);
        var code=f.Secret(L("Код відновлення","Recovery code"));var a=f.Secret(L("Новий пароль","New password"));var b=f.Secret(L("Повтори пароль","Repeat password"));
        if(!f.Show(L("Скинути пароль","Reset password"),()=>Match(a,b)))return;
        var t=TokenValue;var value=code.Password;var pwd=a.Password;
        using var bot=new Telegram(t);await bot.Verify();
        await Task.Run(()=>{using var temp=new Vault(catalog,bot,value,null,true);temp.Change(null,pwd,true);});
        await Unlock(t,pwd);
        Say(L("Пароль скинуто. Створи новий код у налаштуваннях.","Password reset. Create a new recovery code in Settings."));
    }
    async Task ChangePassword(){
        Say("");
        var f=new Form(this,L("Змінити пароль","Change password"),Weak+L(" Попередній код відновлення втратить чинність."," The previous recovery code will expire."));
        var current=f.Secret(L("Чинний пароль","Current password"));
        var a=f.Secret(L("Новий пароль","New password"));var b=f.Secret(L("Повтори пароль","Repeat password"));
        if(!f.Show(L("Зберегти пароль","Save password"),()=>Match(a,b)))return;
        var prev=current.Password;var next=a.Password;
        await Task.Run(()=>vault.Change(prev,next));Dashboard();
        Say(L("Пароль змінено. Створи новий код і резервну копію.","Password changed. Create a new code and backup."));
    }
    async Task RecoveryCode(){
        Say("");
        var f=new Form(this,L("Код відновлення","Recovery code"),L("Для скидання пароля потрібні код і файл .recovery поряд із .tgd. Новий код замінить попередній. Зберігай код окремо.","Reset requires this code and the .recovery file beside the .tgd. Generating a new code replaces the previous one. Store the code separately."));
        var pw=f.Secret(L("Чинний пароль","Current password"));
        if(!f.Show(L("Створити код","Generate code")))return;
        var password=pw.Password;
        var code=await Task.Run(()=>vault.NewRecovery(password));
        var show=new Form(this,L("Збережи цей код","Save this code"),L("Код показується один раз. Збережи його в менеджері паролів і зроби резервну копію каталогу разом із файлом .recovery.","This code is shown once. Keep it in a password manager and back up both the catalog and its .recovery file."));
        show.Code(code);
        show.Show(L("Готово","Done"),null,"");Dashboard();
    }
}
