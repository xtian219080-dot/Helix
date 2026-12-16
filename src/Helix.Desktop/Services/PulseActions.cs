using Helix.Desktop.Native;
using System.Windows.Forms;
namespace Helix.Desktop.Services;

// Only native, user-clicked actions are registered here. No arbitrary commands.
internal interface IPulseEffector
{
    string Caption {get;}
    void Execute();
}
internal sealed class PulseEffector : IPulseEffector
{
    private readonly Action run;
    public string Caption {get;}
    public PulseEffector(string caption, Action runAction){Caption=caption;run=runAction;}
    public void Execute()=>run();
}
public sealed partial class HelixAppController
{
    private IEnumerable<IPulseEffector> CardActions(){
        yield return new PulseEffector("左右分屏",SplitRecent);
        yield return new PulseEffector("追加笔记",AppendNote);
        if(course!=null)yield return new PulseEffector("归档 · "+System.IO.Path.GetFileName(course),ArchiveCourse);
        if(moved!=null)yield return new PulseEffector("撤销上次归档",UndoMove);
    }

    // Count visible application-sized windows on each monitor without reading titles.
    private string DesktopSummary(){
        var screens=Screen.AllScreens;
        var counts=new int[screens.Length];
        using var process=System.Diagnostics.Process.GetCurrentProcess(); uint self=(uint)process.Id;
        Win32Interop.EnumWindows((h,unused)=>{
            if(h==Win32Interop.GetShellWindow() || !Win32Interop.IsWindowVisible(h) || IsIconic(h))return true;
            Win32Interop.GetWindowThreadProcessId(h,out uint id);
            if(id==self || !Win32Interop.GetWindowRect(h,out var r) || r.Right-r.Left<220 || r.Bottom-r.Top<140)return true;
            var rect=System.Drawing.Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
            for(int i=0;i<screens.Length;i++)if(screens[i].Bounds.IntersectsWith(rect))counts[i]++;
            return true;
        },IntPtr.Zero);
        return string.Join("    ",counts.Select((n,i)=>$"屏幕 {i+1} · 约 {n} 个窗口"));
    }
}
