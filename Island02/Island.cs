using System;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Net;
using System.Net.Http;
using System.Web.Script.Serialization;
using System.Threading;

class Island:Form {
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint vk);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetPrivateProfileString(string sec,string key,string def,StringBuilder buf,int size,string path);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool WritePrivateProfileString(string sec,string key,string val,string path);
 static readonly string ini=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HelixIsland.ini");
 static string Read(string key){var b=new StringBuilder(1024);GetPrivateProfileString("Island",key,"",b,1024,ini);return b.ToString();}
 static void Save(string k,string v){if(!WritePrivateProfileString("Island",k,v,ini))MessageBox.Show("保存失败，请检查配置文件权限。");}
 static Color C(string h){return ColorTranslator.FromHtml("#"+h);}
 static Color bg=C("11121C"),tile=C("292B3B"),light=C("DDE5FF"),accent=C("AEBDFF");
 static string[] names={"医学学习","编程开发","动画创作"};
 static string[] labels={"NotebookLM","PubMed","记事本","计算器","GitHub","Codex","记事本","文件夹","Blender","Adobe Color","画图","文件夹"};
 static string[] urls={"https://notebooklm.google.com/","https://pubmed.ncbi.nlm.nih.gov/","notepad.exe","calc.exe","https://github.com/","https://chatgpt.com/codex","notepad.exe","explorer.exe","https://www.blender.org/","https://color.adobe.com/","mspaint.exe","explorer.exe"};
 static GraphicsPath Round(int w,int h,int r){
 var p=new GraphicsPath();int d=2*r;
 p.AddArc(0,0,d,d,180,90);p.AddArc(w-d,0,d,d,270,90);p.AddArc(w-d,h-d,d,d,0,90);p.AddArc(0,h-d,d,d,90,90);p.CloseFigure();return p;}
 static void Shape(Control c,int r){using(var p=Round(c.Width,c.Height,r)){c.Region=new Region(p);}}
 static Button Btn(Control parent,string title,int x,int y,int w,int h,Action click){
 var b=new Button{Text=title,BackColor=tile,ForeColor=light,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,UseMnemonic=false};
 b.FlatAppearance.BorderSize=0;b.SetBounds(x,y,w,h);Shape(b,Math.Min(12,h/2));b.Click+=delegate{click();};parent.Controls.Add(b);return b;}
 static TextBox Edit(Control parent,int x,int y,int w,int h,bool multi){
 var t=new TextBox{Multiline=multi,BorderStyle=BorderStyle.FixedSingle,ForeColor=Color.White,BackColor=tile,AcceptsReturn=multi};
 t.SetBounds(x,y,w,h);parent.Controls.Add(t);return t;}
 static Label Note(Control p,string s,int y){
 var l=new Label{Text=s,ForeColor=light,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
 l.SetBounds(18,y,384,28);p.Controls.Add(l);return l;}
 static Panel Page(Control parent,int y,int height){
 var p=new Panel{BackColor=bg};p.SetBounds(0,y,420,height);parent.Controls.Add(p);return p;}
 Panel home,talk,config;TextBox ask,log,route,model,key;Label status;
 Button[] tabs=new Button[3],apps=new Button[4];Button send,clear,save;
 NotifyIcon tray;ContextMenuStrip menu=new ContextMenuStrip();
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=15};
 int scene,state,center,top;bool drag,moved,hold,waiting,registered;
 Point start,old;string endpoint="",engine="",secret="";
 List<Dictionary<string,string>>[] threads={new List<Dictionary<string,string>>(),new List<Dictionary<string,string>>(),new List<Dictionary<string,string>>()};
 string[] drafts={"","",""};
 static string Slot(int n){return "item"+(char)('A'+n);}
 static void Open(string s){try{Process.Start(new ProcessStartInfo(s){UseShellExecute=true});}catch{MessageBox.Show("无法打开，请检查应用、路径或默认浏览器。");}}
 void Switch(int n){
 drafts[scene]=ask.Text;scene=n;ask.Text=drafts[n];
 for(int i=0;i<3;i++){tabs[i].BackColor=i==scene?accent:tile;tabs[i].ForeColor=i==scene?bg:light;}
 for(int i=0;i<4;i++){int k=scene*4+i;string s=Read(Slot(k));apps[i].Text=s==""?labels[k]:Path.GetFileName(s);apps[i].AutoEllipsis=true;}
 RefreshLog();Invalidate();}
 void RefreshLog(){
 var t=new StringBuilder();foreach(var m in threads[scene])t.AppendLine(m["role"]=="user"?"你":"Helix").AppendLine(m["content"].Replace("\r","").Replace("\n","\r\n")).AppendLine();
 log.Text=t.ToString();log.SelectionStart=log.TextLength;log.ScrollToCaret();
 status.Text=waiting?"正在等待回答…":secret==""?"输入后复制到网页版，或在设置中连接 API":engine+"   ·   最近 4 轮，退出后清空";}
 void CenterIsland(){var r=Screen.PrimaryScreen.WorkingArea;center=r.Left+r.Width/2;top=r.Top+10;}
 void Place(){
 var r=Screen.PrimaryScreen.WorkingArea;
 Location=new Point(Math.Max(r.Left,Math.Min(center-Width/2,r.Right-Width)),Math.Max(r.Top,Math.Min(top,r.Bottom-Height)));}
 static int Ease(int a,int b){return a+(b-a)/4+Math.Sign(b-a);}
 void State(int next){
 state=next;home.Visible=talk.Visible=config.Visible=false;
 if(next>0){Show();Activate();}
 if(next==3){route.Text=endpoint;model.Text=engine;key.Text=secret;}
 timer.Start();Invalidate();}
 void Tick(){
 int w=state==0?148:420,h=state==0?40:state==1?236:state==2?480:396;
 Size=new Size(Ease(Width,w),Ease(Height,h));Place();Shape(this,Height<50?Height/2:22);
 if(Width!=w||Height!=h)return;
 timer.Stop();home.Visible=state==1;talk.Visible=state==2;config.Visible=state==3;
 if(state==2)ask.Focus();if(state==3)route.Focus();Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
 base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
 int[] bars={6,14,9,17,6};
 for(int i=0;i<5;i++)using(var pen=new Pen(waiting?Color.Aquamarine:accent,3)){g.DrawLine(pen,19+i*5,20-bars[i]/2,19+i*5,20+bars[i]/2);}
 TextRenderer.DrawText(g,state==0?names[scene]:state==3?"AI 连接设置":"Helix   /   "+names[scene],Font,new Rectangle(49,0,Width-50,40),light,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
 if(state>0&&Width==420)TextRenderer.DrawText(g,state==1?"设置     ×":"返回     ×",Font,new Rectangle(321,0,94,40),accent,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);}
 protected override void WndProc(ref Message m){
 if(m.Msg==0x312&&!hold){State(state==2&&Visible?0:2);return;}base.WndProc(ref m);}
 protected override bool ProcessCmdKey(ref Message m,Keys keys){
 if(keys==Keys.Escape){State(state>=2?1:0);return true;}
 if(state==2&&keys==(Keys.Control|Keys.Enter)){SendQuestion();return true;}return base.ProcessCmdKey(ref m,keys);}

 static bool Valid(string url){
 Uri u;return Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.UserInfo==""&&u.Query==""&&u.Fragment==""&&u.AbsolutePath.EndsWith("/chat/completions",StringComparison.Ordinal);}
 void Apply(){
 if(waiting)return;
 var url=route.Text.Trim();var id=model.Text.Trim();var token=key.Text.Trim();
 if(!Valid(url)||id==""||token==""){MessageBox.Show("请填写完整 HTTPS 地址（以 /chat/completions 结尾）、模型和密钥。");return;}
 if(url!=endpoint&&secret!=""&&secret==token){MessageBox.Show("更换接口前，请先断开旧连接，再重新填写密钥。");return;}
 if(url!=endpoint||token!=secret)foreach(var t in threads)t.Clear();
 endpoint=url;engine=id;secret=token;Save("Endpoint",url);Save("Model",id);
 RefreshLog();State(2);}
 static Dictionary<string,string> Msg(string role,string value){return new Dictionary<string,string>{{"role",role},{"content",value}};}
 public class Reply{public Choice[] choices{get;set;}}
 public class Choice{public MessageBody message{get;set;}}
 public class MessageBody{public string content{get;set;}}
 static string Answer(string text){
 var r=new JavaScriptSerializer().Deserialize<Reply>(text);
 if(r==null||r.choices==null||r.choices.Length==0||r.choices[0]==null||r.choices[0].message==null||String.IsNullOrWhiteSpace(r.choices[0].message.content))throw new FormatException();
 return r.choices[0].message.content;}
 async void SendQuestion(){
 if(waiting)return;
 if(secret==""){State(3);return;}
 string q=ask.Text.Trim();if(q==""){ask.Focus();return;}
 int n=scene;var list=threads[n];var messages=new List<Dictionary<string,string>>(list);
 if(messages.Count>=8)messages.RemoveRange(0,2);
 messages.Add(Msg("user",q));
 string payload=new JavaScriptSerializer().Serialize(new{model=engine,stream=false,messages=messages});
 waiting=true;save.Enabled=send.Enabled=clear.Enabled=false;RefreshLog();Invalidate();
 string error=null;
 try{
 using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})){
 client.Timeout=TimeSpan.FromSeconds(90);client.MaxResponseContentBufferSize=2097152;
 client.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",secret);
 using(var data=new StringContent(payload,Encoding.UTF8,"application/json"))
 using(var res=await client.PostAsync(endpoint,data)){
 if(!res.IsSuccessStatusCode)error="HTTP "+(int)res.StatusCode+"   请检查接口、模型、权限和额度";
 else{
 string a=Answer(await res.Content.ReadAsStringAsync());
 messages.Add(Msg("assistant",a));threads[n]=messages;
 if(n==scene&&ask.Text.Trim()==q)ask.Clear();
 else if(n!=scene&&drafts[n].Trim()==q)drafts[n]="";
 }
 }}
 }catch(TaskCanceledException){error="请求超时，问题已保留。";}
 catch(HttpRequestException){error="连接失败，请检查网络和 HTTPS 地址。";}
 catch(Exception){error="请求或回答格式有误，请检查兼容接口。";}
 finally{waiting=false;if(!IsDisposed){save.Enabled=send.Enabled=clear.Enabled=true;RefreshLog();if(error!=null)status.Text=names[n]+" · "+error;Invalidate();}}
 }
 void Web(int n){
 if(!String.IsNullOrWhiteSpace(ask.Text)){
 try{Clipboard.SetText(ask.Text);status.Text="已复制问题，请到网页按 Ctrl + V 粘贴。";}
 catch{status.Text="剪贴板正忙，请重试。";return;}}
 Open(n==0?"https://chatgpt.com/":"https://gemini.google.com/");}
 void Build(){
 home=Page(this,40,196);talk=Page(this,40,440);config=Page(this,40,356);
 for(int i=0;i<3;i++){int j=i;tabs[i]=Btn(home,names[j],18+129*i,6,125,32,delegate{Switch(j);Save("scene",j.ToString());});}
 for(int i=0;i<4;i++){
 int j=i;
 var b=apps[i]=Btn(home,"",16+98*i,49,94,76,delegate{
 int k=scene*4+j;var s=Read(Slot(k));if(s=="")Open(urls[k]);else if(File.Exists(s))Open(s);else MessageBox.Show("文件不存在，请右键重新选择。");});
 var m=new ContextMenuStrip();
 m.Items.Add("更换应用或文件",null,delegate{
 hold=true;try{using(var f=new OpenFileDialog()){if(f.ShowDialog(this)==DialogResult.OK){Save(Slot(scene*4+j),f.FileName);Switch(scene);}}}finally{hold=false;}});
 m.Items.Add("恢复默认",null,delegate{Save(Slot(scene*4+j),"");Switch(scene);});b.ContextMenuStrip=m;}
 var entry=Btn(home,"  问 Helix …                                           AI  ↗",16,139,388,41,delegate{State(2);});entry.ForeColor=accent;
 status=Note(talk,"",2);
 log=Edit(talk,18,36,384,211,true);log.ReadOnly=true;log.ScrollBars=ScrollBars.Vertical;
 ask=Edit(talk,18,259,384,68,true);ask.MaxLength=4096;ask.ScrollBars=ScrollBars.Vertical;
 Btn(talk,"设置",18,338,66,36,delegate{State(3);});
 clear=Btn(talk,"清空本场景",92,338,110,36,delegate{if(MessageBox.Show(this,"清空本场景对话？","Helix",MessageBoxButtons.YesNo)==DialogResult.Yes){threads[scene].Clear();RefreshLog();}});
 send=Btn(talk,"发送   Ctrl + Enter",212,338,190,36,SendQuestion);send.BackColor=accent;send.ForeColor=bg;
 Btn(talk,"复制并打开 ChatGPT",18,384,188,36,delegate{Web(0);});
 Btn(talk,"复制并打开 Gemini",214,384,188,36,delegate{Web(1);});
 Note(config,"完整 HTTPS 地址   ·   以 /chat/completions 结尾",2);
 route=Edit(config,18,33,384,28,false);
 Note(config,"模型 ID",66);model=Edit(config,18,97,384,28,false);
 Note(config,"API 密钥   ·   仅本次运行有效",132);
 key=Edit(config,18,164,384,28,false);key.UseSystemPasswordChar=true;
 Note(config,"仅向可信服务发送问题。API 用量可能另行计费。",202);
 Note(config,"更换接口或密钥会清空所有场景的对话。",230);
 Btn(config,"断开并清空对话",18,276,177,40,delegate{if(waiting)return;
 if(MessageBox.Show(this,"断开并清空全部对话？","Helix",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
 secret="";key.Clear();foreach(var t in threads)t.Clear();RefreshLog();State(2);});
 save=Btn(config,"保存并返回对话",205,276,197,40,Apply);
 home.Visible=talk.Visible=config.Visible=false;}

 Island(){
 Text="Helix Island 0.2";AutoScaleMode=AutoScaleMode.None;Font=new Font("Microsoft YaHei UI",10);BackColor=bg;ForeColor=light;
 FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;StartPosition=FormStartPosition.Manual;
 if(!File.Exists(ini))File.WriteAllText(ini,"[Island]\r\n",Encoding.Unicode);
 endpoint=Read("Endpoint");engine=Read("Model");Build();int n;int.TryParse(Read("scene"),out n);Switch(n>=0&&n<3?n:0);
 Size=new Size(148,40);CenterIsland();Place();Shape(this,20);
 timer.Tick+=delegate{Tick();};
 menu.Items.Add("AI 对话",null,delegate{State(2);});
 menu.Items.Add("AI 连接设置",null,delegate{State(3);});
 menu.Items.Add("回到顶部中央",null,delegate{CenterIsland();State(0);Show();Place();});
 menu.Items.Add("隐藏到托盘",null,delegate{Hide();});
 menu.Items.Add("退出",null,delegate{Close();});
 ContextMenuStrip=menu;
 tray=new NotifyIcon{Icon=SystemIcons.Application,Text=Text,ContextMenuStrip=menu,Visible=true};
 tray.MouseClick+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left){Show();State(1);}};
 MouseDown+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left){drag=true;moved=false;start=Cursor.Position;old=new Point(center,top);}};
 MouseMove+=delegate{if(!drag)return;int x=Cursor.Position.X-start.X,y=Cursor.Position.Y-start.Y;if(Math.Abs(x)+Math.Abs(y)>4)moved=true;
 if(moved){center=old.X+x;top=old.Y+y;Place();}};
 MouseUp+=delegate(object s,MouseEventArgs e){
 if(!drag)return;drag=false;if(moved)return;
 if(state==0){State(1);return;}
 if(e.X>=376)State(0);else if(e.X>=315)State(state==1?3:state==3?2:1);else State(state==1?0:1);};
 Deactivate+=delegate{if(!hold&&state==1&&!menu.Visible)State(0);};
 Shown+=delegate{registered=RegisterHotKey(Handle,1,0x4005,72);if(!registered)tray.ShowBalloonTip(4000,Text,"快捷键已占用，请先退出旧版。",ToolTipIcon.Info);};
 FormClosed+=delegate{if(registered)UnregisterHotKey(Handle,1);tray.Visible=false;tray.Dispose();timer.Dispose();};}
 [STAThread] public static int Main(string[] args){
 if(args.Length==1&&args[0]=="--test"){
 if(!Valid("https://example.com/v1/chat/completions")||Valid("http://example.com/chat/completions")||Valid("https://u@x/chat/completions"))return 1;
 if(Answer("{\"choices\":[{\"message\":{\"content\":\"中文\\nOK\"}}]}")!="中文\nOK")return 2;
 for(int i=40;i<481;i++){int a=i;for(int j=0;j<40;j++)a=Ease(a,40);if(a!=40)return 3;}
 if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true"){
 Application.EnableVisualStyles();
 using(var form=new Island()){
 form.Show();
 try{
 form.State(2);for(int i=0;i<50;i++)form.Tick();
 if(!form.ask.Visible||form.Width!=420||form.Height!=480)return 4;
 form.Switch(0);form.ask.Text="草稿";form.Switch(1);if(form.ask.Text!="")return 5;
 form.Switch(0);if(form.ask.Text!="草稿")return 6;
 form.State(3);for(int i=0;i<50;i++)form.Tick();
 if(!form.key.Visible||!form.key.UseSystemPasswordChar)return 7;
 }finally{form.Close();}
 }}
 return 0;}
 bool fresh;using(var mutex=new Mutex(true,"Local\\HelixIsland02",out fresh)){
 if(!fresh)return 0;
 ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Island());}
 return 0;}
}
