#include "mark.h"
static U painted[WIDTH*HEIGHT];

static void gear(U color){
 for(int j=-10;j<=10;j++)for(int i=-10;i<=10;i++){
 int samples=0;
 for(int y=-3;y<=3;y+=2)for(int x=-3;x<=3;x+=2){
 int a=i*8+x,b=j*8+y,r=a*a+b*b;
 int tooth=(a<13&&a> -13)||(b<13&&b> -13)||(a-b<18&&a-b> -18)||(a+b<18&&a+b> -18);
 samples+=r>=24*24&&r<=(tooth?76*76:57*57);
 }
 U*q=px+(20+j)*WIDTH+347+i;*q=mix(*q,color,samples*16);
 }}
static void panel(void){
 lookupIcons();U *save=px;px=painted;
 for(int y=0;y<HEIGHT;y++){
 U c=mix(0x282939,0x10111b,y*256/HEIGHT);
 for(int x=0;x<WIDTH;x++)px[y*WIDTH+x]=c;
 }
 label(47,5,60,31,L"Helix",0xf5f6ff,1);
 pill(109,7,33,27,12,hot==8?0x484e67:0x36384c);
 label(109,6,33,28,L"＋",0xdce4ff,1);
 pill(147,7,56,27,12,hot==17?0x575a88:0x3c405f);
 label(147,7,56,27,permitted(here,LG_ASK,LG_PIN)?L"提问":L"权限",0xe6eaff,0);
 line[0]=0;
 if(here->size>5){
 number(line,here->page+1);append(line,L"–");number(line,here->page+5);append(line,L" / ");number(line,here->size);
 label(204,5,29,30,L"‹",here->page?0xf0f3ff:0x78788b,1);
 label(231,5,68,30,line,0xc3c9de,0);
 label(297,5,29,30,L"›",here->page+5<here->size?0xf0f3ff:0x78788b,1);
 }
 gear(hot==9?0xffffff:0xc4cbe3);
 label(371,5,32,31,L"×",hot==10?0xffffff:0xb9bfda,1);
 pill(16,44,388,36,16,0x181924);
 for(int i=0;i<3;i++){
 int x=19+i*128,n=offset+i;
 if(scene==n||hot==i)pill(x,47,126,30,14,scene==n?0xd5dfff:0x343747);
 label(x,47,126,30,n>=quantity?(n==quantity?L"＋ 新建":L""):spaces[n]->p.title,scene==n?0x171a31:0xd1d4e6,0);
 }
 U tones[]={0x9ad6ff,0xb9a7ff,0x93e5cd,0xffc799,0xffb4cc};
 if(!here->size){pill(16,90,388,76,16,0x262735);label(16,106,388,42,L"＋ 导入文件、网址或应用",0xc4cee9,0);}
 for(int i=0;i<visibleCount();i++){
 int x=rowX()+i*pitch()+2,n=here->page+i,lift=hot==i+20?2:0,width=pitch()-4,mid=x+width/2;
 pill(x,90-lift,width,76,16,lift?0x41465e:0x292b3a);
 if(!drawIcon(i,mid-16,98-lift)){
 pill(mid-17,97-lift,34,33,10,tones[n%5]);
 W glyph[]={*here->items[n].data.title,0};
 label(mid-17,97-lift,34,33,glyph,0x181a2a,1);}
 label(x+2,133-lift,width-4,24,here->items[n].data.title,0xe4e7fa,0);
 }
 pill(16,177,256,42,20,hot==7?0x8d9dda:0x494b69);
 pill(17,178,254,40,19,hot==7?0x32364e:0x232538);
 label(25,179,96,38,running?L"回答中 …":flash==2?L"请求失败":L"问 Helix …",0xdce4ff,1);
 label(136,179,128,38,L"Alt + Shift + H",0xb1b6d1,0);
 pill(280,177,124,42,20,here->session?0xffc3b3:hot==13?0xe6eaff:0xc2ceff);
 label(280,178,124,40,here->session?L"结束工作":L"一键启动",0x15182b,1);
 px=save;cached=scene*32+hot;
}
#include "strand.h"
static void render(void){
 if(w==58){pos.x=clamp(cx-29,work.x,work.r-58);pos.y=clamp(top,work.y,work.b-180);strandFrame();return;}
 int f=clamp((h-40)*256/196,0,256),rad=19+f*9/256;
 if(f&&cached!=scene*32+hot)panel();
 pos.x=clamp(cx-w/2,work.x,work.r-w);pos.y=clamp(top,work.y,work.b-h);
 for(int j=0;j<h;j++){
 int dy=2*(j-clamp(j,rad,h-rad-1)),row=clamp(j+(HEIGHT-h)/8,0,HEIGHT-1);
 int fade=clamp((f-112-j/4)*3,0,256);
 U bg=mix(0x090a10,mix(0x282939,0x10111b,j*256/h),f);
 for(int i=0;i<w;i++){
 int dx=2*(i-clamp(i,rad,w-rad-1));
 int d=(4*rad*rad-dx*dx-dy*dy)*32/rad;
 U base=fade?mix(bg,painted[row*WIDTH+i+(WIDTH-w)/2],fade):bg;
 if(d<256)base=mix(base,0xafb4d7,76);
 px[j*WIDTH+i]=((U)clamp(d+128,0,255)<<24)|base;
 }}
 for(int y=0;y<28;y++)for(int x=0;x<28;x++){
 U c=logoPixels[y*28+x],*q=px+(y+6)*WIDTH+x+12;
 *q=(*q&0xff000000)|mix(*q,c,(c>>24)+((c>>24)==255));
 }
 if(f<110){
 U tone=mix(0xe9ecff,0x10111a,f*2);
 label(45,4,80,32,here->p.title,tone,0);
 if(w>185&&h==40)label(128,4,52,32,L"展开",mix(0x090a10,0xb2bad9,(w-185)*12),0);
 pill(w-22,17,6,6,2,running?mix(0x76dcff,0xb97cff,(pulse%12)*21):flash==2?0xffac63:flash?0x67e9be:0x949ede);
 }
 for(int j=0;j<h;j++)for(int i=0;i<w;i++){
 U *p=px+j*WIDTH+i;U a=*p>>24;a=a*(251-f/24)/255;
 *p=(a<<24)|mix(0,*p,a);
 }
 Pt size={w,h},zero={0,0};U blend=0x01ff0000;
 if(!UpdateLayeredWindow(win,0,&pos,&size,dc,&zero,0,&blend,2))ExitProcess(2);
}
