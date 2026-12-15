
typedef struct{U type,id,item,action,state;H ctrl,dc;Rect box;I data;} Draw;
#include "smooth.h"

#include "workspace.h"
extern H CreateSolidBrush(U),CreateRoundRectRgn(int,int,int,int,int,int);
extern int SetWindowRgn(H,H,int),SetWindowPos(H,H,int,int,int,int,U),SetBkColor(H,U),GetWindowTextLengthW(H),RoundRect(H,int,int,int,int,int,int),SetLayeredWindowAttributes(H,U,unsigned char,U);
extern short GetKeyState(int);
extern H GetStockObject(int);
extern U SetDCBrushColor(H,U);
static H dark,fieldBrush,heading,current;
#include "import.h"
#include "nexus.h"
#include "conversation.h"
static W newKey[512],newAddr[512],newModel[128],temp[4097];
#include "vault.h"
static int pending,opacity;
static H glassButton;
static I fadeStart;
static W*glassLabel(void){return glass==1?L"背景  ·  轻透":glass==2?L"背景  ·  实色":L"背景  ·  柔透";}
static void note(W*s){
 int wide=length(s)>9;
 ShowWindow(heading,wide?0:8);SetWindowPos(status,0,wide?79:208,9,wide?218:93,24,0x14);
 SetWindowTextW(status,s);
}


