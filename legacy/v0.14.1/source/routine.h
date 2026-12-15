// One explicitly approved, optional persistent pair. No arguments, scripts or URLs.
typedef struct{W trigger[512],target[512];U seen,candidate;int steps,paused,launched,skipped;} PairRule;
static PairRule pair13;
static int singleUse;
static int pairPath(W*s){
 int n=length(s);
 return n>6&&n<512&&localPath(s)&&pathMatch(s+n-4,L".exe")&&!pathMatch(base(s),L"explorer.exe");
}
static W pairKey[]=L"Helix.Strand.AppPair.v13";
static int longPair;
static int forgetPair(void){
 if(longPair&&!CredDeleteW(pairKey,1,0)&&GetLastError()!=1168){
 MessageBoxW(win,L"未能删除授权，请在 Windows 凭据管理器中删除 Helix.Strand.AppPair.v13。",name,48);return 0;
 }
 longPair=0;return 1;
}
static int savePair(PairRule*r){
 Credential c={0,1,pairKey,0,{0},sizeof *r,r,2,0,0,0,L"Helix"};
 if(!CredWriteW(&c,0)){MessageBoxW(win,L"未能保存代做规则。",name,48);return 0;}
 longPair=1;return 1;
}
static void readPair(void){
 Credential*c=0;
 if(!CredReadW(pairKey,1,0,&c))return;
 PairRule*r=c->data;
 if(r&&c->size==sizeof *r&&!r->trigger[511]&&!r->target[511]&&pairPath(r->trigger)&&pairPath(r->target)&&!pathMatch(r->target,r->trigger)){
 copy(pair13.trigger,r->trigger);copy(pair13.target,r->target);pair13.paused=!!r->paused;longPair=1;
 }
 CredFree(c);
}
static int observePair(PairRule*r,W*app,U pid){
 if(!r->trigger[0]||r->paused||!pid||pid==r->seen||!pathMatch(app,r->trigger)){
 r->steps=0;return 0;
 }
 if(r->candidate!=pid){r->candidate=pid;r->steps=0;}
 if(++r->steps<5)return 0;
 r->seen=pid;r->steps=0;return 1;
}
static int windowForTarget(H wnd,I target){
 if(!IsWindowVisible(wnd))return 1;
 U pid=0;GetWindowThreadProcessId(wnd,&pid);
 H process=OpenProcess(0x1000,0,pid);if(!process)return 1;
 W path[512];U n=512;
 int ok=QueryFullProcessImageNameW(process,0,path,&n);CloseHandle(process);
 if(!ok||n>=512)return 1;
 path[n]=0;return !pathMatch(path,(W*)target);
}
static void pairTick(W*app,U pid,H foreground){
 PairRule*r=&pair13;
 if(!observePair(r,app,pid))return;
 if(!EnumWindows(windowForTarget,(I)r->target)||GetForegroundWindow()!=foreground){r->skipped++;return;}
 if((GetFileAttributesW(r->target)&16)||ShellExecuteW(win,L"open",r->target,0,0,4)<=32){
 r->paused=1;if(longPair)savePair(r);MessageBoxW(win,L"未能启动配套应用，规则已暂停。",name,48);return;
 }
 r->launched++;if(singleUse){singleUse=0;zero(r,sizeof *r);}flash=1;SetTimer(win,3,1200,0);
}
static void pairSettings(void){
 PairRule*r=&pair13;
 if(!r->trigger[0]){MessageBoxW(entry,L"在感知与主动询问中开启本地观察。反复切换两个程序后，点击气泡的「查看组合」，授权配对后可在这里设置跨重启保留。",name,64);return;}
 H m=CreatePopupMenu();copy(line,base(r->trigger));append(line,L" → ");append(line,base(r->target));
 AppendMenuW(m,1,0,line);
 copy(line,L"已请求启动 ");number(line,r->launched);append(line,L" 次，跳过 ");number(line,r->skipped);append(line,L" 次");
 AppendMenuW(m,1,0,line);
 AppendMenuW(m,0,1,r->paused?L"恢复本次代做":L"暂停代做");
 if(!singleUse)AppendMenuW(m,0,3,longPair?L"改为仅本次运行":L"跨重启保留授权…");
 AppendMenuW(m,0,2,L"撤销此授权");
 int id=popup(entry,m);if(id==1)r->paused=!r->paused;
 if(id==1&&longPair&&!savePair(r))r->paused=!r->paused;
 if(id==2&&forgetPair()){singleUse=0;zero(r,sizeof *r);}
 if(id==3){
 if(longPair)forgetPair();
 else{
 copy(line,r->trigger);append(line,L"\r\n→ ");append(line,r->target);
 append(line,L"\r\n\r\n下次启动 Helix 后继续自动配对？仅在主动询问开启时运行。请确保两个路径一直可信。");
 if(MessageBoxW(entry,line,L"跨重启保留授权",36|256)==6)savePair(r);
 }
 }
}
static void proposePair(W*first,W*second){
 static W a[512],b[512];copy(a,first);copy(b,second);
 H m=CreatePopupMenu();
 AppendMenuW(m,0,1,L"只创建工作空间草稿");
 if(pairPath(a)&&pairPath(b)&&!pathMatch(a,b)){
 copy(line,L"自动配对   ");append(line,base(a));append(line,L" → ");append(line,base(b));AppendMenuW(m,0,2,line);
 copy(line,L"自动配对   ");append(line,base(b));append(line,L" → ");append(line,base(a));AppendMenuW(m,0,3,line);}
 SetForegroundWindow(win);int id=popup(win,m);
 if(id==1){draft(1,0);if(current==space){importPath(a);importPath(b);listItems(0);SetWindowTextW(spaceName,L"常用组合");}return;}
 if(id<2||id>3)return;
 W *from=id==2?a:b,*to=id==2?b:a;
 H options=CreatePopupMenu();AppendMenuW(options,0,1,L"仅试一次");AppendMenuW(options,0,2,L"本次运行持续代做");
 int choice=popup(win,options);if(!choice)return;
 copy(line,choice==1?L"仅试一次。":L"仅本次运行。");append(line,L"当以下程序在前台停留约 4 秒：\r\n");append(line,from);
 append(line,L"\r\n\r\n若未找到可见窗口，将尝试打开：\r\n");append(line,to);
 append(line,L"\r\n\r\n仅允许可信程序。替换现有规则，可从 ··· 撤销。允许吗？");
 busy=1;int yes=MessageBoxW(win,line,L"授权应用配对",36|256);busy=0;
 if(yes!=6||!forgetPair())return;
 singleUse=choice==1;zero(&pair13,sizeof pair13);copy(pair13.trigger,from);copy(pair13.target,to);

}
