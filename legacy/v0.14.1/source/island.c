// Windows x64, Unicode. All handles have pointer width.
typedef unsigned short W;
typedef unsigned U;
typedef long long I;
typedef void* H;
typedef struct{int x,y;} Pt;
typedef struct{int x,y,r,b;} Rect;
typedef struct{U style;I (*proc)(H,U,I,I);int a,b;H inst,icon,cursor,bg;W *menu,*name;} Class;
typedef struct{U size;H hwnd;U id,flags,msg;H icon;W tip[128];unsigned char rest[680];} Tray;
typedef struct{U size;H owner,instance;W *filter,*custom;U cap,index;W *file;U len;W *title;U length;W *dir,*caption;U flags;W off,ext;H tail[6];} Picker;
_Static_assert(sizeof(Tray)==976 && sizeof(Picker)==152 && sizeof(Class)==72,"ABI");
// DLL ADVAPI32 CredReadW CredWriteW CredFree CredDeleteW
// DLL KERNEL32 LoadLibraryW GetLastError GetTickCount GlobalAlloc GlobalFree CopyFileW GlobalLock GlobalUnlock GlobalSize FindFirstFileW FindNextFileW FindClose GetProcessTimes GetSystemTimeAsFileTime GetProcessId WaitForSingleObject GetProcessHeap HeapAlloc HeapReAlloc HeapFree LocalFree ReadFile MoveFileExW DeleteFileW GetFileSizeEx GetPrivateProfileStructW WritePrivateProfileStructW OpenProcess QueryFullProcessImageNameW GetCurrentProcessId GetFileAttributesW CreateThread QueryPerformanceCounter QueryPerformanceFrequency WideCharToMultiByte MultiByteToWideChar CreateFileW WriteFile CloseHandle GetModuleHandleW ExitProcess GetEnvironmentVariableW GetPrivateProfileIntW GetPrivateProfileStringW WritePrivateProfileStringW
extern H CreateFileW(W*,U,U,H,U,U,H);extern int WriteFile(H,H,U,U*,H),CloseHandle(H);
extern H GetModuleHandleW(H);extern void ExitProcess(U);
extern U GetEnvironmentVariableW(W*,W*,U),GetPrivateProfileIntW(W*,W*,U,W*),GetPrivateProfileStringW(W*,W*,W*,W*,U,W*);
extern int WritePrivateProfileStringW(W*,W*,W*,W*);
extern H GetForegroundWindow(void),GetShellWindow(void);
// DLL USER32 GetLastInputInfo GetForegroundWindow GetShellWindow EmptyClipboard SetClipboardData GetFocus OpenClipboard CloseClipboard GetClipboardData SetPropW GetPropW RemovePropW DrawIconEx DestroyIcon InvalidateRect EnumWindows GetWindowThreadProcessId GetWindowRect GetWindowLongW GetWindow IsIconic IsZoomed ShowWindowAsync MonitorFromWindow GetMonitorInfoW MonitorFromPoint SendMessageW SetFocus GetKeyState SetWindowTextW GetWindowTextW EnableWindow IsDialogMessageW IsWindowVisible SetWindowRgn SetWindowPos GetWindowTextLengthW SetLayeredWindowAttributes RegisterClassW CreateWindowExW DefWindowProcW GetMessageW TranslateMessage DispatchMessageW LoadIconW LoadCursorW SetTimer KillTimer GetCursorPos SetCapture ReleaseCapture UpdateLayeredWindow SetForegroundWindow ShowWindow RegisterHotKey CreatePopupMenu AppendMenuW TrackPopupMenu DestroyMenu MessageBoxW DrawTextW SystemParametersInfoW FindWindowW PostMessageW RegisterWindowMessageW
extern W RegisterClassW(Class*);extern H CreateWindowExW(U,W*,W*,U,int,int,int,int,H,H,H,H);
extern I DefWindowProcW(H,U,I,I),DispatchMessageW(H),SetTimer(H,I,U,H);
extern H LoadIconW(H,H),LoadCursorW(H,H),SetCapture(H),CreatePopupMenu(void),FindWindowW(W*,W*);
extern U RegisterWindowMessageW(W*);
extern int GetMessageW(H,H,U,U),TranslateMessage(H),KillTimer(H,I),GetCursorPos(Pt*),ReleaseCapture(void),UpdateLayeredWindow(H,H,Pt*,Pt*,H,Pt*,U,H,U),SetForegroundWindow(H),ShowWindow(H,int),RegisterHotKey(H,int,U,U),AppendMenuW(H,U,I,W*),TrackPopupMenu(H,U,int,int,int,H,H),DestroyMenu(H),MessageBoxW(H,W*,W*,U),DrawTextW(H,W*,int,Rect*,U),SystemParametersInfoW(U,U,H,U),PostMessageW(H,U,I,I);
// DLL GDI32 BitBlt CreateRoundRectRgn CreateSolidBrush SetBkColor RoundRect GetStockObject SetDCBrushColor CreateCompatibleDC CreateDIBSection SelectObject SetTextColor SetBkMode CreateFontW GdiFlush
extern H CreateCompatibleDC(H),CreateDIBSection(H,H,U,H,H,U),SelectObject(H,H),CreateFontW(int,int,int,int,int,U,U,U,U,U,U,U,U,W*);
extern int SetTextColor(H,U),SetBkMode(H,int),GdiFlush(void);
// DLL SHELL32 DragAcceptFiles DragQueryFileW DragFinish SHGetFolderPathW ShellExecuteExW SHGetFileInfoW Shell_NotifyIconW ShellExecuteW
extern int Shell_NotifyIconW(U,Tray*);extern I ShellExecuteW(H,W*,W*,W*,W*,int);
// DLL COMDLG32 GetOpenFileNameW
extern int GetOpenFileNameW(Picker*);
#define WIDTH 420
#define HEIGHT 236
static W name[]=L"Helix Strand 0.14.1",section[]=L"Island",ini[512],key[]=L"itemA";
static W *defaults[]={L"医学学习",L"编程开发",L"动画创作",L"工作空间 4",L"工作空间 5",L"工作空间 6"};
static W titleKey[]=L"titleA",spaceKey[]=L"spaceA";
static W *labels[]={L"NotebookLM",L"PubMed",L"记事本",L"计算器",L"GitHub",L"Codex",L"记事本",L"资源管理器",L"Blender",L"色彩搭配",L"画图",L"资源管理器"};
static W *resources[]={L"https://notebooklm.google.com/",L"https://pubmed.ncbi.nlm.nih.gov/",L"notepad.exe",L"calc.exe",L"https://github.com/",L"https://chatgpt.com/codex",L"notepad.exe",L"explorer.exe",L"https://www.blender.org/",L"https://color.adobe.com/",L"mspaint.exe",L"explorer.exe",L"",L"",L"",L"",L"",L"",L"",L"",L"",L"",L"",L""};
static W *aiSites[]={L"https://chatgpt.com/",L"https://gemini.google.com/"};
static H win,dc,mask,small,bold;
static U *px,*ink,taskbar;
static Pt pos,down,anchor;
static Rect work;
static Tray tray;
static int scene,mode,hidden,pressed,moved,busy,hot=-1,w=58,h=180,cx,top,flash;
static int clamp(int a,int lo,int hi){return a<lo?lo:a>hi?hi:a;}
static void center(void){
 SystemParametersInfoW(48,0,&work,0);
 cx=work.r-37;top=(work.y+work.b)/2-90;
}
static H surface(U **p){
 int info[11]={40,WIDTH,-HEIGHT,0x200001};
 H d=CreateCompatibleDC(0),b=CreateDIBSection(d,info,0,p,0,0);
 if(!b||!d)ExitProcess(1);
 SelectObject(d,b);return d;
}
static U mix(U a,U b,int t){
 return ((((a&0xff00ff)*(256-t)+(b&0xff00ff)*t)>>8)&0xff00ff)|((((a&65280)*(256-t)+(b&65280)*t)>>8)&65280);
}
static void pill(int x,int y,int width,int height,int r,U color){
 for(int j=0;j<height;j++)for(int i=0;i<width;i++){
 int dx=2*(i-clamp(i,r,width-r-1)),dy=2*(j-clamp(j,r,height-r-1));
 int alpha=clamp(128+(4*r*r-dx*dx-dy*dy)*32/r,0,256);
 U *q=px+(y+j)*WIDTH+x+i;
 if(alpha)*q=(*q&0xff000000)|mix(*q,color,alpha);
 }
}
static void label(int x,int y,int width,int height,W *s,U color,int strong){
 Rect box={x,y,x+width,y+height};
 SelectObject(mask,strong?bold:small);
 DrawTextW(mask,s,-1,&box,0x8825);
 GdiFlush();
 for(int j=y;j<y+height;j++)for(int i=x;i<x+width;i++){
 int k=j*WIDTH+i;
 if(ink[k]){px[k]=(px[k]&0xff000000)|mix(px[k],color,ink[k]&255);ink[k]=0;}
 }
}
extern H GetFocus(void);
extern int GetPrivateProfileStructW(W*,W*,H,U,W*);
#include "chat.h"
#include "model.h"
#include "ligase.h"
static int cached=-100;static void render(void);
#include "layout.h"
#include "motion.h"
#include "icons.h"
#include "skin.h"
#include "dialog.h"