static void refresh(void){
 inFlight=running&&!assessing&&!testing&&pending==scene;
 ensureChat(here);turns=here->messages;count=here->turnCount;transcript();
 SetWindowTextW(heading,here->p.title);
 SetWindowTextW(sendBtn,secret[0]?L"↑":L"连接");
 note(assessing?L"判断中…":running?L"生成中…":attachNext?L"已选上下文":*pinned14?L"目录共享中":L"");
}
#include "sense.h"
static void pickScene(int n){
 if(!autoMove){if(sensing&&scene!=n)locked=1;previous=-1;}
 resetSense();
 if(n<0||n>=quantity)return;
 if(scene>=0)GetWindowTextW(input,here->draft,4097);
 if(scene!=n){zero(pinned14,sizeof pinned14);localScene=-1;attachNext=0;zero(&lastExternal,sizeof lastExternal);}
 scene=n;offset=scene/3*3;SetWindowTextW(input,here->draft);refresh();cached=-100;render();save();
}
static H child(H,W*,int,int,int,int,int,int);
static H makePane(H,int,W*);
#include "ask.h"
#include "entry.h"
static int resumeAsk;
static H closingPane;
static void endFade(void){
 if(closingPane){ShowWindow(closingPane,0);EnableWindow(closingPane,1);closingPane=0;}
}
static void foldGate(void){
 if(!gateClosing)return;
 if(closingPane){
 I stamp;QueryPerformanceCounter(&stamp);
 int ms=(int)((stamp-fadeStart)*1000/freq);
 if(ms<90){SetLayeredWindowAttributes(closingPane,PANEL_KEY,255-smooth13(ms,90),3);return;}
 endFade();start13(0);
 }
 if(advance13()||current){
 KillTimer(win,43);gateClosing=0;
 if(!current){unfold=spread=0;render();ShowWindow(backing,0);if(!hidden)ShowWindow(win,8);}
 return;
 }
 draw13(playhead);
}
static void closePanel(void){
 int fold=(current==entry||current==chat)&&playhead>0;
 if(current==settings){SetWindowTextW(token,L"");zero(newKey,sizeof newKey);}
 if(current==entry){GetWindowTextW(need,here->intent,4097);if(lookupMode)lookupShow(0);}
 attachNext=0;localScene=-1;
 clearAsk();resumeAsk=0;
 if(current==space||current==picker)freeDraft();
 if(current){
 KillTimer(current,8);
 if(fold&&opacity==255){closingPane=current;EnableWindow(current,0);}
 else ShowWindow(current,0);
 current=0;
 }
 if(fold&&SetTimer(win,43,15,0)){start13(0);gateClosing=1;return;}
 endFade();ShowWindow(backing,0);ShowWindow(win,8);animate(0);
}
static void showPanel(H dlg){
 int connected=current==entry||current==chat||gateClosing;
 if(gateClosing){endFade();KillTimer(win,43);gateClosing=0;}
 if(current==settings){SetWindowTextW(token,L"");zero(newKey,sizeof newKey);}
 if(current==entry){GetWindowTextW(need,here->intent,4097);if(lookupMode)lookupShow(0);}
 if(current&&current!=dlg){KillTimer(current,8);ShowWindow(current,0);}
 int first=!current;current=dlg;hidden=0;animate(0);render();ShowWindow(win,dlg==entry||dlg==chat?0:8);
 int height=dlg==entry?72:dlg==chat?chatHeight:dlg==settings?442:480;
 int x=clamp(cx-460>=work.x?cx-460:cx+40,work.x,work.r-420),y=clamp(top+90-height/2,work.y,work.b-height);
 opacity=first?68:255;
 if(dlg==entry||dlg==chat){
 position13();x=gateX;y=dlg==entry?gateY:chatY;
 if(!connected)playhead=first?0:480;
 start13(dlg==entry?480:750);playheadForButtons=playhead;draw13(playhead);ShowWindow(backing,8);opacity=0;
 }else background(x,y,height,opacity);
 SetWindowPos(dlg,(H)-1,x+9,y+9,402,height-18,0x10);
 if(dlg==entry)populate();else if(dlg==lgHub)hubRefresh();
 else if(dlg==hub)SetWindowTextW(hubName,here->p.title);
 else if(dlg==settings){wantStore=stored;storageLabel();SetWindowTextW(addr,endpoint);SetWindowTextW(modelEdit,model);SetWindowTextW(token,secret);}
 else if(dlg==chat)refresh();
 QueryPerformanceCounter(&fadeStart);SetLayeredWindowAttributes(dlg,PANEL_KEY,opacity,3);ShowWindow(dlg,5);
 SetForegroundWindow(dlg);SetFocus(dlg==entry?need:dlg==chat?input:dlg==space?spaceName:dlg==persona?roleName:dlg==settings?addr:dlg==askPane?askText:dlg);SetTimer(dlg,8,15,0);
}
static void backHome(void){showPanel(entry);}
static void goBack(void){
 if(current==askPane){clearAsk();if(askReturn)showPanel(lgHub);else backHome();return;}
 if(current==lgHub){
 if(resumeAsk&&permitted(here,LG_ASK,0)){resumeAsk=0;showPanel(askPane);
 for(int j=1;j<3;j++)EnableWindow(askButtons[j],permitted(here,LG_ASK,LG_WEB));}
 else{resumeAsk=0;showPanel(hub);}return;}
 if(current==picker){showPanel(space);return;}
 if(current==space){freeDraft();showPanel(hub);}
 else if(current==settings||current==persona)showPanel(returnChat?chat:hub);
 else if(current==hub)backHome();else closePanel();
}
static void enable(int on){
 EnableWindow(sendBtn,on);EnableWindow(apply,on);EnableWindow(testButton,on);
}
#include "share14.h"
static H attachButton;
static void resizeChat14(void){
 chatHeight=chatHeight==332?clamp(work.b-work.y,332,472):332;
 int delta=chatHeight-332;
 position13();
 SetWindowPos(chat,(H)-1,gateX+9,chatY+9,402,chatHeight-18,0x10);
 SetWindowPos(history,0,12,43,378,195+delta,0x14);
 SetWindowPos(input,0,73,265+delta,207,42,0x14);
 SetWindowPos(attachButton,0,288,265+delta,40,40,0x14);
 SetWindowPos(sendBtn,0,336,265+delta,52,40,0x14);
 draw13(750);SetFocus(input);
}
static void sendQuestion(void){
 if(running){note(assessing?L"判断中，请稍候":L"回答中…");return;}
 GetWindowTextW(input,prompt,4097);
 if(!*skip(prompt)){SetFocus(input);return;}
 zero(attached,sizeof attached);
 if(!prepare14())return;
 if(!secret[0]){returnChat=1;showPanel(settings);return;}
 buildContext(here);
 int prepared=split(endpoint)&&(*attached?composeExtra(attached):compose());
 zero(attached,sizeof attached);
 if(!prepared){note(L"请检查接口地址或缩短消息。");return;}
 copy(headers,L"Content-Type: application/json\r\nAuthorization: Bearer ");
 copy(headers+length(headers),secret);copy(headers+length(headers),L"\r\n");
 localScene=-1;liveCount=0;live[0]=0;pending=scene;running=1;SetTimer(win,6,85,0);enable(0);note(L"正在等待回答 …");
 H thread=CreateThread(0,0,worker,0,0,0);
 if(thread){
 CloseHandle(thread);SetWindowTextW(input,L"");refresh();SetFocus(input);
 }else{KillTimer(win,6);running=0;enable(1);note(L"无法启动请求。");}
}
static void finish(void){
 running=0;KillTimer(win,6);flash=failure?2:1;SetTimer(win,3,1600,0);render();enable(1);
 zero(headers,sizeof headers);
 if(assessing){flash=0;finishReview();return;}
 if(testing){
 testing=0;
 MessageBoxW(current?current:win,failure?failure:L"连接成功，模型已返回文本。测试未写入对话，请另行保存设置。",L"Helix  ·  连接测试",failure?48:64);
 return;
 }
 if(!failure){
 Space*s=spaces[pending];turns=s->messages;count=s->turnCount;remember();s->turnCount=count;save();
 }else{
 if(pending==scene&&!GetWindowTextLengthW(input))SetWindowTextW(input,prompt);
 else if(pending!=scene&&!spaces[pending]->draft[0])copy(spaces[pending]->draft,prompt);
 if(pending==scene&&liveCount){paintDelta();inFlight=0;note(L"响应中断，部分回答未存档");return;}
 }
 refresh();if(failure)note(failure);
}
static void configure(int action){
 int disconnect=action==1;
 if(running){MessageBoxW(settings,L"请等待当前请求完成。",name,64);return;}
 GetWindowTextW(addr,newAddr,512);GetWindowTextW(modelEdit,newModel,128);GetWindowTextW(token,newKey,512);
 if(disconnect)newKey[0]=0;
 else{
 int ok=split(newAddr)&&*newModel&&*newKey;
 for(W*p=newKey;*p;p++)if(*p<=32||*p>=127)ok=0;
 if(!ok){MessageBoxW(settings,L"请填写 HTTPS 完整地址、模型及密钥。地址使用默认端口，不带查询参数。",name,48);return;}
 if(secret[0]&&!same(endpoint,newAddr)&&same(secret,newKey)){MessageBoxW(settings,L"更换地址前请先断开旧连接，再填入新密钥。",name,48);return;}
 }
 if(action==2){
 if(MessageBoxW(settings,L"将向所填地址发送密钥与一条测试消息，可能产生费用。不会发送对话记录。继续吗？",name,36)!=6)return;
 probeBody(newModel);
 copy(headers,L"Content-Type: application/json\r\nAuthorization: Bearer ");append(headers,newKey);append(headers,L"\r\n");
 zero(newKey,sizeof newKey);testing=running=1;enable(0);
 H thread=CreateThread(0,0,worker,0,0,0);
 if(thread)CloseHandle(thread);
 else{testing=running=0;enable(1);zero(headers,sizeof headers);MessageBoxW(settings,L"无法启动连接测试。",name,48);}
 return;
 }
 int change=!disconnect&&!same(endpoint,newAddr);
 if(change){
 int any=0;for(int i=0;i<quantity;i++)any|=spaces[i]->turnCount;
 if(any&&MessageBoxW(settings,L"更换服务地址会清空所有对话，以免将旧记录发往其他服务。继续吗？",name,36)!=6)return;
 }
 int rememberKey=!disconnect&&wantStore;
 if((stored||rememberKey||disconnect)&&!updateVault(rememberKey)){MessageBoxW(settings,L"无法更新 Windows 凭据，请检查凭据管理器。设置未更改。",name,48);return;}
 stored=rememberKey;aiSuggest=0;zero(pinned14,sizeof pinned14);
 if(change){
 for(int i=0;i<quantity;i++)spaces[i]->turnCount=0;
 save();
 }
 if(!disconnect){
 copy(endpoint,newAddr);copy(model,newModel);
 save();
 }
 zero(secret,sizeof secret);copy(secret,newKey);zero(newKey,sizeof newKey);SetWindowTextW(token,L"");showPanel(returnChat?chat:hub);
}
static void web(int n){
 if(GetWindowTextLengthW(input)>0){SendMessageW(input,177,0,-1);SendMessageW(input,0x301,0,0);SendMessageW(input,177,-1,-1);}
 if(ShellExecuteW(chat,L"open",aiSites[n-12],0,0,1)<=32)note(L"无法打开浏览器。");
 else note(L"请在网页中粘贴并确认发送。");
}
#include "dispatch.h"
static I dialog(H hwnd,U msg,I a,I b){
 if(msg==522&&hwnd==chat){SendMessageW(history,182,0,(short)(a>>16)>0?-3:3);return 0;}
 if(msg==563){dropResources((H)a);return 0;}
 if(msg==273&&hwnd==picker){
 if((H)b==filter&&(a>>16)==768){filterOptions();return 0;}
 if((H)b==choices&&(a>>16)==1&&!filtering){collect();showCount();return 0;}
 }
 if(msg==0x8021){
 if(!assessing&&!testing&&running&&a==liveCount&&b>a&&b<LIMIT){
 move(live+a,answer+a,(b-a)*2);liveCount=b;live[b]=0;
 if(inFlight&&a==0){note(L"正在回答…");paintDelta();}
 }
 return 0;}
 if(msg==0x8020){finish();return 0;}
 if(msg==275&&a==8){if((hwnd==entry||hwnd==chat)&&current==hwnd){gateFrame();return 0;}if(hwnd!=current||opacity==255){KillTimer(hwnd,8);return 0;}
 I now;QueryPerformanceCounter(&now);opacity=curve(68,255,(int)((now-fadeStart)*1000/freq),205);
 presentPanel(opacity);SetLayeredWindowAttributes(hwnd,PANEL_KEY,opacity,3);if(opacity==255)KillTimer(hwnd,8);return 0;}
 if(msg==16){goBack();return 0;}
 if(msg==307||msg==312||msg==308){
 if((H)b==input){SetBkColor((H)a,0x291b15);SetTextColor((H)a,0xfff4ef);return (I)gateBrush;}
 if((H)b==need){
 int empty=!GetWindowTextLengthW(need);
 SetBkColor((H)a,empty?PANEL_KEY:0x291b15);SetTextColor((H)a,0xfff4ef);
 return (I)(empty?dark:gateBrush);
 }
 int edit=msg==308||msg==307||(H)b==history;
 SetTextColor((H)a,((H)b==status)?0xdec6ad:0xfff4ef);SetBkColor((H)a,edit?0x392b27:0x211915);return (I)(edit?fieldBrush:dark);
 }
 if(msg==43&&hwnd==space&&((Draw*)b)->id>=190&&((Draw*)b)->id<=193)return paintCard((Draw*)b);
 if(msg==43&&hwnd==entry&&gateIndex(((Draw*)b)->id)>=0)return gateButton((Draw*)b);
 if(msg==43)return drawButton((Draw*)b);
 if(msg==522&&hwnd==space){page141((short)(a>>16)>0?-1:1);return 0;}
 if(msg==273&&hwnd==entry&&(a>>16)==768&&lookupMode){lookupShow(0);return 0;}
 if(msg==273&&!(a>>16)){
 switch(a){
 case 158:{
 glass=(glass+1)%3;SetWindowTextW(glassButton,glassLabel());
 background(panelOrigin.x,panelOrigin.y,panelSize.y,255);
 if(!WritePrivateProfileStructW(L"Strand",L"Glass",&glass,sizeof glass,stylePath))
 MessageBoxW(hub,L"无法保存外观，本次使用仍然有效。",name,48);
 break;}
 case 159:if(previous>=0){GetWindowTextW(need,here->intent,4097);pickScene(previous);populate();}else swapSpace();break;
 case 176:pairSettings();break;
 case 190:case 191:case 192:case 193:{
 int index=first141+a-190;if(index<editor.size){getFields();listItems(index);expandOptions(1);}break;}
 case 194:page141(-1);break;case 195:page141(1);break;
 case 181:case 182:{
 if(a==181&&lookupMode==2){choose141();break;}
 GetWindowTextW(need,temp,4097);W*query141=openName(temp);
 draft(0,0);if(current!=space)break;
 if(a==181){openSource(0);if(query141)SetWindowTextW(filter,query141);}
 else chooseImport();
 break;}
 case 174:draft(0,0);if(current==space)chooseImport();break;
 case 173:pulseMenu();break;case 150:swapSpace();break;
 case 151:gateMenu();break;case 170:showPanel(hub);break;
 case 152:closePanel();break;
 case 153:submitNeed();break;
 case 154:if(!here->size&&!here->session){draft(0,0);break;}closePanel();launch();break;
 case 155:closePanel();SetForegroundWindow(win);animate(2);break;
 case 156:beginAsk(0);break;
 case 157:showPanel(chat);break;
 case 109:showPanel(lgHub);break;
 case 110:case 111:case 112:case 113:toggleGrant(a-110);break;
 case 114:if(resumeAsk)goBack();else beginAsk(1);break;
 case 115:resumeAsk=1;showPanel(lgHub);break;
 case 120:case 121:case 122:case 123:selectTask(a-120);break;
 case 124:case 125:case 126:handoff(a-124);break;
 case 178:resizeChat14();break;
 case 177:contextMenu14();break;
 case 60:{
 H m=CreatePopupMenu();AppendMenuW(m,0,178,chatHeight==332?L"展开阅读":L"恢复紧凑视图");AppendMenuW(m,0,177,L"本次上下文…");AppendMenuW(m,0,16,L"交流偏好与记忆");AppendMenuW(m,0,10,L"AI 连接设置");AppendMenuW(m,0,14,L"复制问题并打开 ChatGPT");AppendMenuW(m,0,15,L"复制问题并打开 Gemini");AppendMenuW(m,0,13,L"清空对话");
 int id=popup(chat,m);if(id)PostMessageW(chat,273,id,0);break;}
 case 10:returnChat=1;showPanel(settings);break;
 case 11:case 23:closePanel();break;
 case 12:sendQuestion();break;
 case 13:if(!running&&MessageBoxW(chat,L"清空本空间对话？",name,36)==6){here->turnCount=0;localScene=-1;refresh();save();}break;
 case 14:case 15:web(a-2);break;
 case 16:returnChat=1;editPersona();break;
 case 17:keep=!keep;SetWindowTextW(keepBtn,keep?L"本地记忆 · 开":L"本地记忆 · 关");break;
 case 18:commitRole();break;
 case 20:case 30:goBack();break;
 case 171:wantStore=!wantStore;storageLabel();break;
 case 172:configure(2);break;
 case 21:case 22:configure(a==21);break;
 case 32:zero(pinned14,sizeof pinned14);commit();break;
 case 33:chooseImport();break;
 case 70:showPanel(space);break;
 case 71:importChosen();break;
 case 72:expandOptions(!expanded);break;
 case 73:pasteResources();break;
 case 74:openSource(0);break;
 case 75:openSource(1);break;
 case 34:browse();break;
 case 35:case 38:case 39:editItem(a);break;
 case 40:bindSelected();break;
 case 41:openSource(2);break;
 case 50:case 51:case 52:case 53:draft(a-50,0);break;
 case 54:returnChat=0;showPanel(settings);break;
 case 55:dropSpace();break;
 case 56:backHome();break;
 case 57:showPanel(chat);break;
 case 58:returnChat=0;editPersona();break;
 }
 return 0;
 }
 return DefWindowProcW(hwnd,msg,a,b);
}
static H child(H parent,W*title,int id,int x,int y,int width,int height,int limit){
 int edit=limit!=0;
 U style=0x50000000|(edit?0x10000|(limit>4096?(parent==chat?0x1044:0x201044):128)|(limit==-1?32:0)|(limit==CAP?0x800:0):id?0x1000b:0x280);
 H c=CreateWindowExW(0,edit?L"EDIT":id?L"BUTTON":L"STATIC",title,style,x-9,y-9,width,height,parent,(H)(I)id,GetModuleHandleW(0),0);
 if(!c)ExitProcess(4);
 SendMessageW(c,48,(I)(!id&&!edit&&y==14?bold:small),0);
 if(edit){SendMessageW(c,197,limit==-1?511:limit,0);SendMessageW(c,211,3,0x00090009);}
 return c;
}
static H makePane(H inst,int height,W*cls){
 Class c={0,dialog,0,0,inst,0,LoadCursorW(0,(H)32512),dark,0,cls};
 if(!RegisterClassW(&c))ExitProcess(3);
 H dlg=CreateWindowExW(0x80088,cls,cls,0x82000000,0,0,402,height-18,backing,0,inst,0);
 if(!dlg)ExitProcess(3);
 return dlg;
}
static void buildDialogs(H inst){
 dark=CreateSolidBrush(0x211915);fieldBrush=CreateSolidBrush(0x392b27);
 initLayers(inst);buildEntry(inst);ligaseControls(inst);
 hub=makePane(inst,480,L"HelixHub06");space=makePane(inst,480,L"HelixEditor06");persona=makePane(inst,480,L"HelixRole06");
 child(hub,L"设置",0,20,14,200,30,0);child(hub,L"返回",56,332,14,70,30,0);
 child(hub,L"当前空间",0,20,60,85,26,0);hubName=child(hub,L"",0,112,60,284,26,0);
 child(hub,L"编辑资源与窗口布局",50,18,94,264,42,0);child(hub,L"复制",53,291,94,111,42,0);
 child(hub,L"新建工作空间",0,20,157,200,26,0);
 child(hub,L"＋  空白空间",51,18,191,186,44,0);child(hub,L"从当前桌面创建",52,214,191,188,44,0);
 child(hub,L"材料处理与网页权限",109,18,244,384,38,0);
 child(hub,L"AI 与记忆",0,20,289,250,25,0);
 child(hub,L"AI 连接",54,18,324,186,42,0);child(hub,L"本空间人设与记忆",58,214,324,188,42,0);
 child(hub,L"删除当前空间",55,18,409,168,38,0);glassButton=child(hub,glassLabel(),158,214,409,188,38,0);
 picker=makePane(inst,480,L"HelixImport07");
 sourceHeader=child(picker,L"",0,18,14,287,31,0);child(picker,L"返回",70,330,14,72,31,0);
 child(picker,L"搜索",0,18,58,52,30,0);filter=child(picker,L"",0,72,58,330,30,511);
 choices=CreateWindowExW(0,L"LISTBOX",L"",0x50210149,9,94,384,255,picker,(H)101,inst,0);
 if(!choices)ExitProcess(6);
 SendMessageW(choices,48,(I)small,0);
 summary=child(picker,L"",0,18,369,384,29,0);
 child(picker,L"加入草稿",71,18,412,384,44,0);
 editorTitle=child(space,L"",0,18,14,270,30,0);child(space,L"取消",30,337,14,65,30,0);
 child(space,L"名称",0,20,54,54,25,0);spaceName=child(space,L"",0,80,51,322,28,47);
 spaceInfo=child(space,L"资源",0,20,92,135,28,0);
 prev141=child(space,L"‹",194,163,87,36,31,0);next141=child(space,L"›",195,206,87,36,31,0);
 child(space,L"＋ 添加资源",33,252,87,150,31,0);
 empty141=child(space,L"拖入文件或点击「添加资源」开始",0,60,192,295,30,0);
 for(int k=0;k<4;k++)rows141[k]=child(space,L"",190+k,18,125+k*41,384,37,0);
 advanced=child(space,L"",72,18,292,250,31,0);
 remove141=child(space,L"移除",35,279,292,123,31,0);
 quickHint=child(space,L"选择资源后可调整启动、布局和 AI 权限",0,20,355,380,26,0);
 details[0]=itemName=child(space,L"",0,58,330,105,25,79);
 details[1]=itemPath=child(space,L"",0,208,330,133,25,511);
 details[2]=child(space,L"浏览",34,346,328,56,28,0);
 details[3]=child(space,L"用途",0,19,362,50,25,0);
 details[4]=itemAbility=child(space,L"",0,70,360,332,25,191);
 details[5]=autoBtn=child(space,L"",38,18,390,137,31,0);
 details[6]=shareBtn=child(space,L"",39,161,390,127,31,0);
 details[7]=bindBtn=child(space,L"",40,294,390,108,31,0);
 details[8]=child(space,L"名称",0,18,330,38,25,0);details[9]=child(space,L"路径",0,169,330,38,25,0);
 child(space,L"保存工作空间",32,18,428,384,38,0);
 chat=makePane(inst,332,chatClass);settings=makePane(inst,442,settingsClass);
 child(chat,L"Helix",0,21,14,70,29,0);
 heading=child(chat,L"",0,101,18,114,24,0);
 status=child(chat,L"",0,217,18,93,24,0);
 child(chat,L"···",60,316,13,41,32,0);child(chat,L"×",11,363,13,38,32,0);
 if(LoadLibraryW(L"Msftedit.dll")){
 history=CreateWindowExW(0,L"RICHEDIT50W",L"",0x50010844,12,43,378,195,chat,0,inst,0);
 if(history){richMode=1;SendMessageW(history,0x443,0,0x251914);SendMessageW(history,0x435,0,CAP*2);}
 }
 if(!history)history=child(chat,L"",0,21,52,378,195,CAP);
 SendMessageW(history,197,CAP*2-1,0);
 input=child(chat,L"",0,82,274,207,42,4097);SendMessageW(input,197,4096,0);
 attachButton=child(chat,L"＋",177,297,274,40,40,0);
 sendBtn=child(chat,L"↑",12,345,274,52,40,0);
 child(persona,L"交流偏好与记忆",0,20,14,270,32,0);child(persona,L"取消",20,334,14,68,32,0);
 child(persona,L"专业偏好",0,18,57,384,25,0);roleName=child(persona,L"",0,18,87,384,28,47);
 child(persona,L"对话指令",0,18,129,384,26,0);roleText=child(persona,L"",0,18,160,384,145,4097);SendMessageW(roleText,197,2047,0);
 keepBtn=child(persona,L"",17,18,320,154,37,0);child(persona,L"仅保存最近四轮问答",0,185,320,217,37,0);
 child(persona,L"关闭后仅本次运行可用。可在对话菜单清空。",0,18,367,384,30,0);
 child(persona,L"保存偏好",18,18,412,384,44,0);
 child(settings,L"AI 连接设置",0,20,14,200,30,0);child(settings,L"返回",20,300,14,60,30,0);child(settings,L"×",23,368,14,34,30,0);
 child(settings,L"完整 HTTPS 地址   ·   Chat Completions",0,18,52,384,26,0);
 addr=child(settings,L"",0,18,81,384,28,511);
 child(settings,L"模型 ID",0,18,118,384,26,0);modelEdit=child(settings,L"",0,18,146,384,28,127);
 child(settings,L"API 密钥   ·   默认仅本次运行",0,18,185,384,26,0);token=child(settings,L"",0,18,215,384,28,-1);
 rememberButton=child(settings,L"",171,18,258,184,38,0);
 testButton=child(settings,L"测试连接",172,214,258,188,38,0);
 child(settings,L"记住后保存在 Windows 凭据管理器。",0,18,310,384,24,0);
 child(settings,L"断开将删除凭据。API 可能另行计费。",0,18,337,384,24,0);
 child(settings,L"断开连接",21,18,376,130,42,0);
 apply=child(settings,L"保存连接",22,158,376,244,42,0);refresh();
}
