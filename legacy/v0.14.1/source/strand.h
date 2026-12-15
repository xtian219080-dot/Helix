typedef struct{int tint,speed,size,x,y;} Style;
static Style style={0,1,1,0,0};
static W stylePath[512];
static int offer=-1;
static int phase,spread,unfold;
static int approach(int value,int target){
 int d=target-value;
 return value+(d+(d>0?3:d<0?-3:0))/4;
}
static void keepStyle(void){
 style.x=cx;style.y=top;WritePrivateProfileStructW(L"Strand",L"Appearance",&style,sizeof style,stylePath);
}
static int wave(int a){
 a=(U)a&1023;int n=a&511,v=n*(512-n);
 return (a>=512?-1:1)*4096*v/(327680-v);
}
// Fixed point, 16 units per pixel. Premultiplied source-over.
static void dot16(int x,int y,int r,U rgb,int alpha){
 int lim=(r+23)/16;
 for(int j=y/16-lim;j<=y/16+lim;j++)for(int i=x/16-lim;i<=x/16+lim;i++){
 if((U)i>=58||(U)j>=180)continue;
 int dx=16*i+8-x,dy=16*j+8-y,d=dx*dx+dy*dy;
 int a=clamp((r*r+16*r-d)*256/(32*r),0,256)*alpha/256;
 if(!a)continue;
 U*q=px+j*WIDTH+i;
 U old=*q>>24;*q=((a+old*(255-a)/255)<<24)|mix(*q,rgb,a);
 }}
static int sensing;
#include "membrane.h"
static void strandFrame(void){
 static const U tones[][2]={{0x82d7ff,0xc8acff},{0x76efd0,0x8ccaff},{0xffdaa9,0xf6adc5},{0xf1f7ff,0xb4c2dc}};
 int tint=(style.tint+(sensing?scene:0))&3;membrane(tint);
 int len=(84+22*style.size+spread/14+wave(phase*2)/400);
 int radius=126+style.size*33+spread/5;
 for(int pass=-1;pass<2;pass++)for(int t=0;t<=320;t++){
 int a=phase+6*t,z=wave(a+256),gap=unfold*wave(t*512/320)/1024;
 int x=radius*(wave(a)*(256-gap)/256+gap*5)/1024,y=1440+(t-160)*len/20;
 if(pass==-1){
 if(t%20==0)for(int k=-15;k<=15;k++)dot16(464+x*k/16,y,9,0xaccfff,50-gap/6);
 continue;}
 for(int k=0;k<2;k++){
 int depth=k?-z:z;if((depth>=0)!=pass)continue;
 int xx=464+(k?-x:x),r=13+depth/220+style.size*2;
 U c=flash==2?0xffb46e:flash?0x89ecd9:tones[tint][k];
 int lit=(offer>=0||running||launchScene>=0||flash)&&((U)(t*3+phase*(k?2:-2))&511)<42;
 if(t%4==0)dot16(xx,y,63,c,lit?30:5);
 dot16(xx,y,r,c,121+depth/14+spread/8);
 if(t%20==0||lit)dot16(xx,y,r+7,mix(c,0xffffff,lit?196:65),195+depth/20);
 }}
 Pt size={58,180},origin={0,0};U blend=0x01ff0000;
 UpdateLayeredWindow(win,0,&pos,&size,dc,&origin,0,&blend,2);
}
