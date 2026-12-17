using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Helix.Desktop.Native;
using Mouse=System.Windows.Input.Mouse;

namespace Helix.Desktop.Services;
public sealed partial class HelixAppController
{
    private Window? tearLayer;
    private DispatcherTimer? tearClock;
    private DateTime tearStarted;
    private int savedStyle;
    private double grabFraction;
    private void MoveTear(){
        if(tearLayer==null||GateWindow==null)return;
        var p=Mouse.GetPosition(GateWindow);
        var a=SystemParameters.WorkArea;
        tearLayer.Left=Math.Max(a.Left,Math.Min(a.Right-tearLayer.Width,GateWindow.Left+p.X-tearLayer.Width*grabFraction));
        tearLayer.Top=Math.Max(a.Top,Math.Min(a.Bottom-56,GateWindow.Top+p.Y-26));
    }
    private void StartTear(double anchor){
        if(tearLayer!=null||card!=null||!CanDock())return;
        grabFraction=Math.Max(.1,Math.Min(.9,anchor));
        pointerFraction=grabFraction;
        try{ShowPulseCard();}finally{pointerFraction=null;}
        if(card==null)return;
        tearLayer=card;
        var hwnd=new WindowInteropHelper(card).Handle;
        savedStyle=Win32Interop.GetWindowLongW(hwnd,-20);
        Win32Interop.SetWindowLongW(hwnd,-20,savedStyle|0x20|0x08000000);
        card.IsHitTestVisible=false;
        card.Opacity=.96;
        tearStarted=DateTime.UtcNow;
        tearClock=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(16)};
        tearClock.Tick+=(_,_)=>{
            if(card==null||GateWindow==null||!CanDock()||(DateTime.UtcNow-tearStarted).TotalSeconds>60){
                EndTear(false);return;
            }
            MoveTear();
        };
        tearClock.Start();
        GateWindow?.PostToWeb(new{type="tearVisible"});
    }
    private bool EndTear(bool commit){
        if(tearLayer==null)return false;
        tearClock?.Stop();tearClock=null;
        var w=tearLayer;
        if(w!=card){tearLayer=null;return false;}
        MoveTear();
        tearLayer=null;
        Win32Interop.SetWindowLongW(new WindowInteropHelper(w).Handle,-20,savedStyle);
        w.Opacity=1;w.IsHitTestVisible=true;
        if(!commit && !queued && kind=="")w.Close();
        return true;
    }
}
