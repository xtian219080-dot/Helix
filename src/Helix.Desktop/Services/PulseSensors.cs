using System.IO;
using System.Runtime.InteropServices;
using Helix.Desktop.Native;
using Helix.Core.Context;
#if NET48
using global::Windows.Media.Control;
#endif
namespace Helix.Desktop.Services;

public sealed partial class HelixAppController
{
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
    private uint sequence;
    private readonly Queue<DateTime> switches=new();
    private DateTime nextHint;
    private IntPtr recent, prior;
    private uint recentPid, priorPid;
    private bool fullscreen,stopped;
    private FileSystemWatcher? downloads;
    private string? course,moved,original;
    private void Signal(string message){
        if(stopped || !State.Config.PulseEnabled || fullscreen || DateTime.UtcNow<nextHint)return;
        nextHint=DateTime.UtcNow.AddMinutes(3);
        Notice(message);
        if(card==null && !_isGateExpanded)GateWindow?.PostToWeb(new{type="pulseOpening",text=message});
    }
    private void ConfigureSensors(){
        downloads?.Dispose();downloads=null;sequence=GetClipboardSequenceNumber();switches.Clear();
        var cfg=State.Config;
        if(!cfg.PulseEnabled || !cfg.WatchCourses){course=null;return;}
        try{
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
            downloads=new FileSystemWatcher(dir);
            downloads.Created+=OnCourse; downloads.Renamed+=OnCourse;
            downloads.EnableRaisingEvents=true;
        }catch{hint="无法监测默认 Downloads 目录。";}
    }
    private void OnCourse(object sender,FileSystemEventArgs e){
        if(!new[]{".pdf",".pptx",".docx",".ppt"}.Contains(Path.GetExtension(e.FullPath),StringComparer.OrdinalIgnoreCase))return;
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(()=>{
            if(stopped || sender!=downloads || !State.Config.PulseEnabled || !State.Config.WatchCourses || !File.Exists(e.FullPath))return;
            course=e.FullPath;Signal("新课件 · "+Path.GetFileName(course));RefreshPulseCard();
        }));
    }
    private void ObservePulse(IntPtr fg,bool full){
        fullscreen=full;
        var cfg=State.Config;
        var now=DateTime.UtcNow;
        if(fg!=recent){
            prior=recent;priorPid=recentPid;recent=fg;Win32Interop.GetWindowThreadProcessId(fg,out recentPid);
            if(cfg.PulseEnabled && cfg.WatchSwitches && !full){
                switches.Enqueue(now);
                while(switches.Count>0 && (now-switches.Peek()).TotalSeconds>18)switches.Dequeue();
                if(switches.Count>=7){Signal("频繁切窗 · 可以把最近两个窗口左右并排");switches.Clear();}
            }
        }
        if(!cfg.PulseEnabled)return;
        if(cfg.WatchCopies){
            uint n=GetClipboardSequenceNumber();
            if(sequence!=n && IsClipboardFormatAvailable(13)){
                Win32Interop.GetWindowThreadProcessId(GetClipboardOwner(),out uint owner);
                if(owner==recentPid)Signal("已复制文本 · 可以在对话里粘贴并复述");
            }
            sequence=n;
        }
#if NET48
        if(cfg.WatchMedia && !polling && now>=nextPoll)PollMedia();
#endif
    }
#if NET48
    private bool polling;
    private DateTime nextPoll;
    private string? playing;
    private async void PollMedia(){
        polling=true;nextPoll=DateTime.UtcNow.AddSeconds(3);
        try{
            var manager=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            if(stopped || !State.Config.PulseEnabled || !State.Config.WatchMedia)return;
            var current=manager.GetCurrentSession();
            var status=current?.GetPlaybackInfo()?.PlaybackStatus;
            if(current!=null && playing==current.SourceAppUserModelId && status==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused)
                Signal("媒体已暂停 · 要复述一下刚才的内容吗？");
            playing=status==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? current?.SourceAppUserModelId : null;
        }catch{nextPoll=DateTime.UtcNow.AddMinutes(5);Notice("此设备暂不可用系统媒体感知。");}
        finally{polling=false;}
    }
#endif
    private void StopPreview(){stopped=true;downloads?.Dispose();card?.Close();}
    private void SplitRecent(){
        bool Valid(IntPtr h,uint expected){
            Win32Interop.GetWindowThreadProcessId(h,out uint id);
            return h!=IntPtr.Zero && expected==id && Win32Interop.IsWindowVisible(h) && !Win32Interop.IsWindowFullscreen(h);
        }
        if(!Valid(prior,priorPid)||!Valid(recent,recentPid)){Notice("请先切换两个普通窗口，再点分屏。");return;}
        var area=System.Windows.Forms.Screen.FromHandle(recent).WorkingArea;
        bool Place(IntPtr h,int x,int w){
            Win32Interop.ShowWindow(h,9);
            return Win32Interop.SetWindowPos(h,IntPtr.Zero,x,area.Top,w,area.Height,0x14);
        }
        int half=area.Width/2;
        Notice(Place(prior,area.Left,half) && Place(recent,area.Left+half,area.Width-half)?"已请求左右分屏":"窗口不允许调整位置。");
    }
    private static void CheckFile(string path){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("跳过链接文件");
        using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None);
        if(stream.Length==0)throw new IOException("请等待下载完成");
    }
    private void ArchiveCourse(){
        if(course==null)return;
        string src=course;
        string dir=Path.Combine(Path.GetDirectoryName(src)!,"Helix 课件");
        Directory.CreateDirectory(dir);
        if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("归档目录是链接");
        string dest=Path.Combine(dir,Path.GetFileName(src));
        CheckFile(src);File.Move(src,dest);
        original=src;moved=dest;course=null;Notice("已移至 Downloads 下的 Helix 课件，可在本次运行撤销。");
    }
    private void UndoMove(){
        if(moved==null || original==null)return;
        CheckFile(moved);File.Move(moved,original);moved=null;Notice("已移回原位置。");
    }
    private void AppendNote(){
        var matter=State.Matters.FirstOrDefault(m=>m.Id==State.ActiveMatterId);
        var record=State.HandoffRecords.Where(r=>r.Status=="distilled" && (matter==null ? string.IsNullOrEmpty(r.MatterId) : r.MatterId==matter.Id)).OrderByDescending(r=>r.ReturnedAtUtc).FirstOrDefault();
        if(record==null){Notice("当前还没有已归档的接力结论。");return;}
        var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Markdown|*.md",DefaultExt=".md",FileName="Helix.md",OverwritePrompt=false,Title="追加最新结论到 Markdown（保留原文）"};
        if(dialog.ShowDialog(card)!=true)return;
        if(!Path.GetExtension(dialog.FileName).Equals(".md",StringComparison.OrdinalIgnoreCase))return;
        File.AppendAllText(dialog.FileName,$"\r\n## {DateTime.Now:yyyy-MM-dd HH:mm} · {record.MatterTitle}\r\n\r\n{record.DistilledTakeaway}\r\n");
        Notice("已追加到 "+Path.GetFileName(dialog.FileName));
    }
}
