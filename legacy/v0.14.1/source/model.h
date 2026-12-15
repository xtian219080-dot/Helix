extern H GetProcessHeap(void),HeapAlloc(H,U,I),HeapReAlloc(H,U,H,I),LocalFree(H);
extern int HeapFree(H,U,H),ReadFile(H,H,U,U*,H),MoveFileExW(W*,W*,U),DeleteFileW(W*),GetFileSizeEx(H,I*);
extern U GetFileAttributesW(W*);
typedef struct{U len;unsigned char*p;} Blob;
extern int CryptProtectData(Blob*,H,H,H,H,U,Blob*),CryptUnprotectData(Blob*,H,H,H,H,U,Blob*);
static H allocate(H p,I bytes){
 H h=GetProcessHeap(),v=p?HeapReAlloc(h,8,p,bytes):HeapAlloc(h,8,bytes);
 if(!v){MessageBoxW(0,L"内存不足。",name,16);ExitProcess(7);}return v;
}
static void release(H p){if(p)HeapFree(GetProcessHeap(),0,p);}
static void zero(H p,I len){unsigned char*b=p;while(len--)*b++=0;}
static void move(H dst,const void*src,I len){unsigned char*d=dst;const unsigned char*s=src;while(len--)*d++=*s++;}
static void trimcopy(W*d,W*s,int max){while(*s&&--max)*d++=*s++;*d=0;}
static void append(W*d,W*s){copy(d+length(d),s);}
static void number(W*d,int n){if(n>9)number(d,n/10);W v[]={48+n%10,0};append(d,v);}
typedef struct{Rect area,box;W exe[512];int zoom;} Layout;
typedef struct{W title[80],path[512],ability[192];int launch,share;Layout layout;} Resource;
typedef struct{Resource data;H handle,placed;U pid;int waiting;} Item;
typedef struct{W title[48],role[48],instructions[2048];int keep;} Profile;
typedef struct{Profile p;U ligase;H session;Item*items;int size,capacity,page,turnCount;W draft[4097],intent[4097];W (*messages)[LIMIT];} Space;
static Space **spaces,editor;static int quantity,editing,offset,selected,launchScene=-1;
static W line[1200],database[540],temporary[550];
#define here (spaces[scene])
static Item*push(Space*s){
 if(s->size==s->capacity){s->capacity=s->capacity?s->capacity*2:8;s->items=allocate(s->items,sizeof(Item)*(I)s->capacity);}
 Item*t=s->items+s->size++;zero(t,sizeof *t);return t;
}
static Space*create(void){
 spaces=allocate(spaces,(I)(quantity+1)*sizeof(Space*));Space*s=allocate(0,sizeof(Space));
 spaces[quantity++]=s;s->ligase=9;copy(s->p.role,L"学习伙伴");s->p.keep=1;return s;
}
static void dispose(Space*s){release(s->items);release(s->messages);release(s);}
static void ensureChat(Space*s){if(!s->messages)s->messages=allocate(0,8*LIMIT*sizeof(W));}
static void cloneResources(Space*dst,Space*src){
 dst->p=src->p;
 for(int i=0;i<src->size;i++)*push(dst)=src->items[i];
}
static void removeItem(Space*s,int n){
 for(int i=n+1;i<s->size;i++)s->items[i-1]=s->items[i];
 s->size--;
}
static int validRect(Rect r){
 return r.x>=-100000&&r.y>=-100000&&r.r<=100000&&r.b<=100000&&r.r-r.x>=48&&r.b-r.y>=48;
}
static int website(W*s){
 W *prefix=L"https://";while(*prefix)if(*s++!=*prefix++)return 0;
 if(!*s||*s=='/'||*s=='?')return 0;
 while(*s){if(*s<=32||*s=='"'||*s==92)return 0;s++;}
 return 1;
}
static int localPath(W*s){return ((s[0]|32)>='a'&&(s[0]|32)<='z'&&s[1]==':'&&s[2]==92);}
static int allowed(W*s){
 if(website(s)||localPath(s))return 1;
 for(int i=0;i<12;i++)if(same(s,resources[i]))return 1;
 return 0;
}
static W*base(W*s){W*t=s;while(*s){if(*s==92)t=s+1;s++;}return t;}
static void migrate(void){
 GetPrivateProfileStringW(section,L"Endpoint",L"",endpoint,512,ini);
 GetPrivateProfileStringW(section,L"Model",L"",model,128,ini);
 int active=GetPrivateProfileIntW(section,L"spaces05",7,ini)&63;if(!active)active=7;
 int prev=GetPrivateProfileIntW(section,L"scene",0,ini);
 W k[]=L"positionA",path[512];
 for(int i=0;i<6;i++)if(active&(1<<i)){
 if(prev==i)scene=quantity;
 Space*s=create();
 if(i==0){copy(s->p.role,L"医学助教");copy(s->p.instructions,L"先听我描述困惑，了解我的基础。每次只问一个关键问题，给我思考和复述的机会，再指出遗漏。");}
 if(i==1)copy(s->p.role,L"编程搭档");
 if(i==2)copy(s->p.role,L"动画导演");
 spaceKey[5]=65+i;GetPrivateProfileStringW(section,spaceKey,defaults[i],s->p.title,48,ini);
 for(int j=i*4;j<i*4+4;j++){
 key[4]=titleKey[5]=k[8]=65+j;GetPrivateProfileStringW(section,key,L"",path,512,ini);
 W*dest=*path?path:resources[j];if(!allowed(dest))continue;
 Item*t=push(s);Resource*r=&t->data;copy(r->path,dest);r->launch=1;
 GetPrivateProfileStringW(section,titleKey,L"",r->title,80,ini);
 if(!r->title[0])trimcopy(r->title,!*path&&j<12?labels[j]:base(dest),80);
 Layout*l=&r->layout;
 if(!GetPrivateProfileStructW(section,k,l,sizeof *l,ini)||!validRect(l->area)||!validRect(l->box))zero(l,sizeof *l);
 l->exe[511]=0;
 }
 }
}
typedef struct{unsigned char*p;I size,pos;int read,fail;} Stream;
static void block(Stream*b,H p,I n){
 if(b->fail)return;
 if(n<0||n>0x7fffffff-b->pos){b->fail=1;return;}
 if(b->read){if(n>b->size-b->pos){b->fail=1;return;}move(p,b->p+b->pos,n);}
 else{if(n>b->size-b->pos){b->size=(b->pos+n)*2+128;b->p=allocate(b->p,b->size);}move(b->p+b->pos,p,n);}
 b->pos+=n;
}
#define io(x) block(b,&(x),sizeof(x))
static int archive(Stream*b){
 U magic=0x38014c48;int num=quantity,idx=scene;
 io(magic);io(num);io(idx);io(endpoint);io(model);if(endpoint[511]||model[127])return 0;
 if(b->fail||(magic!=0x36014c48&&magic!=0x38014c48)||num<1||idx<0||idx>=num)return 0;
 for(int i=0;i<num;i++){
 Space*s=b->read?create():spaces[i];io(s->p);if(magic==0x38014c48){io(s->ligase);s->ligase&=15;}int n=s->size;io(n);
 if(b->fail||n<0||s->p.title[47]||s->p.role[47]||s->p.instructions[2047])return 0;
 for(int j=0;j<n;j++){
 Item*t=b->read?push(s):&s->items[j];Resource*r=&t->data;io(*r);
 if(b->fail||r->path[511]||r->title[79]||r->ability[191]||r->layout.exe[511])return 0;
 if(r->layout.exe[0]&&(!validRect(r->layout.area)||!validRect(r->layout.box)))return 0;
 }
 int c=s->p.keep?s->turnCount:0;io(c);if(b->fail||c<0||c>8||c%2)return 0;
 if(c)ensureChat(s);
 for(int j=0;j<c;j++){
 int len=b->read?0:length(s->messages[j]);io(len);
 if(b->fail||len<0||len>=LIMIT)return 0;
 block(b,s->messages[j],len*2);if(b->read)s->messages[j][len]=0;
 }
 if(b->read)s->turnCount=c;
 }
 if(b->read)scene=idx;
 return !b->fail&&(!b->read||b->pos==b->size);
}
#undef io
static int persist(void){
 Stream b={0};int ok=archive(&b);Blob out={0},src={(U)b.pos,b.p};
 if(ok)ok=CryptProtectData(&src,0,0,0,0,1,&out);
 release(b.p);if(!ok)return 0;
 H f=CreateFileW(temporary,0x40000000,0,0,2,128,0);U written=0;
 ok=f!=(H)-1&&WriteFile(f,out.p,out.len,&written,0)&&written==out.len;
 if(f!=(H)-1)CloseHandle(f);
 LocalFree(out.p);
 if(ok&&MoveFileExW(temporary,database,9))return 1;
 DeleteFileW(temporary);return 0;
}
static void save(void){if(!persist())MessageBoxW(0,L"本次更改未能保存到磁盘，请检查剩余空间及权限。",name,48);}
static int restore(void){
 if(GetFileAttributesW(database)==(U)-1){migrate();save();return 1;}
 H f=CreateFileW(database,0x80000000,1,0,3,128,0);if(f==(H)-1)return 0;
 I size=0;U got=0;
 if(!GetFileSizeEx(f,&size)||size<1||size>0x7fffffff){CloseHandle(f);return 0;}
 Blob src={(U)size,allocate(0,size)},out={0};
 int ok=ReadFile(f,src.p,src.len,&got,0)&&got==src.len&&CryptUnprotectData(&src,0,0,0,0,1,&out);
 CloseHandle(f);release(src.p);if(!ok)return 0;
 Stream b={out.p,out.len,0,1,0};ok=archive(&b);LocalFree(out.p);return ok;
}
