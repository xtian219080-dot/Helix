#include "direct.h"
static int preparation(W*s){
 s=skip(s);
 if(same(s,L"继续工作")||same(s,L"准备工作环境")||same(s,L"启动工作空间"))return scene;
 W *prefixes[]={L"我想继续",L"帮我准备",L"我想",L"准备",L"继续",L"开始"};
 for(int i=0;i<6;i++){
 int n=0;while(prefixes[i][n]&&s[n]==prefixes[i][n])n++;
 if(prefixes[i][n])continue;
 W *title=skip(s+n);int found=-1;
 if(!*title)continue;
 for(int j=0;j<quantity;j++)if(same(title,spaces[j]->p.title)){
 if(found>=0)return -2;
 found=j;
 }
 if(found>=0)return found;
 if(length(title)>=2){
 for(int j=0;j<quantity;j++)if(containsText(spaces[j]->p.title,title)){
 if(found>=0)return -2;
 found=j;
 }
 if(found>=0)return found;
 }
 }
 return -1;
}
static void prepare13(int index){
 if(index<0){MessageBoxW(entry,L"发现同名空间，请从菜单手动选择。",name,48);return;}
 Space*t=spaces[index];
 if(t->session){MessageBoxW(entry,L"这个工作空间已在运行。",name,64);return;}
 if(launchScene>=0)return;
 int n=0;copy(line,L"准备  ·  ");append(line,t->p.title);
 for(int i=0;i<t->size;i++){
 Resource*r=&t->items[i].data;
 if(!r->launch||!*r->path)continue;
 if(++n<=6){append(line,L"\r\n  •  ");append(line,*r->title?r->title:L"未命名资源");}
 }
 if(!n){MessageBoxW(entry,L"此空间还没有随空间启动的资源。请在资源设置中添加。",name,64);return;}
 append(line,L"\r\n\r\n共 ");number(line,n);append(line,L" 项。打开并恢复已绑定的窗口布局？");
 if(MessageBoxW(entry,line,name,36)!=6)return;
 SetWindowTextW(need,L"");closePanel();if(index!=scene)pickScene(index);launch();
}
static void submitNeed(void){
 static W s[4097],draftText[4097];W*body=s;
 GetWindowTextW(need,s,4097);if(!*skip(s)){showPanel(chat);return;}
 if(directOpen(s))return;
 int task=routeNeed(s,&body);
 int index=preparation(s);
 if(index!=-1){prepare13(index);return;}
 if(task>=0&&refersBack(body)){if(count)task=-1;else body=L"";}
 if(task>=0&&permitted(here,LG_ASK,0)){
 beginAsk(2);selectTask(task);SetWindowTextW(askText,body);SetWindowTextW(askHelp,*body?L"已提取材料，可编辑。":L"请粘贴材料，或收起后用 Alt + Shift + S。");SetWindowTextW(need,L"");here->intent[0]=0;return;}
 if(running){MessageBoxW(entry,L"请等当前回答完成。",name,64);return;}
 GetWindowTextW(input,draftText,4097);
 int merge=*draftText!=0;
 if(*draftText&&MessageBoxW(entry,L"追加到已有的对话草稿？",name,36)!=6)return;
 if(!appendDraft(draftText,s)){MessageBoxW(entry,L"合并后超过长度限制，请先处理原草稿。",name,48);return;}
 SetWindowTextW(input,draftText);SetWindowTextW(need,L"");showPanel(chat);
 if(!merge&&(secret[0]||resourceQuery(s)||activityQuery(s)))sendQuestion();
}
static void swapSpace(void){
 H m=CreatePopupMenu();
 AppendMenuW(m,0,1,sensing?L"关闭自动识别":L"开启自动识别…");
 if(sensing)AppendMenuW(m,0,2,locked?L"解除锁定，恢复识别":L"锁定当前空间");
 if(previous>=0)AppendMenuW(m,0,3,L"撤销自动切换并锁定");
 AppendMenuW(m,2048,0,0);
 for(int i=0;i<quantity;i++)AppendMenuW(m,i==scene?8:0,100+i,spaces[i]->p.title);
 int a=popup(entry,m);if(!a)return;
 GetWindowTextW(need,here->intent,4097);
 if(a==1)enableSense(entry);
 if(a==2){locked=!locked;resetSense();previous=-1;}
 if(a==3&&previous>=0)pickScene(previous);
 if(a>=100&&a<100+quantity){pickScene(a-100);if(sensing)locked=1;}
 populate();SetFocus(need);
}
