using System.Windows;
using System.Windows.Media.Animation;
using W=System.Windows.Controls;
using M=System.Windows.Media;
using Point=System.Windows.Point;
using Mouse=System.Windows.Input.Mouse;

namespace Helix.Desktop.Services;
public sealed partial class HelixAppController
{
    private double? pointerFraction;
    private bool CanDock()=>GateWindow!=null&&!queued&&pendingBatch==null&&kind==""&&State.ActiveFocusSurface!=null;
    private void AttachDock(W.DockPanel header,Window w){
        Point? origin=null;
        bool near=false,moved=false;
        var bounds=SystemParameters.WorkArea;
        header.MouseLeftButtonDown+=(_,e)=>{
            if(e.ClickCount==2){if(!folded)FoldCard();return;}
            moved=false;origin=e.GetPosition(w);header.CaptureMouse();e.Handled=true;
        };
        header.MouseMove+=(_,e)=>{
            if(origin==null||!header.IsMouseCaptured)return;
            var pos=e.GetPosition(w);
            if(!moved&&(pos-origin.Value).Length<4)return;
            moved=true;
            var x=w.Left+pos.X;var y=w.Top+pos.Y;
            w.Left=Math.Max(bounds.Left,Math.Min(bounds.Right-w.ActualWidth,x-origin.Value.X));
            w.Top=Math.Max(bounds.Top,Math.Min(bounds.Bottom-48,y-origin.Value.Y));
            bool incoming=CanDock()&&(new Point(x,y)-GateWindow!.PulseCenter).Length<78;
            if(near!=incoming){
                near=incoming;w.Opacity=near?.78:1;
                if(near&&heading!=null)heading.Text="松手收纳";else CardCaption();
                GateWindow?.PostToWeb(new{type="dockMotion",near});
            }
        };
        header.MouseLeftButtonUp+=(_,e)=>{
            if(origin==null)return;
            bool dock=near&&CanDock();header.ReleaseMouseCapture();
            if(dock)Absorb(w);else if(!moved&&folded)FoldCard();
        };
        header.LostMouseCapture+=(_,_)=>{
            origin=null;near=false;w.Opacity=1;
            GateWindow?.PostToWeb(new{type="dockMotion",near=false});
            CardCaption();
        };
    }
    private void Absorb(Window w){
        if(!CanDock())return;
        GateWindow!.PostToWeb(new{type="dockMotion",absorbed=true});
        if(!State.Config.AnimationsEnabled||!SystemParameters.ClientAreaAnimation){w.Close();return;}
        var center=GateWindow.PulseCenter;
        var scale=new M.ScaleTransform(1,1);
        var root=(W.Border)w.Content;
        root.RenderTransformOrigin=new Point(0,0);root.RenderTransform=scale;
        w.IsHitTestVisible=false;
        DoubleAnimation Ease(double to)=>new(to,TimeSpan.FromMilliseconds(235)){
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut}};
        var finish=Ease(.03);
        finish.Completed+=(_,_)=>{if(w==card)w.Close();};
        w.BeginAnimation(Window.LeftProperty,Ease(center.X-4));
        w.BeginAnimation(Window.TopProperty,Ease(center.Y-5));
        scale.BeginAnimation(M.ScaleTransform.ScaleXProperty,Ease(.03));
        scale.BeginAnimation(M.ScaleTransform.ScaleYProperty,finish);
    }
}
