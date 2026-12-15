static void animate(int);
extern int SetWindowPos(H,H,int,int,int,int,U);
// Capture only a user-selected window. Titles are transient menu labels.
extern int GetPrivateProfileStructW(W*,W*,H,U,W*),WritePrivateProfileStructW(W*,W*,H,U,W*);
extern H OpenProcess(U,int,U),GetWindow(H,U),MonitorFromWindow(H,U),MonitorFromPoint(Pt,U);
extern U GetCurrentProcessId(void),GetWindowThreadProcessId(H,U*);
extern int QueryFullProcessImageNameW(H,U,W*,U*),GetWindowRect(H,Rect*),GetWindowLongW(H,int),IsIconic(H),IsZoomed(H),ShowWindowAsync(H,int),GetMonitorInfoW(H,H),EnumWindows(int(*)(H,I),I);
typedef struct{U size;Rect bounds,workArea;U flags;} Monitor;
typedef struct{H handle;W exe[512],title[120];U pid;} Candidate;
static Candidate *windows;static int total,allocated,prior,rounds;static H*before;
static int listWindow(H hwnd,I param){
 if(!IsWindowVisible(hwnd)||GetWindow(hwnd,4)||(GetWindowLongW(hwnd,-20)&128))return 1;
 U pid=0;GetWindowThreadProcessId(hwnd,&pid);if(!pid||pid==GetCurrentProcessId())return 1;
 if(total==allocated){allocated=allocated?allocated*2:16;windows=allocate(windows,sizeof(Candidate)*(I)allocated);}
 Candidate*c=&windows[total];
 if(!GetWindowTextW(hwnd,c->title,120))return 1;
 H proc=OpenProcess(0x1000,0,pid);if(!proc)return 1;
 U len=512;int ok=QueryFullProcessImageNameW(proc,0,c->exe,&len);CloseHandle(proc);
 if(ok){c->handle=hwnd;c->pid=pid;total++;}
 return 1;
}
static void scan(void){total=0;EnumWindows(listWindow,0);}
static int exists(H hwnd,H*arr,int len){for(int i=0;i<len;i++)if(arr[i]==hwnd)return 1;return 0;}
#include "session.h"
static int bindWindow(Item*t,Candidate*c){
 Monitor m={.size=sizeof m};Rect r;
 if(IsIconic(c->handle)||!GetMonitorInfoW(MonitorFromWindow(c->handle,2),&m)||!GetWindowRect(c->handle,&r)||!validRect(r))return 0;
 Layout*l=&t->data.layout;l->area=m.workArea;l->box=r;l->zoom=IsZoomed(c->handle);copy(l->exe,c->exe);
 t->handle=c->handle;t->pid=c->pid;return 1;
}
static int systemInput(W*path){
 W*s=base(path),*t=L"textinputhost.exe";
 while(*s&&*t&&(*s|32)==*t){s++;t++;}
 return !*s&&!*t;
}
static void fromDesktop(void){
 scan();
 for(int k=0;k<total;k++){
 Candidate*c=windows+k;if(IsIconic(c->handle)||systemInput(c->exe))continue;
 Item*t=push(&editor);if(!bindWindow(t,c)){editor.size--;continue;}
 copy(t->data.path,c->exe);trimcopy(t->data.title,base(c->exe),80);t->data.launch=1;
 }
}
static Rect fit(Layout*l,Rect now){
 Rect a=l->area,b=l->box;int w=now.r-now.x,h=now.b-now.y;
 int dx=a.r-a.x,dy=a.b-a.y;
 int width=clamp((I)(b.r-b.x)*w/dx,48,w),height=clamp((I)(b.b-b.y)*h/dy,48,h);
 int x=clamp(now.x+(I)(b.x-a.x)*w/dx,now.x,now.r-width);
 int y=clamp(now.y+(I)(b.y-a.y)*h/dy,now.y,now.b-height);
 return (Rect){x,y,x+width,y+height};
}
static int arrange(Item*t,Candidate*c){
 Layout*l=&t->data.layout;Pt pt={(l->area.x+l->area.r)/2,(l->area.y+l->area.b)/2};
 Monitor mon={.size=sizeof mon};if(!GetMonitorInfoW(MonitorFromPoint(pt,2),&mon))return 0;
 Rect box=fit(l,mon.workArea);
 H h=c->handle;
 if(IsIconic(h)||IsZoomed(h))ShowWindowAsync(h,9);
 if(!SetWindowPos(h,0,box.x,box.y,box.r-box.x,box.b-box.y,0x4014))return 0;
 if(l->zoom)ShowWindowAsync(h,3);
 t->handle=t->placed=h;t->pid=c->pid;return 1;
}
static int match(Space*s,Item*t,int fresh){
 int found=-1;W*exe=t->data.layout.exe;
 if(!*exe)return -1;
 if(fresh)for(int i=0;i<s->size;i++){
 Item*u=s->items+i;if(u!=t&&u->waiting&&same(u->data.layout.exe,exe))return -1;
 }
 for(int k=0;k<total;k++){
 Candidate*c=windows+k;if(!same(c->exe,exe))continue;
 int taken=0;for(int i=0;i<s->size;i++)if(s->items[i].placed==c->handle)taken=1;
 if(taken)continue;
 if(!fresh&&t->handle==c->handle&&t->pid==c->pid)return k;
 if(fresh? !exists(c->handle,before,prior):same(t->data.path,c->exe))found=found==-1?k:-2;
 }
 return found<0?-1:found;
}
static void pollLaunch(void){
 if(launchScene<0||busy)return;
 Space*s=spaces[launchScene];rounds++;scan();identify(s);int left=0;
 for(int i=0;i<s->size;i++){
 Item*t=s->items+i;if(!t->waiting)continue;
 int k=match(s,t,1);
 if(k>=0&&arrange(t,windows+k))t->waiting=0;else left++;
 }
 if((!left&&rounds>=8)||rounds>=25){KillTimer(win,5);launchScene=-1;
 if(left)MessageBoxW(win,L"部分窗口未能唯一匹配，已跳过排列。",name,64);}
}
static void launch(void){
 if(here->session){finishWork();return;}
 if(launchScene>=0){MessageBoxW(win,L"请稍等，另一个空间正在启动。",name,64);return;}
 busy=1;Space*s=here;int opened=0,failed=0,left=0;
 for(int i=0;i<s->size;i++){Item*t=s->items+i;t->placed=0;t->waiting=0;if(t->data.launch&&*t->data.path)left++;}
 if(left>8){copy(line,L"将启动 ");number(line,left);append(line,L" 个资源，继续吗？");if(MessageBoxW(win,line,name,36)!=6){busy=0;return;}}
 Session*z=allocate(0,sizeof(Session));z->v=allocate(0,(I)(s->size+1)*sizeof(Ticket));
 scan();prior=total;before=allocate(before,sizeof(H)*(I)(total+1));rounds=0;left=0;
 for(int k=0;k<total;k++)before[k]=windows[k].handle;
 for(int i=0;i<s->size;i++){
 Item*t=s->items+i;if(!t->data.launch||!*t->data.path)continue;
 int k=match(s,t,0);
 if(k>=0){if(!arrange(t,windows+k))failed++;opened++;continue;}
 W*path=t->data.path;
 if(!allowed(path)||!openOne(z,path)){failed++;continue;}
 opened++;if(*t->data.layout.exe){t->waiting=1;left++;}
 }
 s->session=z;if(!opened)untrack(s);
 if(opened&&(left||z->size)&&SetTimer(win,5,400,0))launchScene=scene;
 cached=-100;render();
 if(failed)MessageBoxW(win,L"部分资源无法打开，请检查地址。",name,48);
 else if(!opened)MessageBoxW(win,L"请在工作空间中开启随空间启动。",name,64);
 if(opened){flash=1;SetTimer(win,3,800,0);animate(0);}busy=0;
}
