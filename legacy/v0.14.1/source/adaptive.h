// 800 ms foreground samples. No raw activity log.
extern U GetTickCount(void);
extern int GetLastInputInfo(H);
typedef struct{int enabled,titles,focus,off,weight[3];} Preferences;
typedef struct{W app[512],prior[512],title[256];int changes,window,steady,active;} Activity;
static Preferences prefs={0,0,1,0,{0}};
static Activity activity;
static int cool[3],quiet,preview,reason,hover=-1;
static H bubble,bubbleDC;
static U *pixels12,born,lastFrame;
static Pt anchor12;
static void savePrefs(void){
 if(!WritePrivateProfileStructW(L"Pulse12",L"Preferences",&prefs,sizeof prefs,stylePath))
 MessageBoxW(win,L"偏好仅本次有效，无法写入设置。",name,48);
}
static void sample(Activity*a,W*exe,W*title){
 if(++a->window>375){a->changes=0;a->window=1;}
 if(!same(a->app,exe)){
 a->changes=same(a->prior,exe)?a->changes+1:!!a->app[0];
 copy(a->prior,a->app);copy(a->app,exe);a->steady=0;
 }
 if(!same(a->title,title)){copy(a->title,title);a->steady=0;}
 if(a->steady<100000)a->steady++;
 if(a->active<100000)a->active++;
}
static int canSuggest(int type){return !(prefs.off&(1<<type))&&!cool[type];}
static int suggest(Activity*a,U idle){
 if(!prefs.enabled||quiet||idle>=90000||(prefs.focus&&idle<2500))return -1;
 if(canSuggest(0)&&a->changes>=8-2*prefs.weight[0]&&a->prior[0])return 0;
 if(canSuggest(2)&&a->active>=3375-375*prefs.weight[2])return 2;
 if(canSuggest(1)&&prefs.titles&&a->steady>=750-150*prefs.weight[1]&&
 (containsText(a->title,L".pdf")||containsText(a->title,L".docx")||containsText(a->title,L"教材")))return 1;
 return -1;
}
static void feedback(int k,int choice){
 quiet=choice==1?750:375;
 if(choice==0||choice==2)prefs.weight[k]=clamp(prefs.weight[k]+(choice==0?1:-1),-2,2);
 if(choice==3)prefs.off|=1<<k;
 cool[k]=choice==1?750:choice==2?4500:choice==4?1125:2250;
 if(choice!=1){
 if(k==0)activity.changes=0;
 if(k==1)activity.steady=0;
 if(k==2)activity.active=0;
 }
}
static void hideOffer(void){
 if(offer<0)return;
 ShowWindow(bubble,0);KillTimer(win,42);offer=-1;hover=-1;
}
static W question14[64];
static void drawOffer(U age){
 U *saved=px;px=pixels12;
 for(int y=0;y<152;y++)for(int x=0;x<344;x++){
 int t=clamp((x*3+y*7)/6,0,256);
 U c=mix(0x273753,0x131726,t);
 int rim=256-coverage(x-1,y-1,342,150,21);
 px[y*WIDTH+x]=mix(c,0xadcaff,rim*(370-x)/930);
 }
 for(int x=0;x<25;x++){
 int dy=wave(x*40)/810;
 pill(17+x,25+dy,3,3,1,0x75e2d3);
 pill(17+x,25-dy,3,3,1,0xb2b4ff);
 }
 label(49,11,61,30,L"HELIX",0xd3e2ff,1);
 label(122,11,95,30,L"自由回复",hover==5?0xffffff:0xafbed6,0);
 label(227,11,102,30,reason?L"返回建议":L"为什么问？",hover==4?0xffffff:0xafbed6,0);
 W *questions[]={L"把这两个应用放进同一个工作空间？",L"要选一段文字，整理成阅读笔记吗？",L"要让 Helix 安静十分钟吗？"};
 if(!preview&&prefs.weight[offer]>0){
 questions[0]=L"要把这两个应用存成常用组合吗？";
 questions[1]=L"这次也整理成笔记吗？";
 questions[2]=L"休息一下？我可以静默十分钟。";
 }
 W *details[]={L"创建草稿，或授权以后自动打开。",L"只处理你选中的文字，不读取全文。",L"暂停主动提醒，随时可以唤醒。"};
 W pairName[100],firstName[40],secondName[40];
 if(!preview&&!offer){
 trimcopy(firstName,base(activity.prior),38);trimcopy(secondName,base(activity.app),38);
 copy(pairName,firstName);append(pairName,L"   +   ");append(pairName,secondName);
 details[0]=pairName;questions[0]=L"以后打开一个，也帮你打开另一个？";
 if(!pairPath(activity.prior)||!pairPath(activity.app))questions[0]=L"把这两个应用放进同一个工作空间？";
 }
 W *reasons[]={L"最近五分钟内，两个应用反复切换",L"同一文档标题持续出现在前台",L"电脑已连续使用一段时间"};
 W detail[110]={0};
 if(reason){
 if(preview)copy(detail,L"这是预览，没有读取你的使用记录。");
 else if(!offer){copy(detail,L"共切换 ");number(detail,activity.changes);append(detail,L" 次，未读取窗口内容。");}
 else{copy(detail,L"约 ");number(detail,(offer==1?activity.steady:activity.active)/75);append(detail,L" 分钟，仅根据本机活动判断。");}
 }
 label(12,43,320,28,reason?reasons[offer]:!preview&&*question14?question14:questions[offer],0xf3f6ff,1);
 label(12,71,320,22,reason?detail:details[offer],0xb2c3dc,0);
 W *yes[]={L"查看组合",L"怎么选",L"好啊"};
 for(int i=0;i<3;i++){
 int x=16+i*106;
 pill(x,103,100,33,14,i?hover==i?0x465675:0x2a354c:hover==0?0xc7fff4:0x93e6d6);
 label(x,103,100,33,i==0?preview?L"知道了":yes[offer]:i==1?L"稍后":reason?L"不再问此类":L"不用了",i?0xe2eaff:0x102e34,0);
 }
 pill(23,144,clamp(298-(int)age*298/8000,1,298),2,1,0x729996);
 for(int y=0;y<152;y++)for(int x=0;x<344;x++){
 int i=y*WIDTH+x,a=coverage(x,y,344,152,22);
 px[i]=mix(0,px[i],a)|((U)(a*246/256)<<24);
 }
 px=saved;
 Pt size={344,152},z={0},pos12=anchor12;
 int alpha=clamp((int)age*255/200,0,255);
 if(age>7600)alpha=clamp((8000-(int)age)*255/400,0,255);
 pos12.y+=(255-alpha)/32;
 U blend=0x01000000|((U)alpha<<16);
 UpdateLayeredWindow(bubble,0,&pos12,&size,bubbleDC,&z,0,&blend,2);
}
static int hitOffer(int x,int y){
 if(y>=9&&y<=42&&x>=122&&x<217)return 5;
 if(y>=9&&y<=42&&x>=220&&x<337)return 4;
 if(y>=103&&y<136&&x>=16&&x<328&&(x-16)%106<100)return (x-16)/106;
 return -1;
}
static I bubbleProc(H hwnd,U msg,I a,I b){
 if(msg==33)return 3; // MA_NOACTIVATE
 if(offer>=0&&msg==514){
 int id=hitOffer((short)b,(short)(b>>16)),k=offer;
 if(id==4){reason=!reason;born=GetTickCount()-250;drawOffer(250);return 0;}
 if(id<0)return 0;
 hideOffer();if(preview||current)return 0;
 if(id==5){
 quiet=375;cool[k]=1125;
 W *topics[]={L"关于组合两个常用应用，我想",L"关于整理阅读笔记，我想",L"关于工作和休息的安排，我想"};
 static W reply[4097];GetWindowTextW(input,reply,4097);
 if(!*reply)SetWindowTextW(input,topics[k]);
 showPanel(chat);SendMessageW(input,177,-1,-1);return 0;
 }
 feedback(k,id==2&&reason?3:id);savePrefs();
 if(!id){
 if(!k){
 proposePair(activity.prior,activity.app);
 }else if(k==1)MessageBoxW(win,L"选中一段文字，按 Alt + Shift + S，再点「总结」。确认前不会发送。",name,64);
 else quiet=750;
 }
 return 0;
 }
 return DefWindowProcW(hwnd,msg,a,b);
}
static void initOffer(H inst){
 Class c={0,bubbleProc,0,0,inst,0,LoadCursorW(0,(H)32512),0,0,L"HelixPulse12"};
 if(!RegisterClassW(&c))ExitProcess(6);
 bubbleDC=surface(&pixels12);
 bubble=CreateWindowExW(0x8080088,c.name,L"",0x80000000,0,0,344,152,0,0,inst,0);
 if(!bubble)ExitProcess(6);
 Preferences tmp;
 if(GetPrivateProfileStructW(L"Pulse12",L"Preferences",&tmp,sizeof tmp,stylePath)){
 prefs=tmp;for(int i=0;i<3;i++)prefs.weight[i]=clamp(prefs.weight[i],-2,2);
 }
}
static void presentOffer(int type,int demo){
 offer=type;preview=demo;reason=0;lastFrame=born=GetTickCount();
 anchor12=(Pt){clamp(cx-390>=work.x?cx-390:cx+46,work.x,work.r-344),clamp(top+14,work.y,work.b-152)};
 drawOffer(1);ShowWindow(bubble,8);SetTimer(win,42,33,0);
}
static void tickOffer(Pt p){
 if(offer<0)return;
 if(current||busy||hidden||pressed||!IsWindowVisible(win)){hideOffer();quiet=375;return;}
 int x=p.x-anchor12.x,y=p.y-anchor12.y;
 U now=GetTickCount(),age=now-born;
 if(x>=0&&y>=0&&x<344&&y<152&&age>225){if(now-lastFrame<100)born+=now-lastFrame;age=now-born;}
 lastFrame=now;hover=hitOffer(x,y);
 if(age>=8000){if(!preview)feedback(offer,4);hideOffer();return;}
 drawOffer(age);
}
#include "review14.h"
static void proactive(void){
 if(previewQueued&&!gateClosing){previewQueued=0;if(!current&&!hidden)presentOffer(0,1);return;}
 if(quiet>0)quiet--;
 for(int i=0;i<3;i++)if(cool[i]>0)cool[i]--;
 if(!prefs.enabled||offer>=0||current||busy||running||hidden||pressed||collecting||mode==2||launchScene>=0||!IsWindowVisible(win))return;
 U info[2]={8,0};if(!GetLastInputInfo(info))return;
 U idle=GetTickCount()-info[1];
 if(idle>=90000){zero(&activity,sizeof activity);return;}
 H fg=GetForegroundWindow();U pid=0;
 if(!fg||fg==GetShellWindow())return;
 Monitor mon={sizeof(Monitor)};Rect box;
 if(GetWindowRect(fg,&box)&&GetMonitorInfoW(MonitorFromWindow(fg,2),&mon)&&box.x<=mon.bounds.x&&box.y<=mon.bounds.y&&box.r>=mon.bounds.r&&box.b>=mon.bounds.b)return;
 GetWindowThreadProcessId(fg,&pid);if(!pid||pid==GetCurrentProcessId())return;
 H process=OpenProcess(0x1000,0,pid);if(!process)return;
 W app[512],title[256]={0};U len=512;
 int ok=QueryFullProcessImageNameW(process,0,app,&len);CloseHandle(process);
 if(!ok||len>=512)return;
 app[len]=0;
 if(prefs.titles)GetWindowTextW(fg,title,256);
 if(GetForegroundWindow()!=fg)return;
 static U lastSample;
 U now=GetTickCount();
 if(now-lastSample>90000)zero(&activity,sizeof activity);
 lastSample=now;
 sample(&activity,app,title);
 snapshot(app,activity.prior,title,now,activity.steady*4/5,activity.changes);
 pairTick(app,pid,fg);
 int k=suggest(&activity,idle);
 if(k==0&&((pathMatch(pair13.trigger,activity.app)&&pathMatch(pair13.target,activity.prior))||
 (pathMatch(pair13.trigger,activity.prior)&&pathMatch(pair13.target,activity.app))))k=-1;
 if(k>=0){question14[0]=0;if(!startReview(k,fg))presentOffer(k,0);}
}
static void pulseMenu(void){
 H owner=current==chat?chat:entry;
 H m=CreatePopupMenu();
 AppendMenuW(m,prefs.enabled?8:0,1,L"主动询问 · 本地应用和时长");
 AppendMenuW(m,prefs.titles?8:0,2,L"识别文档与浏览器窗口标题");
 AppendMenuW(m,prefs.focus?8:0,3,L"专注保护 · 操作停顿时再问");
 AppendMenuW(m,2048,0,0);
 AppendMenuW(m,aiSuggest?8:0,7,L"AI 判断询问时机 · 本次运行");
 AppendMenuW(m,0,4,L"预览询问气泡");
 AppendMenuW(m,0,5,L"重置建议偏好与冷却");
 W*types[]={L"应用组合",L"阅读笔记",L"休息提醒"};
 for(int i=0;i<3;i++){
 W s[80];copy(s,types[i]);append(s,prefs.off&(1<<i)?L"   · 已停用":prefs.weight[i]>0?L"   · 较积极":prefs.weight[i]<0?L"   · 较少":L"   · 标准");
 AppendMenuW(m,prefs.off&(1<<i)?0:8,10+i,s);
 }
 int a=popup(owner,m);
 if(!a)return;
 if(a==4){previewQueued=1;closePanel();return;}
 if(a==7){
 if(!prefs.enabled||!*secret){MessageBoxW(owner,L"请先启用主动询问，并配置 AI 连接。",name,64);return;}
 if(!aiSuggest&&MessageBoxW(owner,L"本次运行允许向当前接口发送候选事件类型、次数或时长及建议偏好，用于判断是否询问？不含程序名、标题、目录、聊天记录。每次请求可能计费，最多每十分钟一次。",name,36|256)!=6)return;
 aiSuggest=!aiSuggest;return;
 }
 if(a==1){
 if(!prefs.enabled&&MessageBoxW(owner,L"允许在本机观察前台程序路径、切换和使用时长？不保存活动明细，不上传。窗口标题需单独开启。",name,36)!=6)return;
 prefs.enabled=!prefs.enabled;
 if(!prefs.enabled){prefs.titles=0;if(forgetPair())zero(&pair13,sizeof pair13);else pair13.paused=1;}
 }
 if(a==2){
 if(!prefs.enabled){MessageBoxW(owner,L"请先开启主动询问。",name,64);return;}
 if(!prefs.titles&&MessageBoxW(owner,L"窗口标题可能含私人信息。仅本地暂存用于感知与活动预览，附给模型前另行确认。允许吗？",name,36)!=6)return;
 prefs.titles=!prefs.titles;
 }
 if(a==3)prefs.focus=!prefs.focus;
 if(a==5){prefs.off=quiet=0;zero(cool,sizeof cool);zero(prefs.weight,sizeof prefs.weight);}
 if(a>=10&&a<=12)prefs.off^=1<<(a-10);
 watchOn=prefs.enabled;includeTitle=prefs.titles;
 if(!watchOn)aiSuggest=0;
 zero(&lastExternal,sizeof lastExternal);localScene=-1;attachNext=0;
 zero(&activity,sizeof activity);savePrefs();
}
