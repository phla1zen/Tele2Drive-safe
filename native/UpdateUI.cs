using System.Net.Http;
namespace TeleDrive;

sealed partial class MainWindow {
    readonly Updates updater=new();
    readonly DispatcherTimer updateTimer=new(){Interval=TimeSpan.FromHours(6)};
    CancellationTokenSource checking;
    UpdatePackage pendingUpdate;
    Button updateButton;
    bool autoUpdates=Pref.Get("updates.txt")!="off",applyExplicitly;
    int downloadPercent=-1;
    void StartUpdates(){
#if !DEBUG
        Loaded+=(_,_)=>{
            updateTimer.Tick+=(_,_)=>{if(autoUpdates)CheckUpdates(false);};
            updateTimer.Start();
            if(autoUpdates)CheckUpdates(false);
        };
#endif
        Closed+=(_,_)=>{
            updateTimer.Stop();checking?.Cancel();
            if(!exit||vault!=null||pendingUpdate==null||!(applyExplicitly||autoUpdates))return;
            try{Updates.Install(pendingUpdate);}
            catch{MessageBox.Show(L("Не вдалося запустити перевірене оновлення. Перевір релізи на GitHub.","Could not run the verified update. Check GitHub Releases."),Brand);}
        };
    }
    void PaintUpdate(){
        var label=checking!=null?(downloadPercent<0?L("Перевірка…","Checking…"):$"{downloadPercent}%"):
            pendingUpdate!=null?L("Оновити до ","Update to ")+pendingUpdate.Version:L("Оновлення","Updates");
        var contents=Stack(true);
        contents.Add(Glyph("\uE895",16,Blue).Pad(0,0,8));
        contents.Add(Txt(label,13.5,Blue,true));
        updateButton.Content=contents;
        updateButton.ToolTip=pendingUpdate!=null&&autoUpdates?
            L("Встановиться після повного виходу з програми.","Installs when you exit the app."):
            L("Перевірити релізи на GitHub","Check GitHub releases");
        updateButton.IsEnabled=checking==null;
        System.Windows.Automation.AutomationProperties.SetName(updateButton,label);
    }
    void ToggleUpdates(){
        if(busy)return;
        try{Pref.Put("updates.txt",autoUpdates?"off":"on");}
        catch{Say(L("Не вдалося зберегти налаштування.","Could not save the setting."),true);return;}
        autoUpdates=!autoUpdates;
        if(!autoUpdates){checking?.Cancel();pendingUpdate=null;}
        Dashboard();
        if(autoUpdates)CheckUpdates(false);
    }
    void UpdateClick(){
        if(busy||checking!=null)return;
        if(pendingUpdate==null){CheckUpdates(true);return;}
        if(!Confirm(L($"Вийти з програми та встановити версію {pendingUpdate.Version}? Після оновлення відкрий програму знову.",
            $"Exit and install version {pendingUpdate.Version}? Open the app again after the update.")))return;
        Run(async()=>{
            applyExplicitly=true;
            try{
                if(vault==null){exit=true;Close();}
                else await SignOut(true);
            }finally{if(!exit)applyExplicitly=false;}
        });
    }
    async void CheckUpdates(bool manual){
        if(checking!=null||exit)return;
        var request=new CancellationTokenSource(TimeSpan.FromMinutes(20));
        checking=request;downloadPercent=-1;
        PaintUpdate();
        try{
            var progress=new Progress<int>(n=>{if(checking==request){downloadPercent=n;PaintUpdate();}});
            var result=await Task.Run(async()=>{
                updater.Cleanup();
                return await updater.Check(((IProgress<int>)progress).Report,request.Token);
            });
            if(exit||request.IsCancellationRequested)return;
            if(result!=null&&!Updates.Installed()){
                if(manual&&Confirm(L("Для оновлень потрібна встановлена копія. Відкрити релізи GitHub?","Updates need an installed copy. Open GitHub Releases?")))
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Updates.Releases){UseShellExecute=true});
                return;
            }
            pendingUpdate=result;
            if(result!=null){
                var message=autoUpdates?L("Версію завантажено. Вона встановиться після виходу через меню трея або налаштування.","Downloaded. The update installs when you exit from the tray or Settings."):
                    L("Оновлення готове. Натисни «Оновити» у верхньому рядку.","Update ready. Click Update in the title bar.");
                if(!busy)Say(message);
                if(!IsVisible)tray?.ShowBalloonTip(4000,Brand,message,System.Windows.Forms.ToolTipIcon.Info);
            }else if(manual)Info(L("Встановлено актуальну версію ","You have the latest version ")+Updates.Current+".");
        }catch(Exception e){
            if(exit||!manual&&request.IsCancellationRequested)return;
            if(e is not (OperationCanceledException or HttpRequestException))pendingUpdate=null;
            if(manual)Info(e is OperationCanceledException or HttpRequestException?
                L("Не вдалося завершити перевірку. Перевір з’єднання з GitHub.","Could not finish checking. Check your GitHub connection."):
                L("Не вдалося перевірити файли або підпис релізу. Оновлення не встановлено.","Could not verify the release files or signature. Update skipped."));
        }finally{checking=null;request.Dispose();if(!exit)PaintUpdate();}
    }
}
