global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Input;
global using System.Windows.Threading;
global using static TeleDrive.UI;
using System.Windows.Shell;
using System.Windows.Markup;
using Ellipse=System.Windows.Shapes.Ellipse;
using Forms=System.Windows.Forms;
namespace TeleDrive;

class Program {
    [STAThread] public static int Main(string[] args){
        System.Runtime.Loader.AssemblyLoadContext.Default.Resolving+=(context,name)=>{
            if(name.Name!="winfsp-msil")return null;
            var dir=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\WinFsp","InstallDir",null) as string
                ??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"WinFsp");
            return context.LoadFromAssemblyPath(Path.Combine(dir,"bin","winfsp-msil.dll"));
        };
        WTelegram.Helpers.Log=(_,_)=>{};
#if DEBUG
        if(args.Contains("--update-test")||args.Contains("--release-probe")||args.Contains("--test")||args.Contains("--preview")||args.Contains("--video-test")){
            var temp=Path.Combine(Path.GetTempPath(),"tele2drive-demo-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);Environment.CurrentDirectory=temp;
        }
        if(args.Contains("--update-test")||args.Contains("--release-probe"))return UpdateTests.Run(args.Contains("--release-probe")).GetAwaiter().GetResult();
        if(args.Contains("--test"))return Check.Test().GetAwaiter().GetResult();
        Pref.Root=Path.Combine(Environment.CurrentDirectory,"test-preferences");
        Pref.Test=true;
#endif
        var app=new Application();
        app.DispatcherUnhandledException+=(s,e)=>{
#if DEBUG
            File.WriteAllText("crash.log",e.Exception.ToString());Environment.Exit(1);
#endif
            e.Handled=true;MessageBox.Show(Error(e.Exception),Brand);
        };
        English=Pref.Get("language.txt")=="en";
        Dark=Pref.Get("theme.txt")=="dark";
#if DEBUG
        if(args.Contains("--video-test")){
            app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            app.Startup+=async(_,_)=>app.Shutdown(await Check.Video());
            return app.Run();
        }
#endif
#if !DEBUG
        using var running=new Mutex(false,"Tele2DriveSafeRunningF05746D6");
#endif
        var w=new MainWindow();
#if DEBUG
        if(args.Contains("--preview"))w.Loaded+=async(_,_)=>await w.Preview();
#endif
        return app.Run(w);
    }
}
static class UI {
    public const string Ink="#172744",Gray="#5E708D",Blue="#2563EB",Light="#EFF5FF",Bg="#F5F8FD",Line="#E2E9F4",White="#FFFFFF",Navy="#102448",Green="#008665",Amber="#AC560D";
    public static bool Dark;
    public static string Surface=>Dark?"#192841":White;
    public static string Accent=>Dark?"#2363D9":Blue;
    public static SolidColorBrush B(string s){
        if(Dark)s=s switch{
            Ink=>"#F1F5FF",Gray=>"#AABDD8",Blue=>"#89B9FF",Bg=>"#0D182B",Light=>"#213B60",Line=>"#304560",
            Amber=>"#F8BB75",Green=>"#46DAC1","#E8F1FF"=>"#172F51","#DCEAFF"=>"#2A4770","#CCD7E8"=>"#2F4665",
            "#E2EBF9"=>"#334866","#FFF0F0"=>"#4C2831","#B43842"=>"#FF9DAB",
            "#B87A10"=>"#FFD17A","#FFF2D8"=>"#483924","#7244CF"=>"#BFA2FF","#F0E9FF"=>"#352D59",
            "#E1F7EF"=>"#153E40","#CB4256"=>"#FF91A0","#FDE7EC"=>"#502A3C","#AD418C"=>"#F0A1D7","#FFECF9"=>"#472B4C",
            "#132A50"=>"#10213C","#0B1935"=>"#081225",_=>s
        };
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));b.Freeze();return b;
    }
    public static LinearGradientBrush Gradient(string a,string b,double angle=45)=>new(B(a).Color,B(b).Color,angle);
    public static T Add<T>(this Panel p,T child)where T:UIElement {p.Children.Add(child);return child;}
    public static T Pad<T>(this T e,double l=0,double t=0,double r=0,double b=0)where T:FrameworkElement{e.Margin=new(l,t,r,b);return e;}
    public static StackPanel Stack(bool row=false)=>new(){Orientation=row?Orientation.Horizontal:Orientation.Vertical};
    public static Grid GridOf(string columns="*",string rows="*"){
        var g=new Grid();
        GridLength Parse(string v)=>v=="a"?GridLength.Auto:v.EndsWith("*")?new GridLength(v=="*"?1:double.Parse(v[..^1]),GridUnitType.Star):new GridLength(int.Parse(v));
        foreach(var s in columns.Split(','))g.ColumnDefinitions.Add(new(){Width=Parse(s)});
        foreach(var s in rows.Split(','))g.RowDefinitions.Add(new(){Height=Parse(s)});
        return g;
    }
    public static T At<T>(this Grid g,T e,int col=0,int row=0)where T:UIElement {Grid.SetColumn(e,col);Grid.SetRow(e,row);return g.Add(e);}
    public static TextBlock Txt(string s,double size=14,string color=Ink,bool bold=false,bool wrap=false)=>
        new(){Text=s,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
              TextTrimming=wrap?TextTrimming.None:TextTrimming.CharacterEllipsis,TextWrapping=wrap?TextWrapping.Wrap:TextWrapping.NoWrap,VerticalAlignment=VerticalAlignment.Center};
    public static TextBlock Glyph(string symbol,double size=17,string color=Blue){
        var e=Txt(symbol,size,color);e.FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets");return e;
    }
    public static Border Box(UIElement child,string fill=White,double radius=14,double padding=0,string border=null){
        return new(){Child=child,Background=B(fill==White?Surface:fill),CornerRadius=new(radius),Padding=new(padding),
                     BorderThickness=new(border==null?0:1),BorderBrush=border==null?null:B(border)};
    }
    public static Border Rule()=>new(){Height=1,Background=B(Line)};
    static readonly ControlTemplate ButtonSkin=(ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
          <Border Name="frame" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="9">
            <Grid>
              <Border Name="tint" CornerRadius="8"/>
              <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center" Margin="{TemplateBinding Padding}"/>
            </Grid>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="tint" Property="Background" Value="#1C689DF7"/></Trigger>
            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="frame" Property="BorderBrush" Value="#659DFF"/></Trigger>
            <Trigger Property="IsPressed" Value="True"><Setter TargetName="tint" Property="Background" Value="#2B112E62"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter TargetName="frame" Property="Opacity" Value=".55"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);
    public static Button Btn(string title,Action action,string icon="",string style="soft",double h=40){
        string bg=style switch{"main"=>Accent,"flat" or "nav"=>"Transparent","line"=>Surface,"active"=>"#243F70","danger"=>"#FFF0F0",_=>Light};
        string fg=style switch{"main" or "active"=>White,"nav"=>"#D2E2FF","line"=>Ink,"danger"=>"#B43842",_=>Blue};
        var p=Stack(true);
        if(icon!="")p.Add(Glyph(icon,16,fg).Pad(0,0,title==""?0:9));
        if(title!="")p.Add(Txt(title,13.5,fg,true));
        var b=new Button{Content=p,Height=h,Cursor=Cursors.Hand,Background=B(bg),Template=ButtonSkin,Padding=new Thickness(title==""?6:13,0, title==""?6:13,0),
             BorderBrush=B(style=="line"?Line:"Transparent"),BorderThickness=new Thickness(1),HorizontalContentAlignment=style is "nav" or "active"?HorizontalAlignment.Left:HorizontalAlignment.Center};
        b.Click+=(_,_)=>action();
        System.Windows.Automation.AutomationProperties.SetName(b,title);
        return b;
    }
    public static T Editor<T>(T e)where T:Control{
        e.FontSize=15;e.Background=B("Transparent");e.BorderThickness=new(0);e.VerticalContentAlignment=VerticalAlignment.Center;e.Height=40;
        e.Foreground=B(Ink);
        if(e is PasswordBox pass)pass.CaretBrush=B(Ink);
        if(e is TextBox text)text.CaretBrush=B(Ink);
        return e;
    }
    public static Border Field(Control e,string symbol="",Button end=null){
        var g=GridOf("a,*,a");
        if(symbol!="")g.At(Glyph(symbol,16,Gray).Pad(0,0,10));
        g.At(e,1);
        if(end!=null)g.At(end,2);
        var box=Box(g,Bg,10,0,Line);box.Padding=new(13,2,7,2);
        e.GotKeyboardFocus+=(_,_)=>box.BorderBrush=B(Blue);
        e.LostKeyboardFocus+=(_,_)=>box.BorderBrush=B(Line);
        return box;
    }
    public static Border Mark(string glyph,string color=Blue,string fill=Light,int side=38){
        var icon=Glyph(glyph,side*.51,color);icon.HorizontalAlignment=HorizontalAlignment.Center;
        var m=Box(icon,fill,side*.29);m.Width=m.Height=side;return m;
    }
    public static StackPanel Logo(bool dark){
        var p=Stack(true);var x=p.Add(Mark("\uE753",White,Blue,36));x.Background=Gradient("#4EA5FF","#2557E6");
        p.Add(Txt(Brand,17,dark?White:Ink,true).Pad(10));return p;
    }
    public static Viewbox Art(){
        var c=new Canvas{Width=360,Height=292};
        void Shape(string d,Brush b,double stroke=0){
            var path=c.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(d),StrokeLineJoin=PenLineJoin.Round,StrokeThickness=stroke});
            if(stroke>0)path.Stroke=b;else path.Fill=b;
        }
        void Circle(double x,double y,double d,string fill){
            var e=c.Add(new Ellipse{Width=d,Height=d,Fill=B(fill)});Canvas.SetLeft(e,x);Canvas.SetTop(e,y);
        }
        Circle(41,8,272,"#172E61");Circle(66,33,222,"#1A3973");
        Shape("M 18,176 C -5,94 317,52 343,108 C 373,170 89,265 23,196",B("#4275BA"),1.1);
        Circle(34,124,9,"#7FEAFF");Circle(290,185,6,"#A2C9FF");
        Shape("M51,203 L47,102 Q46,87 60,86 L125,81 Q134,80 142,90 L155,101 L282,94 Q294,93 295,106 L305,225 Q307,237 288,238 L76,252 Q60,252 58,239 Z",Gradient("#63B6FF","#2673ED"));
        Shape("M77,213 L64,78 Q63,69 72,68 L228,49 Q238,48 239,57 L255,197 Z",B("#96C5FF"));
        Shape("M94,211 L98,62 Q99,51 111,52 L249,57 L282,94 L277,205 Z",Gradient("#FFFFFF","#CCEAFF",80));
        Shape("M249,57 L248,85 Q248,94 257,94 L282,94 Z",B("#9BCAFD"));
        Shape("M119,82 L174,84 M119,95 L211,98 M119,108 L183,110",B("#8DB9F9"),4);
        Shape("M60,238 L74,142 Q76,129 89,128 L169,123 Q180,122 190,113 L198,107 L304,101 Q318,100 315,115 L297,226 Q295,240 281,241 L77,253 Q57,254 60,238",Gradient("#3CA8FF","#1A51E8",68));
        Shape("M64,235 L172,173 L295,228 Q295,240 281,241 L77,253 Q57,254 64,235",B("#1E59DE"));
        Shape("M64,240 L315,113 L297,228 Q296,241 280,241 L76,253 Q61,254 64,240",Gradient("#357DF8","#1753DF",85));
        Shape("M156,203 C120,203 120,159 150,158 C155,118 209,119 215,154 C249,154 250,201 219,201 Z",B("#F9FDFF"));
        Shape("M169,173 L186,155 L203,173 L192,173 L192,190 L180,190 L180,173 Z",B("#286EF4"));
        Shape("M247,38 L336,7 L309,72 L286,50 L278,62 L274,46 Z",B("#6DE4EA"));
        Shape("M274,46 L336,7 L286,50 L278,62 Z",B("#1BB0D1"));
        Shape("M248,38 L336,7 L274,46 Z",B("#BAFBFF"));
        foreach(var (x,y) in new[]{(53,49),(328,200),(280,261),(29,238)})
            Shape($"M{x},{y-7} l2,5 5,2 -5,2 -2,5 -2,-5 -5,-2 5,-2 Z",B("#92CCFF"));
        return new Viewbox{Child=c,MaxWidth=410,Stretch=Stretch.Uniform};
    }
}
sealed partial class MainWindow:Window{
    readonly Grid stage=GridOf();
    readonly Grid title=GridOf("*,a");
    readonly TextBlock notice=Txt("",13,Gray,false,true);
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(350)};
    Forms.NotifyIcon tray;
    bool busy,exit,opening=true;
    string catalog=Pref.Get("last-catalog.txt"),token=Pref.Secret(Pref.Token);
    Vault vault;
    ICloud cloud;
    Mount drive;
    string folder="",query="";
    public MainWindow(){
        Title=Brand;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Width=Math.Min(1120,SystemParameters.WorkArea.Width-22);Height=Math.Min(750,SystemParameters.WorkArea.Height-22);
        MinWidth=Math.Min(890,Width);MinHeight=Math.Min(610,Height);
        Background=B(Bg);FontFamily=new("Segoe UI Variable Text, Segoe UI");UseLayoutRounding=true;
        WindowStyle=WindowStyle.None;WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=42,ResizeBorderThickness=new(6),GlassFrameThickness=new(0),CornerRadius=new(12)});
        var layout=GridOf("*","44,*");
        layout.At(title);layout.At(stage,0,1);
        Content=Box(layout,Bg,0,0,"#CCD7E8");
        Closing+=(_,e)=>{if(!exit){e.Cancel=true;if(vault!=null)HideToTray();else if(!busy){exit=true;Dispatcher.BeginInvoke(Close);}}};
        Closed+=(_,_)=>{timer.Stop();tray?.Dispose();};
        timer.Tick+=(_,_)=>Tick();timer.Start();
        Login();StartUpdates();
    }
    void Header(){
        title.Children.Clear();title.Background=B(Surface);
        var line=title.At(Stack(true).Pad(18));line.Add(Glyph("\uE753",17,Blue));line.Add(Txt(Brand,13,Ink,true).Pad(8));line.Add(Txt(Updates.Current.ToString(),11,Gray).Pad(9,2));
        var box=title.At(Stack(true).Pad(0,0,6),1);box.VerticalAlignment=VerticalAlignment.Center;
        WindowChrome.SetIsHitTestVisibleInChrome(box,true);
        updateButton=box.Add(Btn("",UpdateClick,"","flat",32).Pad(0,0,8));
        updateButton.Padding=new Thickness(9,0,9,0);PaintUpdate();
        box.Add(Btn(Dark?L("Світла","Light"):L("Темна","Dark"),Theme,Dark?"\uE706":"\uE708","flat",32).Pad(0,0,7));
        box.Add(Btn(L("English","Українська"),Switch,"\uE774","flat",32).Pad(0,0,16));
        void Win(string icon,Action fn,string text){var b=box.Add(Btn("",fn,icon,"flat",32));b.Width=40;b.ToolTip=text;}
        Win("\uE921",()=>WindowState=WindowState.Minimized,L("Згорнути","Minimize"));
        Win("\uE922",()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized,L("Розгорнути","Maximize"));
        Win("\uE8BB",Close,L("Закрити","Close"));
    }
    void Theme(){
        if(busy)return;
        Dark=!Dark;
        Background=B(Bg);
        var outer=(Border)Content;outer.Background=B(Bg);outer.BorderBrush=B("#CCD7E8");
        if(vault!=null)Dashboard();else Login();
        try{Pref.Put("theme.txt",Dark?"dark":"light");}
        catch{Say(L("Не вдалося зберегти тему.","Could not save the theme."),true);}
    }
    void Switch(){
        if(busy)return;
        English=!English;try{Pref.Put("language.txt",English?"en":"uk");}catch{}
        if(vault!=null)Dashboard();else Login();
    }
    void HideToTray(){
        tray?.Dispose();
        tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath),Text=Brand,ContextMenuStrip=new()};
        void ShowApp(){Show();WindowState=WindowState.Normal;Activate();tray.Visible=false;}
        tray.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left)ShowApp();};
        tray.ContextMenuStrip.Items.Add(L("Відкрити","Open"),null,(_,_)=>ShowApp());
        tray.ContextMenuStrip.Items.Add(L("Вийти","Exit"),null,(_,_)=>{ShowApp();Run(()=>SignOut(true));});
        tray.Visible=true;Hide();
    }
    void Say(string s,bool error=false){
        notice.Text=s;notice.Foreground=B(error?Amber:Gray);
    }
    async void Run(Func<Task> action,string hint=null){
        if(busy)return;
        busy=true;stage.IsEnabled=false;Mouse.OverrideCursor=Cursors.Wait;
        Say(hint??L("Зачекай…","Please wait…"));
        try{await action();}
        catch(Exception e){Say(Error(e),true);}
        finally{busy=false;stage.IsEnabled=true;Mouse.OverrideCursor=null;}
    }
    bool Confirm(string s)=>MessageBox.Show(this,s,Brand,MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK;
    void Info(string s)=>MessageBox.Show(this,s,Brand,MessageBoxButton.OK,MessageBoxImage.Information);
}
