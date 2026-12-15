static H hub,space,persona,spaceName,itemName,itemPath,itemAbility,autoBtn,shareBtn,bindBtn,roleName,roleText,keepBtn,spaceInfo,editorTitle,hubName;
static int loading,keep,returnChat;
static W pickFile[512];
static void showPanel(H dlg);
static void closePanel(void);
static void refresh(void);
static void pickScene(int n);
static void backHome(void);

static void draft(int kind,int index);
static void expandOptions(int on);
static void goBack(void);
static int popup(H owner,H m){
 Pt p;GetCursorPos(&p);busy=1;int id=TrackPopupMenu(m,258,p.x,p.y,0,owner,0);DestroyMenu(m);busy=0;return id;
}
extern int InvalidateRect(H,H,int);
static int suffixIs(W*,W*);
#include "cards.h"
static void freeDraft(void){release141();release(editor.items);zero(&editor,sizeof editor);selected=-1;}
extern int InvalidateRect(H,H,int);
static void getFields(void){
 if(loading||selected<0||selected>=editor.size)return;
 Resource*r=&editor.items[selected].data;
 GetWindowTextW(itemName,r->title,80);GetWindowTextW(itemPath,pickFile,512);
 if(!same(r->path,pickFile)){copy(r->path,pickFile);if(!same(r->layout.exe,pickFile)){editor.items[selected].handle=0;if(editing>=0)zero(&r->layout,sizeof(Layout));}}
 GetWindowTextW(itemAbility,r->ability,192);
}
static void fields(void){
 loading=1;int ok=selected>=0&&selected<editor.size;
 Resource*r=ok?&editor.items[selected].data:0;
 SetWindowTextW(itemName,ok?r->title:L"");SetWindowTextW(itemPath,ok?r->path:L"");SetWindowTextW(itemAbility,ok?r->ability:L"");
 SetWindowTextW(autoBtn,ok&&r->launch?L"随空间启动 · 开":L"随空间启动 · 关");
 SetWindowTextW(shareBtn,ok&&r->share?L"AI 可见 · 开":L"AI 可见 · 关");
 SetWindowTextW(bindBtn,ok&&r->layout.exe[0]?L"已绑定窗口":L"布局…");
 H controls[]={itemName,itemPath,itemAbility,autoBtn,shareBtn,bindBtn};for(int i=0;i<6;i++)EnableWindow(controls[i],ok);
 loading=0;
}
static void listItems(int idx){
 loading=1;selected=editor.size?clamp(idx,0,editor.size-1):-1;
 cards141();fields();
}
static void page141(int direction){
 int i=first141+direction*4;
 if(i<0||i>=editor.size)return;
 getFields();listItems(i);
}
static void draft(int kind,int index){
 if(launchScene>=0){MessageBoxW(hub,L"请等窗口排列结束。",name,64);return;}
 freeDraft();editing=kind==0?scene:-1;
 if(kind==0||kind==3)cloneResources(&editor,here);
 if(kind==3){trimcopy(editor.p.title,here->p.title,42);append(editor.p.title,L" 副本");}
 if(kind==1||kind==2){copy(editor.p.title,kind==1?L"新工作空间":L"当前桌面");copy(editor.p.role,L"学习伙伴");editor.p.keep=1;}
 if(kind==2)fromDesktop();
 SetWindowTextW(editorTitle,kind==2?L"桌面草稿 · 核对后保存":kind?L"新建工作空间":L"编辑工作空间");
 SetWindowTextW(spaceName,editor.p.title);listItems(index);expandOptions(0);showPanel(space);
 if(kind==2)MessageBoxW(space,L"已读取可见、非最小化窗口的程序与位置。请移除无关项，并把浏览器或文档的程序路径换成具体网址或文件。取消不会保存。",name,64);
}
static void addResource(void){
 getFields();Item*t=push(&editor);t->data.launch=1;listItems(editor.size-1);expandOptions(1);SetFocus(itemName);
}
static void browse(void){
 if(selected<0)addResource();
 Picker p={0};pickFile[0]=0;p.size=sizeof p;p.owner=space;p.file=pickFile;p.len=512;
 p.filter=L"本地应用或文件\0*.*\0";p.flags=0x1808;
 busy=1;int ok=GetOpenFileNameW(&p);busy=0;if(!ok)return;
 SetWindowTextW(itemPath,pickFile);SetWindowTextW(itemName,base(pickFile));getFields();listItems(selected);
}
static void bindSelected(void){
 if(selected<0)return;
 getFields();scan();H m=CreatePopupMenu();AppendMenuW(m,0,1,L"解除布局绑定");
 for(int i=0;i<total;i++)if(!IsIconic(windows[i].handle))AppendMenuW(m,0,2+i,windows[i].title);
 int v=popup(space,m);Item*t=editor.items+selected;
 if(v==1){zero(&t->data.layout,sizeof(Layout));t->handle=0;}
 else if(v>=2&&v<total+2&&!bindWindow(t,windows+v-2))MessageBoxW(space,L"无法读取该窗口位置。",name,48);
 listItems(selected);
}
static void editItem(int id){
 getFields();int j=selected;if(j<0)return;
 Item*t=editor.items+j;
 if(id==35){removeItem(&editor,j);}
 if(id==38)t->data.launch=!t->data.launch;
 if(id==39)t->data.share=!t->data.share;
 listItems(j);
}
static void commit(void){
 getFields();GetWindowTextW(spaceName,editor.p.title,48);
 if(!*skip(editor.p.title)){SetFocus(spaceName);return;}
 for(int i=0;i<editor.size;i++){
 Resource*r=&editor.items[i].data;
 if(!*r->path){r->launch=0;zero(&r->layout,sizeof(Layout));editor.items[i].handle=0;}
 if(!*skip(r->title)||(*r->path&&!allowed(r->path))){listItems(i);expandOptions(1);SetWindowTextW(editorTitle,L"检查名称、网址或本地路径");SetFocus(*skip(r->title)?itemPath:itemName);return;}
 }
 Space*s=editing<0?create():spaces[editing];release(s->items);
 s->items=editor.items;s->p=editor.p;s->size=editor.size;s->capacity=editor.capacity;s->page=0;
 resetIcons();editor.items=0;freeDraft();pickScene(editing<0?quantity-1:editing);backHome();
}
static void dropSpace(void){
 if(quantity<2||running||launchScene>=0){MessageBoxW(hub,L"请至少保留一个空间，并等待当前任务结束。",name,64);return;}
 if(MessageBoxW(hub,L"删除当前工作空间及其对话？不会删除实际文件。",name,36)!=6)return;
 resetIcons();untrack(here);dispose(here);for(int i=scene+1;i<quantity;i++)spaces[i-1]=spaces[i];quantity--;scene=-1;pickScene(0);backHome();
}
static void editPersona(void){
 SetWindowTextW(roleName,here->p.role);SetWindowTextW(roleText,here->p.instructions);keep=here->p.keep;
 SetWindowTextW(keepBtn,keep?L"本地记忆 · 开":L"本地记忆 · 关");showPanel(persona);
}
static void commitRole(void){
 GetWindowTextW(roleName,here->p.role,48);GetWindowTextW(roleText,here->p.instructions,2048);here->p.keep=keep;
 save();showPanel(returnChat?chat:hub);
}
