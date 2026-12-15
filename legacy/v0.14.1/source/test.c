#include "island.c"
#include <assert.h>
#include <stdio.h>
#include <stdlib.h>
static U pixels[WIDTH*HEIGHT],letters[WIDTH*HEIGHT];
H SelectObject(H d,H f){return f;}
int DrawTextW(H d,W*s,int n,Rect*r,U flags){assert(r->x>=0&&r->y>=0&&r->r<=WIDTH&&r->b<=HEIGHT);return 1;}
I SHGetFileInfoW(W*p,U a,ShellInfo*i,U l,U f){return 0;}
int DrawIconEx(H d,int x,int y,H i,int w,int h,U t,H b,U flags){return 0;}
int DestroyIcon(H i){return 1;}
int GdiFlush(void){return 1;}
void ExitProcess(U x){abort();}
H GetProcessHeap(void){return (H)1;}
H HeapAlloc(H h,U flags,I n){return calloc(1,n);}
H HeapReAlloc(H h,U flags,H p,I n){return realloc(p,n);}
int HeapFree(H h,U f,H p){free(p);return 1;}
int MessageBoxW(H a,W*b,W*c,U d){return 1;}
int UpdateLayeredWindow(H a,H b,Pt*c,Pt*d,H e,Pt*f,U g,H i,U j){return 1;}
int includes(W*s,W*q){for(;*s;s++){int i=0;while(q[i]&&s[i]==q[i])i++;if(!q[i])return 1;}return 0;}
U GetPrivateProfileIntW(W*a,W*k,U d,W*p){return d;}
U GetPrivateProfileStringW(W*a,W*k,W*d,W*out,U n,W*p){copy(out,d);return length(out);}
int GetPrivateProfileStructW(W*a,W*b,H d,U size,W*p){return 0;}
static void reset(void){for(int i=0;i<quantity;i++)dispose(spaces[i]);release(spaces);spaces=0;scene=quantity=0;}
static H tag;
static int exited;
U WaitForSingleObject(H p,U ms){return exited?0:258;}
H GetPropW(H h,W*n){return tag;}
int SetPropW(H h,W*n,H v){tag=v;return 1;}
static void sessionTest(void){
 Candidate c[2]={0};windows=c;total=1;c[0].pid=22;c[0].handle=(H)40;
 Ticket t={.pid=22,.token=(H)22};Session z={.v=&t,.size=1};here->session=&z;
 copy(c[0].exe,L"C:\\apps\\Chrome.EXE");identify(here);assert(t.reject);
 copy(c[0].exe,L"C:\\apps\\demo.exe");t.reject=0;
 H old=(H)40;before=&old;prior=1;identify(here);assert(t.reject&&!eligible(here,&t));
 prior=0;t.reject=0;identify(here);assert(eligible(here,&t));
 tag=0;assert(!eligible(here,&t));tag=(H)22;
 exited=1;assert(!eligible(here,&t));exited=0;
 total=2;c[1].pid=22;assert(!eligible(here,&t));total=1;
 spaces[1]->items[0].handle=(H)40;spaces[1]->items[0].pid=22;assert(!eligible(here,&t));
 here->session=0;windows=0;before=0;total=0;tag=0;
}
static void importTest(void){
 W list[]=L" https://example.com/test\r\nhttps://example.com/test\n\"C:\\课程 资料\\笔记.pdf\"\ninvalid\n";
 assert(importLines(list)==2&&editor.size==2);
 assert(same(editor.items[0].data.title,L"example.com")&&same(editor.items[1].data.title,L"笔记.pdf"));
 assert(!editor.items[1].data.share);
 assert(containsText(L"Anki 学习",L"anki")&&containsText(L"Anki 学习",L"学习"));
 shortTitle(scratch,L"C:\\程序\\Anki.lnk");assert(same(scratch,L"Anki"));
 Resource*r=&here->items[0].data;r->share=1;reuseResource(r);r->share=0;
 assert(!editor.items[2].data.launch&&!editor.items[2].data.share&&editor.size==3);
 freeDraft();
}
#include "test12.h"
#include "test13.h"
#include "test131.h"
#include "test132.h"
#include "test14.h"
#include "test141.h"
int main(void){
 assert(selectionStillCurrent(1,0,1,1,(H)1,(H)1,1));
 assert(!selectionStillCurrent(1,0,1,1,(H)1,(H)2,1));
 assert(!selectionStillCurrent(1,0,1,2,(H)1,(H)1,1));
 assert(!selectionStillCurrent(2,0,1,1,(H)1,(H)1,1));
 assert(!selectionStillCurrent(1,0,1,1,(H)1,(H)1,0));
 assert(refersBack(L"一下")&&!refersBack(L"一下光合作用"));
 assert(!validSelection(0,0)&&!validSelection(L"  ",2)&&validSelection(L"中文",2));
 assert(!validSelection(L"a\0b",3));
 for(int z=0;z<4096;z++)excerpt[z]=97;
 assert(validSelection(excerpt,4096)&&!validSelection(excerpt,4097));zero(excerpt,sizeof excerpt);
 {
 Stream old={0};Stream*b=&old;U magic=0x36014c48;int one=1,none=0;static Profile p;copy(p.title,L"旧版");
 block(b,&magic,4);block(b,&one,4);block(b,&none,4);block(b,endpoint,sizeof endpoint);block(b,model,sizeof model);block(b,&p,sizeof p);block(b,&none,4);block(b,&none,4);
 Stream rd={old.p,old.pos,0,1,0};assert(archive(&rd)&&quantity==1&&same(here->p.title,L"旧版")&&here->ligase==9);
 assert(!plugin(99)&&permitted(here,1,8)&&!permitted(here,1,2)&&!permitted(here,1,4));
 static W result[4097],d[4097];copy(d,L"旧稿");
 assert(!assemble(plugin(1),0,L"",L"",result));
 assert(assemble(plugin(1),3,L"材料",L"提问",result)==1&&same(result,L"提问\r\n\r\n材料"));
 assert(appendDraft(d,result)&&same(d,L"旧稿\r\n\r\n提问\r\n\r\n材料"));
 for(int i=0;i<4096;i++)result[i]='X';
 assert(assemble(plugin(1),0,result,L"",d)==-1&&!appendDraft(d,result)&&same(d,L"旧稿\r\n\r\n提问\r\n\r\n材料"));
 reset();release(old.p);
 }
 migrate();assert(quantity==3&&here->size==4&&same(here->p.title,L"医学学习"));
 {
 Resource*a=&push(spaces[1])->data,*b=&push(spaces[2])->data;
 copy(a->path,L"C:\\Demo\\App.exe");
 assert(uniqueOwner(L"c:\\demo\\APP.exe")==1);
 copy(b->layout.exe,a->path);assert(uniqueOwner(a->path)==-1);
 copy(b->layout.exe,L"C:\\Demo\\chrome.exe");assert(uniqueOwner(b->layout.exe)==-1);
 assert(uniqueOwner(L"C:\\Demo\\book.pdf")==-1);
 spaces[1]->size--;spaces[2]->size--;
 assert(observe(1,100)==-1);sensing=1;
 for(int j=0;j<4;j++)assert(observe(1,100)==-1);
 assert(observe(1,101)==-1);assert(observe(-1,101)==-1);
 for(int j=0;j<4;j++)assert(observe(1,101)==-1);
 assert(observe(1,101)==1);locked=1;
 for(int j=0;j<10;j++)assert(observe(1,101)==-1);
 locked=sensing=0;puts("PASS: exclusive path, ambiguous path, browser, interrupted streak, PID changes and lock");
 }
 sessionTest();importTest();
 px=pixels;ink=letters;work=(Rect){0,0,1920,1080};
 check12();
 check13();
 test131();
 check132();
 check14();
 test141();
 for(glass=0;glass<3;glass++){
 for(int ht=380;ht<=480;ht+=100){
 assert((edge(210,180,ht)>>24)==glassAlpha(glass));
 for(int j=0;j<23;j++)for(int i=0;i<23;i++){
 U v=edge(i,j,ht);assert((v>>24)==(edge(419-i,ht-1-j,ht)>>24));
 assert((v>>24)<=(U)glassAlpha(glass));if(!(v>>24))assert(!v);
 }}}
 glass=0;assert(edge(100,10,380)!=edge(100,350,380));
 int f=0;for(int k=0;k<32;k++){int n=approach(f,256);assert(n>=f&&n<=256);f=n;}assert(f==256);
 for(int k=0;k<32;k++)f=approach(f,0);
 assert(!f);
 puts("PASS: 3 transparency presets, mirrored edges, easing endpoints");
 W *part=0;
 assert(routeNeed(L"帮我解释：动作电位",&part)==0&&same(part,L"动作电位"));
 assert(routeNeed(L"翻译 hello",&part)==1&&same(part,L"hello"));
 assert(routeNeed(L"总结：材料",&part)==2&&same(part,L"材料"));
 assert(routeNeed(L"准备工作环境",&part)==3&&routeNeed(L"不要准备工作环境",&part)==-1);
 assert(wave(128)>715&&wave(128)<735&&wave(256)==1024&&wave(768)==-1024);
 for(int i=0;i<72;i++){
 style.size=i%3;style.tint=i%4;phase=i*13;spread=i*53%257;unfold=i*17%257;
 render();assert((px[90*WIDTH+29]>>24)>110&&px[0]==0);int countLit=0;
 for(int y=0;y<180;y++)for(int x=0;x<58;x++){
 U c=px[y*WIDTH+x],a=c>>24;
 assert((c&255)<=a+1&&((c>>8)&255)<=a+1&&((c>>16)&255)<=a+1);
 if(a>90){countLit++;assert(x>0&&x<57&&y>0&&y<179);}
 }
 assert(countLit>120);
 }
 puts("PASS: 72 Strand frames, alpha, bounds, local intent routing");
 for(int i=0;i<=240;i++){w=curve(148,420,i,240);h=curve(40,236,i,240);render();}
 assert(hit((Pt){pos.x+140,pos.y+18})==8);
 assert(hit((Pt){pos.x+349,pos.y+18})==9);
 assert(hit((Pt){pos.x+305,pos.y+191})==13);
 assert((logoPixels[14*28+14]>>24)==255);
 assert(allowed(L"https://example.org/path")&&!allowed(L"javascript:alert(1)"));
 assert(allowed(L"C:\\学习\\材料.pdf"));
 assert(systemInput(L"C:\\Windows\\TextInputHost.exe")&&!systemInput(L"SecondScreen.exe"));
 for(int i=0;i<24;i++)create();
 for(int i=0;i<200;i++){Resource*r=&push(here)->data;copy(r->title,L"未授权");copy(r->path,L"C:\\private.pdf");}
 assert(quantity==27&&here->size==204);
 cloneResources(&editor,here);removeItem(&editor,0);assert(editor.size==203&&here->size==204);
 freeDraft();assert(!editor.size);
 for(int size=1;size<=204;size++){
 here->size=size;here->page=0;slide(1000);assert(here->page==(size>5?size-5:0));
 for(int i=0;i<visibleCount();i++){
 int id=hit((Pt){pos.x+rowX()+pitch()*i+30,pos.y+114});
 assert(cardIndex(id)==here->page+i);
 }
 assert(cardIndex(19+visibleCount())==size-1);
 if(size>=5)assert(visibleCount()==5);
 slide(-1000);assert(!here->page);
 }
 here->page=199;cached=-100;render();
 copy(here->p.instructions,L"先让我复述。");copy(here->items[0].data.ability,L"教材整理");
 here->items[0].data.share=1;buildContext(here);
 copy(model,L"demo");copy(prompt,L"中文\n问题");assert(compose());
 assert(includes(body,L"system")&&includes(body,L"先让我复述")&&includes(body,L"教材整理"));
 assert(!includes(body,L"未授权")&&!includes(body,L"private")&&!includes(body,L"https://"));
 assert(parse(L"{\"choices\":[{\"message\":{\"content\":\"回答\"}}]}"));
 for(int i=0;i<2;i++){
 Space*s=spaces[i];ensureChat(s);count=0;turns=s->messages;
 for(int j=0;j<6;j++)remember();s->turnCount=count;
 }
 spaces[1]->p.keep=0;
 here->ligase=15;spaces[1]->ligase=0; Stream writer={0};assert(archive(&writer));reset();
 Stream reader={writer.p,writer.pos,0,1,0};assert(archive(&reader));assert(here->ligase==15&&spaces[1]->ligase==0);
 assert(quantity==27&&here->size==204&&here->turnCount==8&&spaces[1]->turnCount==0);
 assert(same(here->messages[7],L"回答")&&here->items[0].data.share==1);
 assert(!spaces[1]->messages);
 Layout l={{0,0,1920,1080},{960,0,1920,1080},{0},0};
 Rect r=fit(&l,(Rect){-1280,0,0,720});assert(r.x==-640&&r.b==720);
 reset();reader.pos=0;reader.size--;assert(!archive(&reader));reset();release(writer.p);
 puts("PASS: process identity, old/shared/ambiguous/browser exclusions, import, duplicate handling, library permissions, migration, 27 spaces, 204 resources, draft isolation, layout, animation, role, consent, 4-turn archive, memory opt-out, truncated archive");
}
