using System.Windows;
using W = System.Windows.Controls;
using M = System.Windows.Media;
using Helix.Core.Context;
using System.IO;
using System.Diagnostics;
using Helix.Desktop.Native;

namespace Helix.Desktop.Services;

public sealed partial class HelixAppController
{
    private Window? card;
    private W.StackPanel? body;
    private W.ScrollViewer? scroll;
    private W.TextBlock? heading;
    private bool folded;
    private string hint = "";
    private readonly W.TextBox query = new() { MinHeight=32, Padding=new Thickness(7), MaxLength=240, ToolTip="输入 PubMed 检索词" };
    private static M.Brush Ink(string hex) => (M.Brush)new M.BrushConverter().ConvertFromString(hex)!;
    private static W.TextBlock Label(string s, string color="#DEEBFA", double size=14) =>
        new() { Text=s, Foreground=Ink(color), FontSize=size, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(5,4,5,4) };
    private W.Button Btn(string text, Action act)
    {
        var b=new W.Button {Content=text,Background=Ink("#223750"),Foreground=Ink("#B1F7EA"), BorderThickness=new Thickness(0),
            Margin=new Thickness(3),Padding=new Thickness(10,6,10,6),Cursor=System.Windows.Input.Cursors.Hand};
        var border=new FrameworkElementFactory(typeof(W.Border));
        border.SetValue(W.Border.CornerRadiusProperty,new CornerRadius(11));
        border.SetValue(W.Border.BackgroundProperty,new TemplateBindingExtension(W.Control.BackgroundProperty));
        border.SetValue(W.Border.PaddingProperty,new Thickness(11,7,11,7));
        border.AppendChild(new FrameworkElementFactory(typeof(W.ContentPresenter)));
        b.Template=new W.ControlTemplate(typeof(W.Button)){VisualTree=border};
        b.MouseEnter+=(_,_)=>b.Background=Ink("#34546A");
        b.MouseLeave+=(_,_)=>b.Background=Ink("#223750");
        b.Click+=(_,_)=>{try{act();}catch(Exception ex){Notice(ex.Message);}};
        return b;
    }
    private void Notice(string s){ hint=s; RefreshPulseCard(); }
    private void ShowPulseCard()
    {
        if(card!=null){if(folded) FoldCard();card.Show();card.Activate();return;}
        var area=SystemParameters.WorkArea;
        card=new Window {Width=354,MaxHeight=Math.Min(510,area.Height),SizeToContent=SizeToContent.Height,WindowStyle=WindowStyle.None,AllowsTransparency=true,
            Background=M.Brushes.Transparent,Topmost=true,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            Left=Math.Max(area.Left,area.Right-380),Top=Math.Max(area.Top,area.Bottom-540),Title="Helix Pulse",FontFamily=new M.FontFamily("Microsoft YaHei UI")};
        var dock=new W.DockPanel();
        var header=new W.DockPanel { Background=M.Brushes.Transparent };
        AttachDock(header,card);
        var tools=new W.StackPanel{Orientation=W.Orientation.Horizontal};
        W.DockPanel.SetDock(tools,W.Dock.Right);
        header.Children.Add(tools);
        var fold=Btn("⌃",()=>{if(folded)MiniCard();else FoldCard();});fold.ToolTip="折叠为胶囊";
        var close=Btn("×",()=>{if(queued)StopBatch();else if(kind.Length>0)DismissOffer();else card?.Close();});
        close.ToolTip="关闭";tools.Children.Add(fold);tools.Children.Add(close);
        var dna=new Strand{Width=30,Height=30,Margin=new Thickness(3),Cursor=System.Windows.Input.Cursors.Hand};
        header.Children.Add(dna);
        heading=Label("HELIX    /    PULSE","#BBEFE6",13);
        heading.TextWrapping=TextWrapping.NoWrap;
        heading.TextTrimming=TextTrimming.CharacterEllipsis;
        heading.VerticalAlignment=VerticalAlignment.Center;
        badge=Label("","#C8BCFF",12);
        badge.VerticalAlignment=VerticalAlignment.Center;
        W.DockPanel.SetDock(badge,W.Dock.Right);header.Children.Add(badge);
        strand=dna;foldTool=fold;closeTool=close;
        var clock=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
        clock.Tick+=(_,_)=>{
            if(!dna.IsVisible||!State.Config.AnimationsEnabled||!SystemParameters.ClientAreaAnimation)return;
            dna.Advance(queued,paused,folded,header.IsMouseOver);
        };
        card.Closed+=(_,_)=>{clock.Stop();strand=null;badge=null;foldTool=null;closeTool=null;mini=false;};
        clock.Start();
        header.MouseEnter+=(_,_)=>{if(folded&&!mini&&!queued)fold.Visibility=Visibility.Visible;};
        header.MouseLeave+=(_,_)=>{if(folded)fold.Visibility=Visibility.Collapsed;};
        header.Children.Add(heading);
        W.DockPanel.SetDock(header,W.Dock.Top);dock.Children.Add(header);
        body=new W.StackPanel();
        scroll=new W.ScrollViewer{Content=body,VerticalScrollBarVisibility=W.ScrollBarVisibility.Hidden};
        dock.Children.Add(scroll);
        card.Content=new W.Border {Child=dock,CornerRadius=new CornerRadius(21),BorderThickness=new Thickness(1.4),
            BorderBrush=new M.LinearGradientBrush(M.Color.FromRgb(93,239,210),M.Color.FromRgb(170,143,255),60),
            Background=new M.LinearGradientBrush(M.Color.FromArgb(248,33,49,69),M.Color.FromArgb(246,22,27,48),75),Padding=new Thickness(14,10,14,14)};
        card.Closed+=(_,_)=>{kind="";hint="";steps.Clear();offerId++;GateWindow?.PostToWeb(new{type="pulseStop"});body?.Children.Clear();card=null;body=null;heading=null;scroll=null;folded=false;};
        RefreshPulseCard();
        card.Measure(new System.Windows.Size(354,card.MaxHeight));
        double h=Math.Max(60,card.DesiredSize.Height);
        var root=(W.Border)card.Content;
        var center=GateWindow?.PulseCenter ?? new System.Windows.Point(area.Right-44,area.Bottom-120);
        bool left=center.X>area.Left+area.Width/2;
        card.Left=Math.Max(area.Left,Math.Min(area.Right-card.Width,center.X+(left?-card.Width-28:28)));
        card.Top=Math.Max(area.Top,Math.Min(area.Bottom-h,center.Y-h/2));
        bool fromDrag=pointerFraction.HasValue;
        if(fromDrag && GateWindow!=null){
            var cursor=System.Windows.Input.Mouse.GetPosition(GateWindow);
            card.Left=Math.Max(area.Left,Math.Min(area.Right-card.Width,GateWindow.Left+cursor.X-card.Width*pointerFraction!.Value));
            card.Top=Math.Max(area.Top,Math.Min(area.Bottom-h,GateWindow.Top+cursor.Y-26));
        }
        if(GateWindow?.IsVisible==true)card.Owner=GateWindow;
        card.ShowActivated=false;
        card.Show();
        if(!State.Config.AnimationsEnabled||!SystemParameters.ClientAreaAnimation)return;
        var scale=new M.ScaleTransform(1,1);
        root.RenderTransformOrigin=new System.Windows.Point(fromDrag?pointerFraction!.Value:(left?1:0),fromDrag?26/h:Math.Max(0,Math.Min(1,(center.Y-card.Top)/h)));
        root.RenderTransform=scale;
        var ease=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut};
        System.Windows.Media.Animation.DoubleAnimation Tween(double from,int ms)=>new(from,1.0,TimeSpan.FromMilliseconds(ms)){EasingFunction=ease};
        scale.BeginAnimation(M.ScaleTransform.ScaleXProperty,Tween(fromDrag?.99:.18,245));
        scale.BeginAnimation(M.ScaleTransform.ScaleYProperty,Tween(fromDrag?.99:.28,225));
        root.BeginAnimation(UIElement.OpacityProperty,Tween(fromDrag?1:0,170));

    }
    // Lunaspira: one continuous pair of strands, even across a reversed transition.
    private sealed class Strand:FrameworkElement
    {
        private double phase,spread=1;
        private readonly Stopwatch weave=new();
        private bool inward;
        public void Weave(bool fold){inward=fold;weave.Restart();InvalidateVisual();}
        private bool stopped;
        private readonly M.Pen[] pens={new(Ink("#80F1D6"),2.35),new(Ink("#BCA6FF"),2.35)};
        private readonly M.Pen rung=new(Ink("#6077BEBB"),1);
        public void Advance(bool busy,bool pause,bool compact,bool hover){
            double target=hover?1.18:compact?.84:1;
            if(!weave.IsRunning && pause && stopped && Math.Abs(target-spread)<.01)return;
            stopped=pause;spread+=(target-spread)*.22;
            if(!pause)phase=(phase+(busy?.136:hover?.084:.025))%(Math.PI*2);
            InvalidateVisual();
        }
        protected override void OnRender(M.DrawingContext dc){
            if(weave.IsRunning){
                double t=weave.Elapsed.TotalMilliseconds/285;
                if(t>=1)weave.Stop();
                else if(Window.GetWindow(this) is Window host){
                    double span=Math.Max(1,host.ActualWidth-49)*(inward?1-t:t);
                    dc.PushOpacity(.76*Math.Sin(t*Math.PI));
                    for(int i=0;i<2;i++){
                        double y=i==0?-10:40;
                        var line=new M.StreamGeometry();
                        using(var curve=line.Open()){
                            curve.BeginFigure(new System.Windows.Point(15,i==0?1:29),false,false);
                            curve.BezierTo(new System.Windows.Point(23,y),new System.Windows.Point(23+span*.25,y),new System.Windows.Point(15+span,y),true,true);
                        }
                        dc.DrawGeometry(null,pens[i],line);
                    }
                    dc.Pop();
                }
            }
            double X(double y)=>spread*8*Math.Sin(y*Math.PI/14+phase);
            for(int y=2;y<28;y+=4)dc.DrawLine(rung,new System.Windows.Point(15-X(y),y+1),new System.Windows.Point(15+X(y),y+1));
            for(int i=0;i<2;i++){
                var path=new M.StreamGeometry();
                using(var ctx=path.Open()){
                    double k=i==0?1:-1;
                    ctx.BeginFigure(new System.Windows.Point(15+k*X(0),1),false,false);
                    for(int y=1;y<=28;y++)ctx.LineTo(new System.Windows.Point(15+k*X(y),1+y),true,true);
                }
                path.Freeze();dc.DrawGeometry(null,pens[i],path);
            }
        }
    }
    private Strand? strand;
    private W.TextBlock? badge;
    private W.Button? foldTool,closeTool;
    private bool mini;
    private void FoldCard()=>ShapeCard(!folded,false);
    private void MiniCard()=>ShapeCard(true,true);
    private void ShapeCard(bool compact,bool tiny){
        if(card==null||scroll==null||foldTool==null||closeTool==null||heading==null||badge==null)return;
        if(queued&&compact)return;
        var w=card;var pane=scroll;
        double oldWidth=w.Width,oldHeight=pane.ActualHeight;
        folded=compact;mini=tiny;
        foldTool.Content=compact?"◌":"⌃";
        foldTool.ToolTip=compact?"仅保留双螺旋":"折叠为胶囊";
        foldTool.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
        closeTool.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
        heading.Visibility=badge.Visibility=tiny?Visibility.Collapsed:Visibility.Visible;
        RefreshPulseCard();
        var area=SystemParameters.WorkArea;
        double width=tiny?68:compact?278:354;
        pane.BeginAnimation(FrameworkElement.MaxHeightProperty,null);
        pane.MaxHeight=double.PositiveInfinity;
        pane.Measure(new System.Windows.Size(322,Math.Max(1,w.MaxHeight-72)));
        double height=compact?0:pane.DesiredSize.Height;
        w.Left=Math.Max(area.Left,Math.Min(area.Right-width,w.Left));
        w.Top=Math.Max(area.Top,Math.Min(area.Bottom-height-72,w.Top));
        bool motion=State.Config.AnimationsEnabled&&SystemParameters.ClientAreaAnimation;
        void Slide(FrameworkElement el,DependencyProperty prop,double from,double to,int ms){
            el.BeginAnimation(prop,null);el.SetValue(prop,to);
            if(!motion)return;
            el.BeginAnimation(prop,new System.Windows.Media.Animation.DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms)){
                EasingFunction=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut},
                FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop});
        }
        if(motion)strand?.Weave(compact);
        pane.IsHitTestVisible=!compact;pane.IsEnabled=!compact;
        Slide(pane,UIElement.OpacityProperty,pane.Opacity,compact?0:1,compact?105:250);
        Slide(w,FrameworkElement.WidthProperty,oldWidth,width,245);
        Slide(pane,FrameworkElement.MaxHeightProperty,oldHeight,height,245);
        if(!compact)pane.MaxHeight=double.PositiveInfinity;
    }
    private void CardCaption(){
        if(heading==null||badge==null||strand==null||foldTool==null)return;
        var focus=State.ActiveFocusSurface;
        var items=focus?.Blocks.SelectMany(b=>b.Items).ToList();
        string title=kind!=""&&hint!=""?hint:focus?.Title??"当前任务";
        string status=queued?(paused?"已暂停":"执行中"):items?.Count>0?$"{items.Count(i=>i.Done)}/{items.Count}":"";
        heading.Text=folded?title:"HELIX   /   PULSE";
        badge.Text=status;
        strand.ToolTip=title+"  "+status+(folded?" · 单击展开":" · 双击折叠");
        heading.ToolTip=title;
        foldTool.IsEnabled=!queued;
        if(closeTool!=null)closeTool.ToolTip=queued?"终止执行":"关闭";
    }
    private void RefreshPulseCard()
    {
        if(card==null || body==null || heading==null || !card.Dispatcher.CheckAccess())return;
        var surface=State.ActiveFocusSurface;
        var tasks=surface?.Blocks.SelectMany(b=>b.Items).ToList();
        if(queued&&folded){ShapeCard(false,false);return;}
        CardCaption();
        if(folded)return;
        bool typing=query.IsKeyboardFocused;
        int caret=query.CaretIndex;
        body.Children.Clear();
        void Add(UIElement x)=>body.Children.Add(x);
        void Row(params W.Button[] buttons){var row=new W.WrapPanel();foreach(var b in buttons)row.Children.Add(b);Add(row);}
        if(hint.Length>0)Add(Label(hint,"#E8F5FF",17));
        if(pendingBatch!=null){
            foreach(var p in pendingBatch)Add(Label("○  "+DisplayTarget(p),"#ADC8DD"));
            Row(Btn("开始",RunBatch),Btn("暂时不用",DismissOffer));return;
        }
        if(steps.Count>0)foreach(var step in steps)Add(Label(step,"#99DFD4",13));
        if(queued){Row(Btn(paused?"继续":"暂停",PauseBatch),Btn("终止",StopBatch));return;}
        if(kind.Length>0){
            if(kind=="续接" || kind=="复述" || kind=="整理")Add(Label(evidence,"#A4B6CB",12));
            string caption=kind switch{"复述"=>"开始复述","整理"=>"准备提纲","续接"=>"继续清单","分屏"=>"左右分屏","课件"=>"移入 Helix 课件","媒体"=>"开始复述","接力"=>"记录结论",_=>"打开输入框"};
            if(kind=="分屏")Add(Label("最近 18 秒在两个窗口间反复切换。","#A4B6CB",13));
            if(kind=="课件")Add(Label("仅移动这份文件，同名文件不会被覆盖。","#A4B6CB",13));
            Row(Btn(caption,AcceptOffer),Btn("暂时不用",DismissOffer));return;
        }
        if(moved!=null)Add(Btn("撤销上次归档",()=>{UndoMove();Learn("课件");}));
        if(hint.Length>0)return;
        var matter=State.Matters.FirstOrDefault(m=>m.Id==State.ActiveMatterId);
        Add(Label(surface?.Title ?? matter?.Title ?? "当前任务","#C9B7FF",17));
        if(surface!=null && tasks?.Count>0){
            Row(Btn("整体完成",()=>CompleteList(surface.Id)));
            Add(Label($"已勾选 {tasks.Count(t=>t.Done)} / {tasks.Count}  ·  未勾选项会保留","#9DB4CB",12));
        }
        if(surface!=null)foreach(var block in surface.Blocks){
            if(block.Heading.Length>0)Add(Label(block.Heading,"#98DCD8"));
            if(block.Body.Length>0)Add(Label(block.Body));
            foreach(var point in block.Points)Add(Label("· "+point));
            foreach(var item in block.Items){
                var check=Btn("",()=>{if(State.ActiveFocusSurface!=surface)return;item.Done=!item.Done;
                    surface.UpdatedAtUtc=DateTimeOffset.UtcNow;SaveState();BroadcastState();});
                var line=new W.DockPanel();
                line.Children.Add(Label(item.Done?"✓":"○",item.Done?"#83F5DB":"#BAACFC",15));
                line.Children.Add(Label(item.Text,item.Done?"#94AEBC":"#E5E8FF"));
                check.Content=line;check.HorizontalContentAlignment=System.Windows.HorizontalAlignment.Stretch;
                System.Windows.Automation.AutomationProperties.SetName(check,(item.Done?"已完成 ":"待完成 ")+item.Text);
                Add(check);
            }
            foreach(var res in block.Resources)Add(Label(res.Title+"  "+res.Reason));
            foreach(var col in block.Columns)Add(Label(col.Title+" · "+string.Join(" / ",col.Points)));
            foreach(var opt in block.Options)Add(Label("◇ "+opt.Label));
        }
        var more=new W.Expander{Header="相关操作",Foreground=Ink("#B7C6DA"),Margin=new Thickness(5)};
        var tools=new W.StackPanel();
        foreach(var action in CardActions())if(!action.Caption.StartsWith("撤销"))tools.Children.Add(Btn(action.Caption,action.Execute));
        tools.Children.Add(Label("PubMed 检索词","#B7C6DA",12));
        if(query.Parent is W.Panel previous) previous.Children.Remove(query);
        tools.Children.Add(query);
        tools.Children.Add(Btn("检索文献",()=>{if(query.Text.Trim().Length>0)Process.Start(new ProcessStartInfo("https://pubmed.ncbi.nlm.nih.gov/?term="+Uri.EscapeDataString(query.Text.Trim())){UseShellExecute=true});}));
        more.Content=tools;more.IsExpanded=typing;Add(more);
        Add(Btn("展开对话",()=>{card?.Close();GateWindow?.WakeAndOpenChat();}));
        if(typing){query.Focus();query.CaretIndex=caret;}
    }
}
