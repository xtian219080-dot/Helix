// No titles, browser content, file contents, or activity log.
static int locked,previous=-1,autoMove,candidate=-1,streak;
static U candidatePID;
static void resetSense(void){candidate=-1;candidatePID=0;streak=0;}
static W lowerLatin(W c){return c>='A'&&c<='Z'?c+32:c;}
static int pathMatch(W*a,W*b){
 while(*a&&lowerLatin(*a)==lowerLatin(*b)){a++;b++;}
 return !*a&&!*b;
}
static int uniqueOwner(W*exe){
 int n=length(exe),found=-1;
 if(n<5||!pathMatch(exe+n-4,L".exe")||browserWindow(exe))return -1;
 for(int i=0;i<quantity;i++){
 Space*s=spaces[i];
 for(int j=0;j<s->size;j++){
 Resource*r=&s->items[j].data;
 if(pathMatch(exe,r->path)||pathMatch(exe,r->layout.exe)){
 if(found>=0)return -1;
 found=i;break;
 }}}
 return found;
}
static int observe(int index,U pid){
 if(!sensing||locked||index<0||index==scene||!pid){resetSense();return -1;}
 if(candidate!=index||pid!=candidatePID){candidate=index;candidatePID=pid;streak=0;}
 if(++streak<5)return -1;
 resetSense();return index;
}
static void senseTick(void){
 if(!sensing||locked||current||busy||pressed||hidden||running||launchScene>=0||mode==2){resetSense();return;}
 H fg=GetForegroundWindow();U pid=0;
 if(fg)GetWindowThreadProcessId(fg,&pid);
 if(!pid||pid==GetCurrentProcessId()){resetSense();return;}
 H proc=OpenProcess(0x1000,0,pid);
 if(!proc){resetSense();return;}
 W exe[512];U len=512;int ok=QueryFullProcessImageNameW(proc,0,exe,&len);CloseHandle(proc);
 if(!ok||len>=512||fg!=GetForegroundWindow()){resetSense();return;}
 exe[len]=0;
 int next=observe(uniqueOwner(exe),pid);
 if(next>=0){previous=scene;autoMove=1;pickScene(next);autoMove=0;}
}
static void enableSense(H owner){
 if(!sensing&&MessageBoxW(owner,L"允许 Helix 在后台读取前台应用的程序路径？仅在本机匹配空间中的独有程序，不读取窗口标题或网页内容。手动切换后将锁定空间。",L"自动识别空间",36)!=6)return;
 sensing=!sensing;locked=0;previous=-1;resetSense();
 if(!WritePrivateProfileStringW(L"Strand",L"Sense",sensing?L"1":L"0",stylePath))
 MessageBoxW(owner,L"无法保存开关，更改仅本次有效。",name,48);
 render();
}
