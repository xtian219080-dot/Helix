extern int QueryPerformanceCounter(I*),QueryPerformanceFrequency(I*);
static I freq,started;
static int fromW,fromH,targetW,targetH,duration;
static int curve(int a,int b,int elapsed,int total){
 if(elapsed>=total)return b;
 if(elapsed<=0)return a;
 I r=total-elapsed,den=(I)total*total*total;
 return (int)(((I)b*den+(a-b)*r*r*r+den/2)/den);
}
static void animate(int state){
 mode=state;
 if(state!=2){KillTimer(win,1);w=58;h=180;return;}
 fromW=w;fromH=h;targetW=state==2?WIDTH:state?206:148;targetH=state==2?HEIGHT:40;
 duration=state==2?240:h>40?186:155;
 QueryPerformanceCounter(&started);SetTimer(win,1,10,0);
}
static void frame(void){
 I now;QueryPerformanceCounter(&now);int t=(int)((now-started)*1000/freq);
 w=curve(fromW,targetW,t,duration);h=curve(fromH,targetH,t,duration);
 if(w==targetW&&h==targetH)KillTimer(win,1);
}
