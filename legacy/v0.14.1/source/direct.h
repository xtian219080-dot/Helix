// Local dispatch. Compare full labels and unambiguous .exe/.lnk aliases.
static W*openName(W*s){
 s=skip(s);
 if(s[0]==L'帮'&&s[1]==L'我')s=skip(s+2);
 if(s[0]==L'我'&&s[1]==L'想')s=skip(s+2);
 if(s[0]!=L'打'||s[1]!=L'开')return 0;
 s=skip(s+2);if(*s==':'||*s==L'：')s=skip(s+1);
 return s;
}
static int alias141(W*q,W*s){
 int n=length(q);
 if(!n||length(s)!=n+4||(!suffixIs(s,L".exe")&&!suffixIs(s,L".lnk")))return 0;
 for(int i=0;i<n;i++)if(lower(s[i])!=lower(q[i]))return 0;
 return 1;
}
static int match141(Resource*r,W*s){
 return *r->path&&allowed(r->path)&&(pathMatch(s,r->title)||alias141(s,r->title)||(localPath(r->path)&&alias141(s,base(r->path))));
}
static W *openTarget(W*s,int*ambiguous){
 *ambiguous=0;s=openName(s);if(!s)return 0;
 if(!*s)return L"";
 W *found=0;
 for(int i=0;i<quantity;i++)for(int j=0;j<spaces[i]->size;j++){
 Resource*r=&spaces[i]->items[j].data;
 if(!match141(r,s))continue;
 if(found&&!same(found,r->path)){*ambiguous=1;return L"";}
 found=r->path;
 }
 if(found)return found;
 if(pathMatch(s,L"ChatGPT"))return aiSites[0];
 if(pathMatch(s,L"Gemini"))return aiSites[1];
 for(int i=0;i<12;i++)if(pathMatch(s,labels[i]))return resources[i];
 if(length(s)<512&&website(s))return s;
 return L"";
}
static void openConfirmed(W*path){
 if(localPath(path)&&MessageBoxW(entry,path,L"确认打开本地资源",36|256)!=6)return;
 if(ShellExecuteW(entry,L"open",path,0,0,1)<=32){lookupShow(3);return;}
 SetWindowTextW(need,L"");closePanel();
}
static void choose141(void){
 static W text[4097];GetWindowTextW(need,text,4097);
 W*q=openName(text);if(!q)return;
 H menu=CreatePopupMenu();int n=0;
 for(int i=0;i<quantity;i++)for(int j=0;j<spaces[i]->size;j++){
 Resource*r=&spaces[i]->items[j].data;if(!match141(r,q))continue;
 copy(line,spaces[i]->p.title);append(line,L"  ·  ");append(line,r->path);
 AppendMenuW(menu,0,++n,line);
 }
 int pick=popup(entry,menu);if(!pick)return;
 for(int i=0;i<quantity;i++)for(int j=0;j<spaces[i]->size;j++){
 Resource*r=&spaces[i]->items[j].data;
 if(match141(r,q)&&!--pick){openConfirmed(r->path);return;}
 }
}
static int directOpen(W*s){
 int end=length(s);while(end&&s[end-1]<=32)s[--end]=0;
 int ambiguous;W*path=openTarget(s,&ambiguous);
 if(!path)return 0;
 if(!*path){lookupShow(ambiguous?2:1);return 1;}
 openConfirmed(path);return 1;
}
