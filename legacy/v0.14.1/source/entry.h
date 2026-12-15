static H entry,need;
static H lookupHint,lookupAction,lookupPlus;
static int lookupMode;
static void lookupFrame(void);
static void pulseMenu(void);
static void swapSpace(void);
static int refersBack(W*s){
 return !*s||same(s,L"一下")||same(s,L"一下。")||same(s,L"这段")||same(s,L"这段话")||same(s,L"一下这段");
}
static int routeNeed(W*s,W**body){
 W*verbs[]={L"解释",L"翻译",L"总结"};
 s=skip(s);
 if(same(s,L"准备工作环境")||same(s,L"启动工作空间"))return 3;
 if(s[0]==L'帮'&&s[1]==L'我')s=skip(s+2);
 for(int i=0;i<3;i++)if(s[0]==verbs[i][0]&&s[1]==verbs[i][1]){
 s=skip(s+2);if(*s==L'：'||*s==':')s=skip(s+1);*body=s;return i;}
 return -1;
}
static void populate(void){SetWindowTextW(need,here->intent);}
#include "ribbon.h"
// Native buttons capture the pointer and generate BN_CLICKED. Use the
// rendered pixels as each button's face, without keying out hit areas.
static I gateButton(Draw*d){
 int k=gateIndex(d->id);
 if(k<0)return 0;
 GateAction*g=gateActions+k;
 int width=g->width;
 GdiFlush();
 for(int y=0;y<48;y++)for(int x=0;x<width;x++){
 int dx=2*x-width,dy=2*y-48,dist=dx*dx+dy*dy;
 U pixel=backBits[(y+12)*420+g->x+x];
 if((pixel>>24)<100||playheadForButtons<480){buttonBits[y*420+x]=0x151921;continue;}
 U c=pixel&0xffffff;
 if(dist<1500&&(d->state&1))c=mix(c,0x060c18,90);
 if(dist>1570&&dist<1720&&(d->state&16))c=0x9bf1ec;
 if(c==0x151921)c++;
 buttonBits[y*420+x]=c;
 }
 BitBlt(d->dc,0,0,width,48,buttonDC,0,0,0xcc0020);
 return 1;
}
static void buildEntry(H inst){
 entry=makePane(inst,72,L"HelixGate013");
 gateBrush=CreateSolidBrush(0x291b15);
 need=child(entry,L"",0,82,26,189,23,4096);
 SendMessageW(need,197,4096,0);
 H font=CreateFontW(-16,0,0,0,400,0,0,0,1,0,0,5,0,L"Microsoft YaHei UI");
 SendMessageW(need,48,(I)font,0);
 for(int k=0;k<4;k++){
 GateAction*g=gateActions+k;
 g->handle=child(entry,g->caption,g->id,g->x,12,g->width,48,0);
 }
 lookupHint=child(entry,L"",0,18,88,189,26,0);
 lookupAction=child(entry,L"搜索应用",181,212,83,96,33,0);
 lookupPlus=child(entry,L"添加",182,316,83,84,33,0);
 ShowWindow(lookupHint,0);ShowWindow(lookupAction,0);ShowWindow(lookupPlus,0);
 DragAcceptFiles(backing,1);DragAcceptFiles(entry,1);
}
static I gateMouse(H hwnd,U msg,I a,I b){
 if(entry&&current==entry){
 if(msg==33)return 3;
 if(msg==563){dropResources((H)a);return 0;}
 if(msg==514){
 int id=gateHit((short)b,(short)(b>>16));
 if(id==175)SetFocus(need);
 else if(id>0)PostMessageW(entry,273,id,0);
 return 0;}
 }
 if(msg==563){DragFinish((H)a);return 0;}
 return DefWindowProcW(hwnd,msg,a,b);
}
#include "turn.h"
static void lookupFrame(void){
 if(!lookupMode)return;
 int y=clamp(gateY,work.y,work.b-128);
 panelOrigin.y=y;panelSize.y=128;
 for(int j=72;j<128;j++)for(int x=0;x<420;x++)backBits[j*420+x]=edge(x,j-72,56);
 presentPanel(255);
}
static void lookupShow(int mode){
 lookupMode=mode;
 if(mode){
 W *hints[]={L"",L"没找到，可在本机搜索",L"有多个同名资源",L"打开失败，请检查资源"};
 SetWindowTextW(lookupHint,hints[mode]);SetWindowTextW(lookupAction,mode==2?L"选择资源":L"搜索应用");
 }
 ShowWindow(lookupHint,mode?8:0);ShowWindow(lookupAction,mode?8:0);ShowWindow(lookupPlus,mode?8:0);
 if(current==entry){
 int y=mode?clamp(gateY,work.y,work.b-128):gateY;
 SetWindowPos(entry,(H)-1,gateX+9,y+9,402,mode?110:54,0x10);
 if(mode)lookupFrame();else draw13(playhead);
 }
}
static void pairSettings(void);
static void gateMenu(void){
 H m=CreatePopupMenu();
 AppendMenuW(m,0,173,L"感知与主动询问…");
 AppendMenuW(m,0,176,L"应用配对与代做…");
 AppendMenuW(m,0,54,L"AI 连接设置");
 copy(line,L"工作空间   ·   ");append(line,here->p.title);
 AppendMenuW(m,0,150,line);
 AppendMenuW(m,2048,0,0);
 AppendMenuW(m,0,157,here->turnCount||here->draft[0]?L"继续对话":L"开始对话");
 if(permitted(here,LG_ASK,LG_PIN))AppendMenuW(m,0,156,L"处理材料");
 AppendMenuW(m,0,154,here->session?L"结束当前工作":here->size?L"准备工作环境":L"添加资源");
 AppendMenuW(m,0,155,L"空间资源");
 AppendMenuW(m,0,170,L"设置");
 AppendMenuW(m,2048,0,0);AppendMenuW(m,0,152,L"收起    Esc");
 int id=popup(entry,m);if(id)PostMessageW(entry,273,id,0);
}