static int inside(Pt p){return p.x>=pos.x&&p.x<pos.x+w&&p.y>=pos.y&&p.y<pos.y+h;}
static int hit(Pt p){
 int x=p.x-pos.x,y=p.y-pos.y;
 if(!inside(p)||w!=WIDTH||h!=HEIGHT)return -1;
 
 if(y<40&&x>=107&&x<146)return 8;
 if(y<40&&x>=146&&x<205)return 17;
 if(here->size>5&&y<40&&x>=204&&x<233)return 14;
 if(here->size>5&&y<40&&x>=297&&x<325)return 15;
 if(y<40&&x>=325)return x<370?9:10;
 if(y>=47&&y<77&&x>=19&&x<403)return (x-19)/128;
 if(y>=88&&y<166&&x>=14&&x<406){
 if(!here->size)return 8;
 if(x>=rowX()&&x<rowX()+visibleCount()*pitch())return 20+(x-rowX())/pitch();
 return 16;
 }
 if(y>=177&&y<219&&x>=16&&x<404)return x<280?7:13;
 return -1;
}
static void toggle(void){
 if(hidden){ShowWindow(win,8);hidden=0;}
 if(current)closePanel();else if(mode==2)animate(0);else showPanel(entry);
}
static void quit(void){for(int i=0;i<quantity;i++)untrack(spaces[i]);resetIcons();save();Shell_NotifyIconW(2,&tray);ExitProcess(0);}
#include "actions.h"
#include "pulse.h"
#include "routine.h"
#include "adaptive.h"
static int dragIcon=-1;
static I proc(H hwnd,U msg,I a,I b){
 if(!win)return DefWindowProcW(hwnd,msg,a,b);
 Pt p;GetCursorPos(&p);
 if(taskbar&&msg==taskbar){Shell_NotifyIconW(0,&tray);return 0;}
 switch(msg){
 case 563:dropResources((H)a);return 0;
 case 522:if(mode!=2&&!current&&!busy&&!pressed){pickScene((scene+quantity+((short)(a>>16)>0?-1:1))%quantity);return 0;}if(mode==2&&!pressed&&!busy){int step=(short)(a>>16)>0?-1:1;
 if(p.y-pos.y<86)pickScene((scene+quantity+step)%quantity);
 else{slide(step);cached=-100;render();}
 }return 0;
 case 258:if(mode==2&&a>=32){showPanel(chat);SendMessageW(input,258,a,b);}return 0;
 case 16:quit();return 0;
 case 126:case 26:center();render();return 0;
 case 0x8031:finishSelection(a);return 0;
 case 0x312:if(a==3){startSelection();return 0;}if(a==2){
 if(!busy&&(!current||current==chat||current==hub||current==lgHub)){
 if(current==lgHub){if(resumeAsk)goBack();else beginAsk(1);}else beginAsk(0);}
 return 0;}
 if(!busy){if(current)closePanel();else showPanel(chat);}return 0;
 case 0x8001:if(current&&(b==514||b==517))closePanel();if(!busy&&b==514)toggle();else if(!busy&&b==517)menu(p,-1);return 0;
 case 256:if(a==86&&GetKeyState(17)<0&&!busy){draft(0,0);if(current==space)pasteResources();return 0;}if(a==27)animate(0);return 0;
 case 6:if(!(a&65535)&&!busy&&!pressed)animate(0);return 0;
 case 517:if(!busy&&!current)menu(p,hit(p));return 0;
 case 513:if(current){if(!busy)closePanel();return 0;}if(!busy){pressed=1;moved=0;down=p;int id=hit(p);dragIcon=cardIndex(id);anchor.x=cx;anchor.y=top;SetCapture(win);}return 0;
 case 512:if(pressed){
 int x=p.x-down.x,y=p.y-down.y;
 if(moved||x>4||x< -4||y>4||y< -4){
 moved=1;if(dragIcon>=0){int id=hit(p);if(hot!=id){hot=id;render();}return 0;}cx=clamp(anchor.x+x,work.x+w/2,work.r-w/2);top=clamp(anchor.y+y,work.y,work.b-h);render();
 }
 }return 0;
 case 533:pressed=0;return 0;
 case 514:if(pressed){pressed=0;ReleaseCapture();if(moved&&dragIcon<0)keepStyle();if(moved&&dragIcon>=0&&dragIcon<here->size&&launchScene<0){
 int id=hit(p),k=cardIndex(id);
 if(k>=0&&k<here->size&&k!=dragIcon){
 static Item old;old=here->items[dragIcon];here->items[dragIcon]=here->items[k];here->items[k]=old;
 resetIcons();cached=-100;render();save();
 }
 }else if(!moved&&inside(p))click(p);}return 0;
 case 275:
 if(a==31){KillTimer(win,31);if(collecting==1){collecting=2;if(!current&&!busy)MessageBoxW(win,L"选文读取超时，请使用 Alt + Shift + Q 手动粘贴。",name,48);}return 0;}
 if(a==43){foldGate();return 0;}
 if(a==42){tickOffer(p);return 0;}
 if(a==9){if(gateClosing)return 0;proactive();if(offer<0&&collecting!=1)senseTick();return 0;}
 if(a==2){
 static U ticks;
 if(current==chat&&playhead==750&&style.speed&&ticks%3==0){draw13(750);}static int away;
 if(++ticks%12==0&&!pressed&&!current&&!hidden&&!busy){
 H front=GetForegroundWindow();Monitor mon={sizeof(Monitor)};Rect box;
 int full=front&&front!=win&&front!=GetShellWindow()&&GetWindowRect(front,&box)&&GetMonitorInfoW(MonitorFromWindow(front,2),&mon)&&box.x<=mon.bounds.x&&box.r>=mon.bounds.r&&box.y<=mon.bounds.y&&box.b>=mon.bounds.b&&cx>=mon.bounds.x&&cx<mon.bounds.r;
 if(full!=away){away=full;ShowWindow(win,full?0:8);}
 }
 if(current)away=0;
 if(away&&!current)return 0;
 if(mode!=2&&!hidden){
 int target=current||inside(p)?256:0;
 int changing=target!=spread||unfold!=(current?256:0);
 spread=approach(spread,target);unfold=approach(unfold,current?256:0);
 phase=(phase+style.speed*(offer>=0?6:running||launchScene>=0?9:3))&1023;
 if(changing||(style.speed&&(target||running||launchScene>=0||flash||ticks%2==0)))render();
 }
 }
 if(a==6){paintDelta();pulse++;if(!current)render();return 0;}
 if(a==5){pollLaunch();return 0;}
 if(a==1){
 frame();render();
 }else if(a==3){flash=0;KillTimer(win,3);render();}
 else if(!current&&!hidden&&!busy&&!pressed){
 if(mode!=2&&inside(p)!=mode)animate(inside(p));
 int id=hit(p);if(id!=hot){hot=id;render();}
 }
 return 0;
 }
 return DefWindowProcW(hwnd,msg,a,b);
}
extern int CopyFileW(W*,W*,int);
// DLL OLE32 CoInitializeEx CoCreateInstance CoUninitialize
// DLL OLEAUT32 SysFreeString SysStringLen
extern int CoInitializeEx(H,U);
// DLL IMM32 ImmGetContext ImmGetCompositionStringW ImmReleaseContext
extern H ImmGetContext(H);
extern int ImmGetCompositionStringW(H,U,H,U),ImmReleaseContext(H,H);
static int composing(H edit){
 H ime=ImmGetContext(edit);if(!ime)return 0;
 int n=ImmGetCompositionStringW(ime,8,0,0);ImmReleaseContext(edit,ime);return n>0;
}
void start(void){
 CoInitializeEx(0,2);
 if(FindWindowW(L"Helix Strand 0.14",L"Helix Strand 0.14")||FindWindowW(L"Helix Strand 0.13.2",L"Helix Strand 0.13.2")||FindWindowW(L"Helix Strand 0.13.1",L"Helix Strand 0.13.1")||FindWindowW(L"Helix Strand 0.13",L"Helix Strand 0.13")||FindWindowW(L"Helix Strand 0.12",L"Helix Strand 0.12")||FindWindowW(L"Helix Strand 0.11",L"Helix Strand 0.11")||FindWindowW(L"Helix Strand 0.10",L"Helix Strand 0.10")||FindWindowW(L"Helix Strand 0.9.1",L"Helix Strand 0.9.1")||FindWindowW(L"Helix Strand 0.9",L"Helix Strand 0.9")){MessageBoxW(0,L"请先从托盘退出旧版 Helix，再打开新版。",name,48);ExitProcess(0);}
 H other=FindWindowW(name,name);if(other){PostMessageW(other,0x312,0,0);ExitProcess(0);}
 U n=GetEnvironmentVariableW(L"LOCALAPPDATA",ini,480);
 if(!n||n>=480)ExitProcess(1);
 W *suffix=L"\\HelixIsland.ini";while(*suffix)ini[n++]=*suffix++;
 copy(database,ini);int end=length(database)-length(L"HelixIsland.ini");copy(database+end,L"HelixStrand.v09");
 copy(stylePath,database);append(stylePath,L".ini");
 copy(temporary,database);copy(temporary+end,L"HelixPulse.v08");
 if(GetFileAttributesW(temporary)==(U)-1){
 copy(temporary,ini);append(temporary,L".v07");}
 if(GetFileAttributesW(temporary)==(U)-1){copy(temporary,ini);append(temporary,L".v06");}
 if(GetFileAttributesW(database)==(U)-1&&GetFileAttributesW(temporary)!=(U)-1&&!CopyFileW(temporary,database,1)){
 MessageBoxW(0,L"无法导入旧版数据。请关闭旧版并检查文件权限。",name,16);ExitProcess(8);}
 copy(temporary,database);append(temporary,L".tmp");
 if(!restore()){MessageBoxW(0,L"无法读取 Strand 数据，已停止启动以保护原文件。",name,16);ExitProcess(8);}
 H inst=GetModuleHandleW(0),icon=LoadIconW(inst,(H)1);
 if(!icon)icon=LoadIconW(0,(H)32512);
 Class cls={0,proc,0,0,inst,icon,LoadCursorW(0,(H)32649),0,0,name};
 if(!RegisterClassW(&cls))ExitProcess(1);
 loadVault();center();Style old;
 if(!GetPrivateProfileStructW(L"Strand",L"Glass",&glass,sizeof glass,stylePath)||(U)glass>2)glass=0;
 if(GetPrivateProfileStructW(L"Strand",L"Appearance",&old,sizeof old,stylePath)&&(U)old.tint<4&&(U)old.size<3&&(U)old.speed<3){
 style=old;cx=clamp(old.x,work.x+29,work.r-29);top=clamp(old.y,work.y,work.b-180);}
 dc=surface(&px);mask=surface(&ink);
 SetBkMode(mask,1);SetTextColor(mask,0xffffff);
 small=CreateFontW(-14,0,0,0,400,0,0,0,1,0,0,4,0,L"Microsoft YaHei UI");
 bold=CreateFontW(-16,0,0,0,600,0,0,0,1,0,0,4,0,L"Microsoft YaHei UI");
 win=CreateWindowExW(0x80088,name,name,0x80000000,0,0,w,h,0,0,inst,0);
 if(!win)ExitProcess(1);
 tray.size=sizeof tray;tray.hwnd=win;tray.id=1;tray.flags=7;tray.msg=0x8001;tray.icon=icon;
 for(int i=0;name[i];i++)tray.tip[i]=name[i];
 taskbar=RegisterWindowMessageW(L"TaskbarCreated");
 QueryPerformanceFrequency(&freq);buildDialogs(inst);initOffer(inst);watchOn=prefs.enabled;includeTitle=prefs.titles;readPair();DragAcceptFiles(win,1);DragAcceptFiles(space,1);pickScene(scene);
 Shell_NotifyIconW(0,&tray);render();ShowWindow(win,8);
 if(!RegisterHotKey(win,1,0x4005,'H'))MessageBoxW(win,L"快捷键已被占用，请单击 Strand 操作。",name,48);
 if(!RegisterHotKey(win,3,0x4005,83))MessageBoxW(win,L"选文快捷键 Alt + Shift + S 已被占用。",name,48);
 askRegistered=RegisterHotKey(win,2,0x4005,'Q');
 sensing=GetPrivateProfileIntW(L"Strand",L"Sense",0,stylePath)==1;
 SetTimer(win,9,800,0);SetTimer(win,2,30,0);
 I msg[8];while(GetMessageW(msg,0,0,0)>0){if(current&&(U)msg[1]==256){
 if(current==space&&msg[2]==86&&GetKeyState(17)<0){
 H focus=GetFocus();if(focus!=itemName&&focus!=spaceName&&focus!=itemPath&&focus!=itemAbility){pasteResources();continue;}}
 if(current==entry&&msg[2]==13&&GetFocus()!=need){
 int handled=0;for(int k=0;k<4;k++)if(GetFocus()==gateActions[k].handle){handled=1;if(!(msg[3]&(1LL<<30)))PostMessageW(entry,273,gateActions[k].id,0);break;}
 if(handled)continue;}
 if(msg[2]==13&&((current==entry&&GetFocus()==need)||(current==chat&&GetFocus()==input))){
 if(composing(GetFocus())){TranslateMessage(msg);DispatchMessageW(msg);continue;}
 if(GetKeyState(16)<0){
 if(current==entry){GetWindowTextW(need,temp,4097);GetWindowTextW(input,merged,4097);
 if(!appendDraft(merged,temp)){MessageBoxW(entry,L"对话草稿过长。",name,48);continue;}
 SetWindowTextW(input,merged);SetWindowTextW(need,L"");showPanel(chat);SendMessageW(input,177,-1,-1);}
 SendMessageW(input,194,1,(I)L"\r\n");continue;}
 if(!(msg[3]&(1LL<<30))){if(current==entry)submitNeed();else sendQuestion();}
 continue;
 }
 if(msg[2]==27){goBack();continue;}

 }
 if(current&&IsDialogMessageW(current,msg))continue;
 TranslateMessage(msg);DispatchMessageW(msg);}
 quit();
}

// DLL WINHTTP WinHttpOpen WinHttpConnect WinHttpOpenRequest WinHttpSetTimeouts WinHttpSetOption WinHttpSendRequest WinHttpReceiveResponse WinHttpQueryHeaders WinHttpQueryDataAvailable WinHttpReadData WinHttpCloseHandle

// DLL CRYPT32 CryptProtectData CryptUnprotectData
