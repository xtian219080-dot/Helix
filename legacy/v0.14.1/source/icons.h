static int visibleCount(void){return clamp(here->size,0,5);}
static int pitch(void){return here->size>=5?78:98;}
static int rowX(void){return (WIDTH-visibleCount()*pitch())/2;}
static int cardIndex(int id){return id>=20&&id<20+visibleCount()?here->page+id-20:-1;}
static void slide(int step){here->page=clamp(here->page+step,0,here->size>5?here->size-5:0);}
// Only query local file icons. Web entries retain an offline monogram.
typedef struct {H icon;int index;U attributes;W displayName[260],typeName[80];} ShellInfo;
extern I SHGetFileInfoW(W*,U,ShellInfo*,U,U);
extern int DrawIconEx(H,int,int,H,int,int,U,H,U),DestroyIcon(H);
static H icons[5];static int iconScene=-1,iconPage=-1;
static void resetIcons(void){
 for(int i=0;i<5;i++){if(icons[i])DestroyIcon(icons[i]);icons[i]=0;}
 iconScene=-1;
}
static void lookupIcons(void){
 if(scene==iconScene&&here->page==iconPage)return;
 resetIcons();iconScene=scene;iconPage=here->page;
 for(int i=0;i<5;i++){
 int n=here->page+i;if(n>=here->size)break;
 W*path=here->items[n].data.path;if(!localPath(path))continue;
 ShellInfo info={0};if(SHGetFileInfoW(path,0,&info,sizeof info,256))icons[i]=info.icon;
 }
}
static int drawIcon(int i,int x,int y){
 if(!icons[i])return 0;
 GdiFlush();for(int r=0;r<32;r++)for(int c=0;c<32;c++)ink[r*WIDTH+c]=px[(r+y)*WIDTH+c+x];
 int ok=DrawIconEx(mask,0,0,icons[i],32,32,0,0,3);GdiFlush();
 for(int r=0;r<32;r++)for(int c=0;c<32;c++){if(ok)px[(r+y)*WIDTH+c+x]=ink[r*WIDTH+c]&0xffffff;ink[r*WIDTH+c]=0;}
 return ok;
}
