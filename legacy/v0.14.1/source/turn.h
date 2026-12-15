// A reversible timeline, in milliseconds. 0 = upright, 480 = input, 750 = chat.
static int playhead,fromTime,toTime,gateX,gateY,chatY;
static int smooth13(int t,int duration13){
 int v=clamp(t*256/duration13,0,256);
 return v*v*(768-2*v)/65536;
}
static void rotation13(int t,int ph,int center){
 int rotation=smooth13(t,215),co=wave(256+rotation),si=wave(rotation);
 int fade=smooth13(t-212,58);
 int len=84+22*style.size+spread/14+wave(ph*2)/400;
 int radius=126+style.size*33+spread/5;
 len+=(42-len)*rotation/256;radius+=(170-radius)*rotation/256;
 int pivot=center+(gateStart+34-center)*rotation/256;
 if(fade){
 gateArt(0,ph);
 for(int j=71;j>=0;j--)for(int x=0;x<420;x++){
 U c=backBits[j*420+x];
 backBits[(j+54)*420+x]=(((c>>24)*fade/256)<<24)|mix(0,c,fade);
 }
 zero(backBits,54*420*4);zero(backBits+126*420,54*420*4);
 }else zero(backBits,180*420*4);
 int strength=256-fade;
 if(!strength)return;
 beadHeight=180;
 for(int pass=-1;pass<=1;pass++)for(int n=0;n<=320;n++){
 int a=ph+n*6+105*n*rotation/81920,z=wave(a+256),x=radius*wave(a)/1024,y=(n-160)*len/20;
 if(pass<0){
 if(n%20==0)for(int k=-12;k<=12;k++){
 int u=x*k/12;
 bead(pivot*16+(co*u+si*y)/1024,1440+(co*y-si*u)/1024,10,0xb1ddff,40*strength/256);
 }
 continue;
 }
 for(int k=0;k<2;k++){
 int d=k?-z:z;if((d>=0)!=pass)continue;
 int u=k?-x:x;
 int bx=pivot*16+(co*u+si*y)/1024,by=1440+(co*y-si*u)/1024;
 U c=k?0xbca2ff:0x75f3db;
 if(n%5==0)bead(bx,by,52,c,10*strength/256);
 bead(bx,by,14+d/230+style.size*2,c,(150+d/14)*strength/256);
 if(n%20==0)bead(bx,by,21,0xe2fcff,190*strength/256);
 }}
 beadHeight=72;
}
static int chatHeight=332;
static void position13(void){
 gateX=clamp(cx-(cx>work.x+420?384:36),work.x,work.r-420);
 gateStart=clamp(cx-gateX-36,0,348);
 gateY=clamp(top+54,work.y,work.b-72);
 chatY=clamp(gateY+72-chatHeight,work.y,work.b-chatHeight);
}
static void draw13(int time){
 if(time<270){
 panelOrigin=(Pt){gateX,gateY-54};panelSize=(Pt){420,180};
 rotation13(time,phase,cx-gateX);presentPanel(255);
 }else if(time<=480){
 panelOrigin=(Pt){gateX,gateY};panelSize=(Pt){420,72};
 gateArt(smooth13(time-270,210),phase);if(!lookupMode)presentPanel(255);
 }else{
 int t=smooth13(time-480,270);
 int y=gateY+(chatY-gateY)*t/256;
 int height=72+(chatHeight-72)*t/256;
 panelOrigin=(Pt){gateX,y};panelSize=(Pt){420,height};
 for(int j=0;j<height;j++)for(int x=0;x<420;x++)backBits[j*420+x]=edge(x,j,height);
 static U saved[420*72];
 U*target=backBits;backBits=saved;composingBar=t>30;gateArt(256,phase);composingBar=0;backBits=target;
 int off=height-72;
 for(int j=0;j<420*72;j++){
 U *dest=target+off*420+j;
 U v=saved[j];int a=(v>>24)>230?0:t;
 *dest=((((v>>24)*(256-a)+(*dest>>24)*a)/256)<<24)|mix(v,*dest,a);
 }
 presentPanel(255);
 }
}
static int advance13(void){
 I now;QueryPerformanceCounter(&now);
 int elapsed=(int)((now-fadeStart)*1000/freq);
 playhead=fromTime<=toTime?clamp(fromTime+elapsed,fromTime,toTime):clamp(fromTime-elapsed,toTime,fromTime);
 return playhead==toTime;
}
static void start13(int target){
 fromTime=playhead;toTime=target;QueryPerformanceCounter(&fadeStart);
}
static void gateFrame(void){
 int ready=advance13();
 Pt pt;GetCursorPos(&pt);gateHover=gateHit(pt.x-gateX,pt.y-(lookupMode?panelOrigin.y:gateY));
 gateTyping=GetWindowTextLengthW(need)>0;
 playheadForButtons=playhead;draw13(playhead);if(current==entry&&lookupMode)lookupFrame();
 int a=current==entry?clamp((playhead-426)*5,0,255):clamp((playhead-615)*2,0,255);
 if(a!=opacity){opacity=a;SetLayeredWindowAttributes(current,PANEL_KEY,a,3);}
 if(current==entry&&playhead>=426){
 for(int i=0;i<4;i++)InvalidateRect(gateActions[i].handle,0,0);
 }
 if(ready){
 if(current==chat)KillTimer(chat,8);
 else if(fromTime!=480){fromTime=480;SetTimer(entry,8,48,0);}
 }
}
