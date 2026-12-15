// Windows x64 UI Automation. Read one selected range on explicit hotkey only.
extern int CoInitializeEx(H,U),CoCreateInstance(const U*,H,U,const U*,H*);
extern void CoUninitialize(void),SysFreeString(W*);
extern U SysStringLen(W*);
typedef int (*Method)(H,...);
#define invoke(o,n,...) ((*(Method**)(o))[n]((o), ##__VA_ARGS__))
static W excerpt[4097];
static int collecting,originScene;
static H originWindow;
static int validSelection(W*s,U n){
 if(!s||!n||n>4096)return 0;
 for(U i=0;i<n;i++)if(!s[i])return 0;
 return *skip(s)!=0;
}
static U capture(H fg){
 static const U cls[]={0xff48dba4,0x420160ef,0x105487aa,0x4e59ef3e};
 static const U iid[]={0x30cbe57d,0x452ad9d0,0xc57a13ab,0xee2548ac};
 H ui=0,el=0,pattern=0,ranges=0,range=0,again=0;
 W*text=0;int password=1,num=0,equal=0;U pid=0,owner=0,result=0;
 GetWindowThreadProcessId(fg,&owner);
 if(CoInitializeEx(0,0)<0)goto finish;
 if(CoCreateInstance(cls,0,1,iid,&ui)<0||!ui)goto done;
 // IUIAutomation.GetFocusedElement, CurrentProcessId, CurrentIsPassword
 if(invoke(ui,8,&el)<0||!el||invoke(el,20,&pid)<0||!pid||pid!=owner||
    invoke(el,35,&password)<0||password||GetForegroundWindow()!=fg)goto done;
 // GetCurrentPattern(TextPattern), GetSelection, Length, GetElement, GetText
 if(invoke(el,16,10014,&pattern)<0||!pattern||invoke(pattern,5,&ranges)<0||!ranges||
    invoke(ranges,3,&num)<0||num!=1||invoke(ranges,4,0,&range)<0||!range||
    invoke(range,12,4097,&text)<0||!text)goto done;
 if(invoke(ui,8,&again)<0||!again||invoke(ui,3,el,again,&equal)<0||!equal)goto done;
 U n=SysStringLen(text);
 if(n>4096)result=2;
 else if(validSelection(text,n)){move(excerpt,text,(n+1)*2);result=1;}
done:
 SysFreeString(text);
 H objects[]={again,range,ranges,pattern,el,ui};
 for(int i=0;i<6;i++)if(objects[i])invoke(objects[i],2);
 CoUninitialize();
finish:
 PostMessageW(win,0x8031,result,0);return 0;
}
#undef invoke
static void startSelection(void){
 if(collecting||busy)return;
 if(current){MessageBoxW(current,L"先收起面板，再选中文字并按 Alt + Shift + S。",name,64);return;}
 if(!permitted(here,LG_ASK,0)){showPanel(lgHub);return;}
 originScene=scene;originWindow=GetForegroundWindow();
 collecting=1;
 H thread=CreateThread(0,0,capture,originWindow,0,0);
 if(thread){CloseHandle(thread);SetTimer(win,31,3500,0);}
 else {collecting=0;MessageBoxW(win,L"无法读取选区，请重试。",name,48);}
}
static int selectionStillCurrent(int pending,int blocked,int source,int destination,H before,H now,int allowed){
 return pending==1&&!blocked&&source==destination&&before&&before==now&&allowed;
}
static void finishSelection(int result){
 KillTimer(win,31);
 if(selectionStillCurrent(collecting,current||busy,originScene,scene,originWindow,GetForegroundWindow(),permitted(here,LG_ASK,0))){
  beginAsk(2);
  if(result==1)SetWindowTextW(askText,excerpt);
  SetWindowTextW(askHelp,result==1?L"已取选文 · 可修改，确认后再发送":result==2?L"选文超过 4096 字，请缩短后粘贴。":L"未读到选文，请手动粘贴。");
 }
 collecting=0;zero(excerpt,sizeof excerpt);
}
