extern H GlobalAlloc(U,I),GlobalFree(H),SetClipboardData(U,H);
extern int EmptyClipboard(void);
static H lgHub,askPane,askText,askCustom,askHint,askTabs[4],askButtons[3],toggles[4],scope,askHelp,hotInfo,askLaunch;
static W material[4097],requestText[4097],customText[513],merged[4097];
static int askRegistered,activeTask,askReturn;
static U grants[]={LG_ASK,LG_CLIP,LG_WEB,LG_PIN};
static void clearAsk(void){
 SetWindowTextW(askText,L"");SetWindowTextW(askCustom,L"");
 zero(material,sizeof material);zero(customText,sizeof customText);zero(requestText,sizeof requestText);zero(merged,sizeof merged);
}
static void hubRefresh(void){
 EnableWindow(askLaunch,permitted(here,LG_ASK,0));
 copy(line,L"当前空间   /   ");append(line,here->p.title);SetWindowTextW(scope,line);
 for(int i=0;i<4;i++){
 SetWindowTextW(toggles[i],here->ligase&grants[i]?L"已开启":L"已关闭");
 EnableWindow(toggles[i],!i||permitted(here,LG_ASK,0));}
 SetWindowTextW(hotInfo,!askRegistered?L"快捷键被占用，可从这里处理材料。":L"Alt + Shift + Q  处理材料");
}
static void toggleGrant(int i){
 if(i<0||i>=4||(!permitted(here,LG_ASK,0)&&i))return;
 here->ligase^=grants[i];
 if(i==0&&!(here->ligase&LG_ASK))here->ligase=0;
 if(!i&&!(here->ligase&LG_ASK))clearAsk();
 cached=-100;hubRefresh();save();
}
static void selectTask(int i){
 activeTask=i;
 const Ligase*l=plugin(LG_ASK);
 for(int j=0;j<4;j++){copy(line,j==i?L"• ":L"");append(line,l->actions[j]);SetWindowTextW(askTabs[j],line);}
 ShowWindow(askCustom,i==3?8:0);ShowWindow(askHint,i==3?0:8);
 SetWindowTextW(askHint,l->instructions[i]);
 if(i==3)SetFocus(askCustom);
}
static int takeClipboard(void){
 if(!permitted(here,LG_ASK,LG_CLIP))return 0;
 if(!OpenClipboard(askPane))return 0;
 H h=GetClipboardData(13);int result=0;
 if(h){
 I max=GlobalSize(h)/2;W*s=GlobalLock(h);
 if(s){int i=0;while(i<max&&i<=4096&&s[i])i++;
 if(i>4096)result=-1;
 else if(i&&i<max){move(material,s,(i+1)*2);result=1;}
 GlobalUnlock(h);}
 }
 CloseClipboard();return result;
}
static void beginAsk(int fromHub){
 if(!permitted(here,LG_ASK,0)){showPanel(lgHub);return;}
 askReturn=fromHub==1;clearAsk();selectTask(0);
 int clipAllowed=fromHub!=2&&permitted(here,LG_ASK,LG_CLIP);
 int ok=clipAllowed?takeClipboard():0;
 SetWindowTextW(askText,ok==1?material:L"");
 SetWindowTextW(askHelp,ok<0?L"内容超过 4096 字，请手动粘贴较短选段。":ok?L"已读入剪贴板，可编辑下方内容。":L"输入或粘贴材料。网页转交可在「权限」开启。");
 for(int i=1;i<3;i++)EnableWindow(askButtons[i],permitted(here,LG_ASK,LG_WEB));
 showPanel(askPane);SetFocus(askText);SendMessageW(askText,177,-1,-1);
}
static int copyForWeb(W*s){
 I bytes=(length(s)+1)*2;
 H h=GlobalAlloc(2,bytes);if(!h)return 0;
 H p=GlobalLock(h);if(!p){GlobalFree(h);return 0;}
 move(p,s,bytes);GlobalUnlock(h);
 if(!OpenClipboard(askPane)){GlobalFree(h);return 0;}
 int done=EmptyClipboard()&&SetClipboardData(13,h);
 CloseClipboard();if(!done)GlobalFree(h);return done;
}
static void handoff(int route){
 if(route<0||route>2||!permitted(here,LG_ASK,route?LG_WEB:0))return;
 GetWindowTextW(askText,material,4097);GetWindowTextW(askCustom,customText,513);
 int ok=assemble(plugin(LG_ASK),activeTask,material,customText,requestText);
 if(ok!=1){MessageBoxW(askPane,ok?L"指令和材料合计超过 4096 字，请缩短。":L"请先输入问题或材料。",name,48);return;}
 if(route==TO_DRAFT){
 GetWindowTextW(input,merged,4097);
 if(*merged){
 if(length(merged)+4+length(requestText)>4096){MessageBoxW(askPane,L"原草稿加上问题会超长，请先处理原草稿。",name,48);return;}
 if(MessageBoxW(askPane,L"当前对话有未发送的草稿，追加到末尾吗？",name,36)!=6)return;
 }
 if(!appendDraft(merged,requestText))return;
 SetWindowTextW(input,merged);clearAsk();showPanel(chat);
 SendMessageW(input,177,-1,-1);SendMessageW(input,183,0,0);return;
 }
 if(!copyForWeb(requestText)){MessageBoxW(askPane,L"复制失败，请稍后重试。",name,48);return;}
 if(ShellExecuteW(askPane,L"open",aiSites[route-1],0,0,1)<=32){MessageBoxW(askPane,L"已复制，请手动打开网页并粘贴。",name,64);return;}
 closePanel();
}
static void ligaseControls(H inst){
 const Ligase*l=plugin(LG_ASK);
 lgHub=makePane(inst,480,L"HelixLigaseHub08");askPane=makePane(inst,480,L"HelixAsk08");
 child(lgHub,L"材料处理权限",0,20,14,272,32,0);child(lgHub,L"返回",20,330,14,72,32,0);
 scope=child(lgHub,L"",0,20,55,382,26,0);
 copy(line,l->title);append(line,L"    /    ");append(line,l->author);append(line,L"  ·  v");append(line,l->version);
 child(lgHub,line,0,20,95,265,36,0);
 toggles[0]=child(lgHub,L"",110,302,94,100,36,0);
 child(lgHub,L"把材料变成可编辑的问题，由你选择交给谁。",0,20,138,380,26,0);
 W*descs[]={L"处理材料 时读取剪贴板文本",L"允许复制并打开 AI 网页",L"在首页显示材料处理"};
 for(int i=0;i<3;i++){
 child(lgHub,descs[i],0,20,183+i*54,276,36,0);
 toggles[i+1]=child(lgHub,L"",111+i,302,183+i*54,100,36,0);
 }
 child(lgHub,L"权限仅在本空间生效。关闭材料处理会重置其权限。",0,18,350,390,27,0);
 hotInfo=child(lgHub,L"",0,18,376,384,25,0);
 askLaunch=child(lgHub,L"处理材料",114,18,409,384,46,0);
 child(askPane,L"处理材料",0,18,14,240,32,0);
 child(askPane,L"权限",115,295,14,60,32,0);child(askPane,L"×",23,364,14,38,32,0);
 askHelp=child(askPane,L"",0,18,52,384,28,0);
 askText=child(askPane,L"",0,18,86,384,145,4097);SendMessageW(askText,197,4096,0);
 for(int i=0;i<4;i++)askTabs[i]=child(askPane,l->actions[i],120+i,18+i*97,243,92,34,0);
 askHint=CreateWindowExW(0,L"STATIC",L"",0x50000080,9,280,384,54,askPane,0,inst,0);
 if(!askHint)ExitProcess(4);
 SendMessageW(askHint,48,(I)small,0);
 askCustom=child(askPane,L"",0,18,286,384,60,4097);SendMessageW(askCustom,197,512,0);
 askButtons[0]=child(askPane,L"继续到对话草稿 →",124,18,356,384,42,0);
 askButtons[1]=child(askPane,L"复制并打开 ChatGPT",125,18,410,188,42,0);
 askButtons[2]=child(askPane,L"复制并打开 Gemini",126,214,410,188,42,0);
}
