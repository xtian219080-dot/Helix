// Import sources feed only the draft. No implicit launch or AI sharing.
extern void DragAcceptFiles(H,int),DragFinish(H);
extern U DragQueryFileW(H,U,W*,U);
extern H GetClipboardData(U),GlobalLock(H),FindFirstFileW(W*,H);
extern I GlobalSize(H);
extern int OpenClipboard(H),CloseClipboard(void),GlobalUnlock(H),FindNextFileW(H,H),FindClose(H),SHGetFolderPathW(H,int,H,U,W*);
typedef struct{U attrs,rest[10];W file[260],shortName[14];} FindData;
_Static_assert(sizeof(FindData)==592,"find data");
typedef struct{W title[160],path[512];int source,index,picked;} Option;
static Option*options;static int optionCount,sourceType,filtering;
static H quickHint,picker,filter,choices,summary,sourceHeader,details[10],advanced;
static W query[512],clip[65536],scratch[512],captionText[80];
static int expanded;
static W lower(W c){return c>='A'&&c<='Z'?c+32:c;}
static int containsText(W*s,W*q){
 if(!*q)return 1;
 for(;*s;s++){int j=0;while(q[j]&&lower(s[j])==lower(q[j]))j++;if(!q[j])return 1;}
 return 0;
}
static int suffixIs(W*s,W*ext){int d=length(s)-length(ext);return d>=0&&containsText(s+d,ext);}
static void shortTitle(W*out,W*path){
 if(website(path)){
 int i=0;path+=8;
 while(*path&&*path!='/'&&*path!='?'&&*path!='#'&&i<79)out[i++]=*path++;
 out[i]=0;return;
 }
 trimcopy(out,base(path),80);
 if(suffixIs(out,L".lnk")||suffixIs(out,L".exe")||suffixIs(out,L".url"))out[length(out)-4]=0;
 if(!out[0])trimcopy(out,path,80);
}
static int duplicate(Space*s,W*path,W*title){
 for(int i=0;i<s->size;i++){
 Resource*r=&s->items[i].data;
 if(same(path,r->path)&&(*path||same(r->title,title)))return 1;
 }return 0;
}
static int importPath(W*path){
 if(!allowed(path)||length(path)>511||duplicate(&editor,path,L""))return 0;
 Item*t=push(&editor);copy(t->data.path,path);shortTitle(t->data.title,path);t->data.launch=1;return 1;
}
static int importLines(W*s){
 int added=0;while(*s){
 while(*s&&*s<=32)s++;
 W*p=s;while(*s&&*s!=10&&*s!=13)s++;
 if(*s)*s++=0;
 int n=length(p);while(n&&p[n-1]<=32)p[--n]=0;
 if(n>=2&&*p==34&&p[n-1]==34){p[n-1]=0;p++;}
 if(*p)added+=importPath(p);
 }return added;
}
static int pathsFromDrop(H drop){
 U n=DragQueryFileW(drop,(U)-1,0,0);int added=0;
 for(U i=0;i<n;i++)if(DragQueryFileW(drop,i,0,0)<512&&DragQueryFileW(drop,i,scratch,512))added+=importPath(scratch);
 return added;
}
static void reportImport(int added){
 listItems(added?editor.size-added:selected);
 if(!added)SetWindowTextW(editorTitle,L"未添加 · 已存在或格式不支持");
 else{copy(line,L"已加入草稿 · ");number(line,added);append(line,L" 项");SetWindowTextW(editorTitle,line);}
}
static void pasteResources(void){
 getFields();int added=0;
 if(OpenClipboard(space)){
 H drop=GetClipboardData(15);
 if(drop)added=pathsFromDrop(drop);
 else{
 H text=GetClipboardData(13);
 if(text){I bytes=GlobalSize(text);W*p=GlobalLock(text);
 if(p){if(bytes>=2&&bytes<=sizeof clip){move(clip,p,bytes);clip[bytes/2-1]=0;added=importLines(clip);zero(clip,bytes);}GlobalUnlock(text);}}
 }
 CloseClipboard();
 }
 reportImport(added);
}
static void dropResources(H drop){
 if(!busy&&launchScene<0){
 if(current!=space)draft(0,0);
 if(current==space){getFields();reportImport(pathsFromDrop(drop));}
 }
 DragFinish(drop);
}
static void addOption(W*title,W*path,int src,int index){
 if(!(optionCount%64))options=allocate(options,(I)(optionCount+64)*sizeof(Option));
 Option*o=options+optionCount++;trimcopy(o->title,title,160);copy(o->path,path);o->source=src;o->index=index;o->picked=0;
}
static void shortcuts(W*dir,int depth){
 if(depth>24||length(dir)>505)return;
 W*path=allocate(0,1024);FindData fd;copy(path,dir);append(path,L"\\*");
 H h=FindFirstFileW(path,&fd);
 if(h!=(H)-1){
 do{
 if(fd.file[0]=='.'||(fd.attrs&1024)||length(dir)+length(fd.file)>510)continue;
 copy(path,dir);append(path,L"\\");append(path,fd.file);
 if(fd.attrs&16)shortcuts(path,depth+1);
 else if(suffixIs(path,L".lnk")||suffixIs(path,L".url")){
 shortTitle(captionText,path);addOption(captionText,path,0,0);
 }
 }while(FindNextFileW(h,&fd));FindClose(h);
 }
 release(path);
}
static void collect(void){
 int n=SendMessageW(choices,0x18b,0,0);
 for(int i=0;i<n;i++){
 int k=SendMessageW(choices,0x199,i,0);if(k>=0&&k<optionCount)options[k].picked=SendMessageW(choices,0x187,i,0)>0;
 }
}
static void showCount(void){
 int n=0;for(int i=0;i<optionCount;i++)n+=options[i].picked;
 copy(line,L"已选 ");number(line,n);append(line,L" 项 · 单击可多选");SetWindowTextW(summary,line);
}
static void filterOptions(void){
 if(filtering)return;
 filtering=1;collect();GetWindowTextW(filter,query,512);
 SendMessageW(choices,11,0,0);SendMessageW(choices,0x184,0,0);
 for(int i=0;i<optionCount;i++){
 Option*o=options+i;
 if(!containsText(o->title,query)&&!containsText(o->path,query))continue;
 int k=SendMessageW(choices,0x180,0,(I)o->title);if(k<0)continue;
 SendMessageW(choices,0x19a,k,i);if(o->picked)SendMessageW(choices,0x185,1,k);
 }
 SendMessageW(choices,11,1,0);InvalidateRect(choices,0,1);showCount();filtering=0;
}
static void openSource(int source){
 getFields();filtering=1;optionCount=0;sourceType=source;SendMessageW(choices,0x184,0,0);SetWindowTextW(filter,L"");
 if(source==0){
 if(!SHGetFolderPathW(0,2,0,0,scratch))shortcuts(scratch,0);
 if(!SHGetFolderPathW(0,23,0,0,scratch))shortcuts(scratch,0);
 }else if(source==1){
 scan();for(int i=0;i<total;i++)if(!systemInput(windows[i].exe))addOption(windows[i].title,windows[i].exe,0,i);
 }else{
 for(int i=0;i<quantity;i++)for(int j=0;j<spaces[i]->size;j++){
 Resource*r=&spaces[i]->items[j].data;
 copy(line,spaces[i]->p.title);append(line,L"  /  ");append(line,r->title);addOption(line,r->path,i,j);
 }}
 SetWindowTextW(sourceHeader,source==0?L"搜索开始菜单应用":source==1?L"导入正在运行的窗口":L"跨空间资源库");
 filtering=0;filterOptions();showPanel(picker);SetFocus(filter);
}
static void reuseResource(Resource*r){
 Item*t=push(&editor);t->data=*r;t->data.launch=0;t->data.share=0;zero(&t->data.layout,sizeof(Layout));
}
static void importChosen(void){
 collect();int added=0;
 for(int i=0;i<optionCount;i++){
 Option*o=options+i;if(!o->picked)continue;
 if(sourceType==0)added+=importPath(o->path);
 else if(sourceType==1){
 Candidate*c=windows+o->index;int dup=0;
 for(int j=0;j<editor.size;j++)if(editor.items[j].handle==c->handle)dup=1;
 if(dup)continue;
 Item*t=push(&editor);copy(t->data.path,o->path);shortTitle(t->data.title,o->path);t->data.launch=1;bindWindow(t,c);added++;
 }else{
 Resource*r=&spaces[o->source]->items[o->index].data;
 if(duplicate(&editor,r->path,r->title))continue;
 reuseResource(r);added++;
 }}
 showPanel(space);reportImport(added);
}
static void chooseImport(void){
 H m=CreatePopupMenu();
 AppendMenuW(m,0,1,L"搜索应用…");AppendMenuW(m,0,2,L"从正在运行的窗口导入…");AppendMenuW(m,0,3,L"从其他工作空间复用…");
 AppendMenuW(m,2048,0,0);AppendMenuW(m,0,4,L"粘贴网址或文件    Ctrl + V");AppendMenuW(m,0,5,L"选择文件…");AppendMenuW(m,0,6,L"手动登记资源");
 int id=popup(space,m);
 if(id>=1&&id<=3)openSource(id-1);
 if(id==4)pasteResources();
 if(id==5){getFields();Picker p={0};pickFile[0]=0;p.size=sizeof p;p.owner=space;p.file=pickFile;p.len=512;p.filter=L"应用或文件\0*.*\0";p.flags=0x81808;
 busy=1;int ok=GetOpenFileNameW(&p);busy=0;if(ok)reportImport(importPath(pickFile));}
 if(id==6)addResource();
}
static void expandOptions(int on){
 expanded=on;ShowWindow(quickHint,on?0:8);
 for(int i=0;i<10;i++)ShowWindow(details[i],on?8:0);
 SetWindowTextW(advanced,on?L"收起详情   ▴":L"编辑资源与权限   ▾");
}
