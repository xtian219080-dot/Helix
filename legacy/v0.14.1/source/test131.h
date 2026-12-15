#include <iconv.h>
#include <string.h>
int MultiByteToWideChar(U code,U flags,char*src,int len,W*out,int cap){
 iconv_t cv=iconv_open("UTF-16LE","UTF-8");assert(cv!=(iconv_t)-1);
 size_t in=len,room=2*cap;char*dst=(char*)out;
 int ok=iconv(cv,&src,&in,&dst,&room)!=(size_t)-1;
 iconv_close(cv);return ok?cap-room/2:0;
}
static int consumeTest(DeltaReader*r,const char*source,int step){
 int n=strlen(source);
 for(int i=0;i<n&&!r->done;i+=step){
 int take=n-i<step?n-i:step;
 memcpy(raw+r->buffered,source+i,take);r->buffered+=take;
 if(!drain(r,0))return 0;
 }
 return r->done||drain(r,1);
}
static void test131(void){
 const char*s=": keepalive\r\ndata: {\"choices\":[{\"delta\":{\"role\":\"assistant\"}}]}\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"你好\"}}]}\r\n\r\ndata: {\"choices\":[{\"delta\":{\"content\":\"🌱\\nHelix\"}}]}\n\ndata: [DONE]\n\n";
 for(int size=1;size<300;size++){
 DeltaReader r={0};answer[0]=0;
 int ok=consumeTest(&r,s,size);if(!ok||!r.done||!same(answer,L"你好🌱\nHelix")){fprintf(stderr,"size %d ok %d done %d n %d buf %d checked %d first %x\n",size,ok,r.done,r.size,r.buffered,r.checked,answer[0]);abort();}
 }
 DeltaReader a={0},b={0},c={0},d={0};
 assert(consumeTest(&a,"{\"choices\":[{\"message\":{\"content\":\"classic\"}}]}",2)&&same(answer,L"classic"));
 assert(!consumeTest(&b,"data: {\"choices\":[{\"delta\":{\"content\":\"partial\"}}]}\n",4)&&same(answer,L"partial"));
 assert(!consumeTest(&c,"data: {\"error\":{}}\n",2));
 assert(consumeTest(&d,"data: {\"choices\":[{\"delta\":{\"content\":\"ok\"},\"finish_reason\":\"stop\"}]}",3)&&same(answer,L"ok"));
 static U frame13[420*480];backBits=frame13;
 for(int side=0;side<2;side++){
 cx=side?1880:40;top=side?900:0;position13();
 for(int i=0;i<=750;i+=5){
 draw13(i);assert(panelSize.y<=332&&panelOrigin.y>=0&&panelOrigin.y+panelSize.y<=1080);
 }
 }
 assert(smooth13(0,260)==0&&smooth13(260,260)==256);
 puts("PASS: 299 SSE chunk sizes, UTF-8, fallback and disconnect, 302 rotation and chat frames");
}
