// Only the exact window recorded for a new process is eligible for WM_CLOSE.
typedef struct{U size,mask;H owner;W*verb,*file,*args,*dir;int show;H result,idlist;W*cls;H clsKey;U hotkey;H icon,process;} Shell;
_Static_assert(sizeof(Shell)==112,"x64 SHELLEXECUTEINFO");
extern int ShellExecuteExW(Shell*),GetProcessTimes(H,I*,I*,I*,I*),SetPropW(H,W*,H);
extern H GetPropW(H,W*),RemovePropW(H,W*);
extern void GetSystemTimeAsFileTime(I*);
extern U GetProcessId(H),WaitForSingleObject(H,U);
typedef struct{H process,hwnd;U pid;int reject;H token;} Ticket;
typedef struct{Ticket*v;int size,opened;} Session;
static W marker[]=L"Helix.Window.07";
static Session*session(Space*s){return s->session;}
static int alone(U pid){
 int id=-1;
 for(int k=0;k<total;k++)if(windows[k].pid==pid){if(id>=0)return -2;id=k;}
 return id;
}
static int shared(Space*s,Candidate*c){
 for(int j=0;j<quantity;j++)if(spaces[j]!=s){
 Space*u=spaces[j];
 for(int k=0;k<u->size;k++){
 Item*t=u->items+k;if(t->handle==c->handle&&t->pid==c->pid)return 1;
 }}
 return 0;
}
static void untrack(Space*s){
 Session*z=session(s);if(!z)return;
 for(int i=0;i<z->size;i++){
 Ticket*t=z->v+i;
 if(t->hwnd&&GetPropW(t->hwnd,marker)==t->token)RemovePropW(t->hwnd,marker);
 CloseHandle(t->process);
 }
 release(z->v);release(z);s->session=0;
}
static int openOne(Session*z,W*path){
 Shell e={.size=sizeof e,.mask=0x140,.owner=win,.verb=L"open",.file=path,.show=1};
 I start,born,end,kernel,user;GetSystemTimeAsFileTime(&start);
 if(!ShellExecuteExW(&e))return 0;
 z->opened++;
 if(!e.process)return 1;
 U pid=GetProcessId(e.process);
 if(!website(path)&&pid&&pid!=GetCurrentProcessId()&&GetProcessTimes(e.process,&born,&end,&kernel,&user)&&born>=start){
 Ticket*t=z->v+z->size++;t->pid=pid;t->process=e.process;t->token=(H)(I)pid;
 }else CloseHandle(e.process);
 return 1;
}
static int browserWindow(W*exe){
 W *browsers[]={L"chrome.exe",L"msedge.exe",L"firefox.exe",L"brave.exe",L"opera.exe",L"vivaldi.exe",L"arc.exe",L"explorer.exe",L"iexplore.exe"};
 W*file=base(exe);
 for(int i=0;i<9;i++){int j=0;while(file[j]&&(file[j]|32)==browsers[i][j])j++;if(!file[j]&&!browsers[i][j])return 1;}
 return 0;
}
static void identify(Space*s){
 Session*z=session(s);if(!z)return;
 for(int i=0;i<z->size;i++){
 Ticket*t=z->v+i;if(t->reject||WaitForSingleObject(t->process,0)!=258)continue;
 int k=alone(t->pid);
 if(k==-2){t->reject=1;continue;}
 if(k<0)continue;
 Candidate*c=windows+k;
 if(t->hwnd){if(t->hwnd!=c->handle)t->reject=1;continue;}
 if(browserWindow(c->exe)||exists(c->handle,before,prior)||shared(s,c)||!SetPropW(c->handle,marker,t->token)){t->reject=1;continue;}
 t->hwnd=c->handle;
 }
}
static int eligible(Space*s,Ticket*t){
 if(!t->hwnd||t->reject||WaitForSingleObject(t->process,0)!=258||GetPropW(t->hwnd,marker)!=t->token)return 0;
 int k=alone(t->pid);
 return k>=0&&windows[k].handle==t->hwnd&&!shared(s,&windows[k]);
}
static void finishWork(void){
 Space*s=here;Session*z=session(s);if(!z)return;
 busy=1;scan();if(scene==launchScene)identify(s);
 int count=0;
 W*review=allocate(0,((I)z->size*128+300)*sizeof(W));
 copy(review,L"将请求关闭以下本次新开的窗口，应用仍可提示保存。\n");
 for(int i=0;i<z->size;i++){
 Ticket*t=z->v+i;
 if(!eligible(s,t)){t->reject=1;continue;}
 count++;append(review,L"\n• ");append(review,windows[alone(t->pid)].title);
 }
 if(!count)copy(review,L"没有可安全关闭的独立窗口。要结束本次工作记录吗？");
 append(review,L"\n\n原有窗口、网页标签及无法确认归属的窗口将保留。");
 if(MessageBoxW(win,review,L"结束工作",0x124)==6){
 if(launchScene==scene){KillTimer(win,5);launchScene=-1;}
 scan();int sent=0;
 for(int i=0;i<z->size;i++){
 Ticket*t=z->v+i;U pid=0;
 if(eligible(s,t)&&GetWindowThreadProcessId(t->hwnd,&pid)&&pid==t->pid&&PostMessageW(t->hwnd,16,0,0))sent++;
 }
 untrack(s);cached=-100;render();
 if(sent<count)MessageBoxW(win,L"部分窗口状态已变化或无法关闭，已跳过。",name,64);
 animate(0);
 }
 release(review);busy=0;
}
