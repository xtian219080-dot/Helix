using System.Windows;
using Helix.Core.Link;
using Helix.Desktop.Native;
using Helix.Core.Dispatch;

namespace Helix.Desktop.Services;
public sealed partial class HelixAppController
{
    private string kind="", lastHandoff="";
    private int offerId, flowId;
    private bool queued, paused;
    private DateTime lastPause;
    private IntPtr offeredA,offeredB;
    private string? offeredFile;
    private readonly List<string> steps=new();
    private List<string>? pendingBatch;
    private void RecordPulse(string text){
        State.PulseHistory.Add($"{DateTime.Now:MM-dd HH:mm}   {text}");
        if(State.PulseHistory.Count>30)State.PulseHistory.RemoveAt(0);
        SaveState();
    }
    private void Learn(string key,bool pause=false,bool accepted=false){
        var cfg=State.Config;
        if(!cfg.LearnPulse || key.Length==0)return;
        var table=pause?cfg.PulsePauses:cfg.PulseSkips;
        table.TryGetValue(key,out int count);
        table[key]=Math.Max(0,Math.Min(99,count+(accepted?-1:1)));
        SaveState();
    }
    private void DismissOffer(){
        Learn(kind);kind="";hint="";offerId++;pendingBatch=null;
        GateWindow?.PostToWeb(new{type="pulseStop"});card?.Close();
    }
    private async void Suggest(string category,string text,bool expand){
        if(stopped || !State.Config.PulseEnabled || fullscreen || DateTime.UtcNow<nextHint ||
           _isGateExpanded || _isStreaming || queued || card!=null || BubbleWindow!=null)return;
        var cfg=State.Config;
        int count=cfg.LearnPulse && cfg.PulseSkips.TryGetValue(category,out var n)?n:0;
        bool quiet=State.Policies.Last()=="专注";
        if(quiet)expand=false;
        nextHint=DateTime.UtcNow.AddMinutes(Math.Max(quiet?20:3,count>=2?Math.Min(45,count*5):3));
        kind=category;hint=text;offeredA=prior;offeredB=recent;offeredFile=course;
        int id=++offerId;
        GateWindow?.PostToWeb(new{type="pulseOpening",text});
        await Task.Delay(1300);
        if(stopped || id!=offerId)return;
        if(State.Policies.Last()!="专注" && expand && count<2 && !fullscreen && !queued && !_isGateExpanded && !_isStreaming && card==null &&
           State.Config.PulseEnabled && (category!="分屏" || SamePair()) &&
           (!cfg.FocusProtection || Win32Interop.GetIdleMilliseconds()>=1000))ShowPulseCard();
        await Task.Delay(13700);
        if(id==offerId && card==null){kind="";hint="";}
    }
    private bool SamePair()=> (prior==offeredA && recent==offeredB)||(prior==offeredB && recent==offeredA);
    private void AcceptOffer(){
        var category=kind;
        if(category=="分屏" && !SamePair() || category=="课件" && course!=offeredFile){
            kind="";Notice("当前内容已变化，本次未执行。");return;
        }
        Learn(category,accepted:true);kind="";offerId++;
        if(category=="续接"){
            card?.Close();
            if(taskSurface!=null && State.ActiveFocusSurface?.Id==taskSurface)ShowPulseCard();
            else GateWindow?.WakeAndOpenChat();
            return;
        }
        if(category=="分屏"){SplitRecent();RecordPulse(hint);return;}
        if(category=="课件"){ArchiveCourse();RecordPulse("课件归档");return;}
        card?.Close();BroadcastState();
        GateWindow?.WakeAndOpenChat(category=="整理"?"请根据我接下来添加的课件，先整理重点，再给我一份自测清单。":category=="媒体" || category=="复述"?"请根据我接下来的复述，指出遗漏和错误。\n":"");
    }
    private void StartBatch(IEnumerable<string> requested){
        if(queued || pendingBatch!=null)return;
        var list=requested.Where(p=>State.Resources.Any(r=>r.OwnedOrAvailable && r.Path.Equals(p,StringComparison.OrdinalIgnoreCase))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if(list.Count==0){GateWindow?.PostToWeb(new{type="toast",text="没有匹配的已授权资源"});return;}
        offerId++;pendingBatch=list;kind="资源组合";steps.Clear();
        hint="准备打开 "+list.Count+" 项资源";ShowPulseCard();RefreshPulseCard();
    }
    private static string DisplayTarget(string path){
        if(Uri.TryCreate(path,UriKind.Absolute,out var u) && !string.IsNullOrEmpty(u.Host))return u.Host;
        return LinkCatalogService.CleanDisplayName(path);
    }
    private void PauseBatch(){
        paused=!paused;
        if(paused)Learn("资源组合",true);
        Notice(paused?"已暂停 · 尚未发出的请求将等待":"继续准备资源");
    }
    private void StopBatch(){
        flowId++;queued=false;paused=false;pendingBatch=null;kind="";
        Notice("已终止后续步骤，已发出的请求不会撤回。");RecordPulse("终止资源组合");
    }
    private async void RunBatch(){
        if(queued || pendingBatch==null)return;
        var list=pendingBatch;pendingBatch=null;Learn(kind,accepted:true);kind="";
        int ticket=++flowId, sent=0;
        queued=true;paused=false;
        foreach(var path in list){
            if(stopped || ticket!=flowId)return;
            var name=DisplayTarget(path);
            Notice($"准备打开 · {name}");
            await Task.Delay(State.Config.LearnPulse && State.Config.PulsePauses.TryGetValue("资源组合",out var pauses) && pauses>=2 ? 1800 : 950);
            while(paused && !stopped && ticket==flowId)await Task.Delay(150);
            if(stopped || ticket!=flowId)return;
            bool ok=State.Resources.Any(r=>r.OwnedOrAvailable && r.Path.Equals(path,StringComparison.OrdinalIgnoreCase)) && TryLaunchSilent(path);
            if(ok)sent++;
            string line=(ok?"已请求打开 · ":"打开失败 · ")+name;
            steps.Add(line);RecordPulse(line);
        }
        queued=false;Notice($"已发出 {sent}/{list.Count} 个打开请求");
    }
}
