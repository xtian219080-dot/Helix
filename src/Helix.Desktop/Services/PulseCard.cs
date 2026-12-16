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
        b.Click+=(_,_)=>{try{act();}catch(Exception ex){Notice(ex.Message);}};
        return b;
    }
    private void Notice(string s){ hint=s; RefreshPulseCard(); }
    private void ShowPulseCard()
    {
        if(card!=null){if(folded) FoldCard();card.Show();card.Activate();return;}
        var area=SystemParameters.WorkArea;
        card=new Window {Width=350,Height=Math.Min(490,area.Height),WindowStyle=WindowStyle.None,AllowsTransparency=true,
            Background=M.Brushes.Transparent,Topmost=true,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            Left=Math.Max(area.Left,area.Right-380),Top=Math.Max(area.Top,area.Bottom-540),Title="Helix Pulse",FontFamily=new M.FontFamily("Microsoft YaHei UI")};
        var dock=new W.DockPanel();
        var header=new W.DockPanel { Background=M.Brushes.Transparent };
        header.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2)FoldCard();else if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)card?.DragMove();};
        void Tool(string t,Action f){var b=Btn(t,f);W.DockPanel.SetDock(b,W.Dock.Right);header.Children.Add(b);}
        Tool("×",()=>card?.Close()); Tool("⇅",FoldCard);
        var dna=new W.Canvas {Width=30,Height=30,Margin=new Thickness(3)};
        for(int i=0;i<2;i++){
            var line=new System.Windows.Shapes.Polyline {Stroke=Ink(i==0?"#75F6DD":"#C9ABFF"),StrokeThickness=2.2};
            for(int y=0;y<=28;y++){
                double dx=8*Math.Sin(y*Math.PI/14);
                line.Points.Add(new System.Windows.Point(14+(i==0?dx:-dx),y+1));
                if(i==0 && y%4==2)dna.Children.Add(new System.Windows.Shapes.Line{X1=14-dx,X2=14+dx,Y1=y+1,Y2=y+1,Stroke=Ink("#749BAD"),StrokeThickness=1});
            }
            dna.Children.Add(line);
        }
        header.Children.Add(dna);
        heading=Label("HELIX    /    PULSE","#83F5DB",15);
        header.Children.Add(heading);
        W.DockPanel.SetDock(header,W.Dock.Top);dock.Children.Add(header);
        body=new W.StackPanel();
        scroll=new W.ScrollViewer{Content=body,VerticalScrollBarVisibility=W.ScrollBarVisibility.Auto};
        dock.Children.Add(scroll);
        card.Content=new W.Border {Child=dock,CornerRadius=new CornerRadius(21),BorderThickness=new Thickness(1.4),
            BorderBrush=new M.LinearGradientBrush(M.Color.FromRgb(93,239,210),M.Color.FromRgb(170,143,255),60),
            Background=Ink("#F3152034"),Padding=new Thickness(12,10,12,10)};
        card.Closed+=(_,_)=>{body?.Children.Clear();card=null;body=null;heading=null;scroll=null;folded=false;};
        RefreshPulseCard();card.Show();
    }
    private void FoldCard()
    {
        if(card==null || scroll==null)return;
        folded=!folded;
        scroll.Visibility=folded?Visibility.Collapsed:Visibility.Visible;
        var area=SystemParameters.WorkArea;
        card.Width=folded?212:350;card.Height=folded?60:Math.Min(490,area.Height);
        card.Left=Math.Max(area.Left,Math.Min(area.Right-card.Width,card.Left));
        card.Top=Math.Max(area.Top,Math.Min(area.Bottom-card.Height,card.Top));
        RefreshPulseCard();
    }
    private void RefreshPulseCard()
    {
        if(card==null || body==null || heading==null || !card.Dispatcher.CheckAccess())return;
        var surface=State.ActiveFocusSurface;
        var tasks=surface?.Blocks.SelectMany(b=>b.Items).ToList();
        heading.Text=folded ? ""+(tasks?.Count>0 ? $"{tasks.Count(x=>x.Done)} / {tasks.Count}" : "Pulse") : "HELIX    /    PULSE";
        if(folded)return;
        bool typing=query.IsKeyboardFocused;
        int caret=query.CaretIndex;
        body.Children.Clear();
        void Add(UIElement x)=>body.Children.Add(x);
        void Row(params W.Button[] buttons){var row=new W.WrapPanel();foreach(var b in buttons)row.Children.Add(b);Add(row);}
        if(hint.Length>0)Add(Label(hint,"#86EFDA",13));
        var matter=State.Matters.FirstOrDefault(m=>m.Id==State.ActiveMatterId);
        Add(Label(surface?.Title ?? matter?.Title ?? "当前任务","#C9B7FF",17));
        if(surface!=null)foreach(var block in surface.Blocks){
            if(block.Heading.Length>0)Add(Label(block.Heading,"#98DCD8"));
            if(block.Body.Length>0)Add(Label(block.Body));
            foreach(var point in block.Points)Add(Label("· "+point));
            foreach(var item in block.Items){
                var check=new W.CheckBox{IsChecked=item.Done,Content=Label(item.Text,item.Done?"#83F5DB":"#E5E8FF"),Margin=new Thickness(4)};
                check.Click+=(_,_)=>{if(State.ActiveFocusSurface!=surface)return;item.Done=check.IsChecked==true;
                    surface.UpdatedAtUtc=DateTimeOffset.UtcNow;SaveState();BroadcastState();};
                Add(check);
            }
            foreach(var res in block.Resources)Add(Label(res.Title+"  "+res.Reason));
            foreach(var col in block.Columns)Add(Label(col.Title+" · "+string.Join(" / ",col.Points)));
            foreach(var opt in block.Options)Add(Label("◇ "+opt.Label));
        }
        if(surface==null)Add(Label("对话中生成的聚焦清单会在这里同步显示。","#99AEC8",12));
        if(State.Config.PulseEnabled && State.Config.WatchSwitches)Add(Label(DesktopSummary(),"#A8B7D5",12));
        var actions=new List<W.Button>{Btn("展开对话",()=>{card?.Close();GateWindow?.WakeAndOpenChat();})};
        actions.AddRange(CardActions().Select(a=>Btn(a.Caption,a.Execute)));
        Row(actions.ToArray());
        Add(Label("PubMed  ·  仅发送下方检索词","#A8B7D5",12));Add(query);
        Add(Btn("检索文献",()=>{if(query.Text.Trim().Length>0)Process.Start(new ProcessStartInfo("https://pubmed.ncbi.nlm.nih.gov/?term="+Uri.EscapeDataString(query.Text.Trim())){UseShellExecute=true});}));
        Add(Label("感知设置  ·  仅本机","#C9B7FF"));
        var cfg=State.Config;
        void Toggle(string name,bool enabled,Action<bool> set){
            var t=new W.CheckBox{Content=name,IsChecked=enabled,Foreground=Ink("#C8D9F2"),Margin=new Thickness(6)};
            t.Click+=(_,_)=>{set(t.IsChecked==true);SaveState();ConfigureSensors();RefreshPulseCard();};Add(t);
        }
        Toggle("启用 Pulse 主动感知",cfg.PulseEnabled,v=>cfg.PulseEnabled=v);
        if(cfg.PulseEnabled){
            Toggle("频繁切窗与多屏窗口统计",cfg.WatchSwitches,v=>cfg.WatchSwitches=v);
            Toggle("下载目录新增课件",cfg.WatchCourses,v=>cfg.WatchCourses=v);
            Toggle("复制文本时提示（不读取内容）",cfg.WatchCopies,v=>cfg.WatchCopies=v);
#if NET48
            Toggle("媒体从播放转为暂停",cfg.WatchMedia,v=>cfg.WatchMedia=v);
#endif
        }
        if(typing){query.Focus();query.CaretIndex=caret;}
    }
}
