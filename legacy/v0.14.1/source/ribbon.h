// Gate rendering. Coordinates are in the same 420-pixel DIB as the main pane.
static int composingBar;
static int beadHeight=72,playheadForButtons;
static int gateHover=-1,gateTyping,gateStart,gateClosing;
static H gateBrush;
typedef struct{int x,width,id;W*caption;H handle;} GateAction;
static GateAction gateActions[]={
 {9,55,152,L"收起",0},{276,40,174,L"添加资源",0},
 {316,40,151,L"更多",0},{356,52,153,L"提交或打开对话",0}
};
static int gateIndex(U id){
 for(int k=0;k<4;k++)if(gateActions[k].id==id)return k;
 return -1;
}
static int gateHit(int x,int y){
 if(y<12||y>=60)return -1;
 for(int k=0;k<4;k++){
 GateAction*g=gateActions+k;
 if(x>=g->x&&x<g->x+g->width)return g->id;
 }
 return x>=64&&x<276?175:-1;
}
static void bead(int x,int y,int radius,U color,int intensity){
 int margin=radius/16+2;
 for(int j=y/16-margin;j<=y/16+margin;j++)for(int i=x/16-margin;i<=x/16+margin;i++){
 if((U)i>=420||(U)j>=(U)beadHeight)continue;
 int dx=i*16+8-x,dy=j*16+8-y;
 int a=clamp((radius*radius+16*radius-dx*dx-dy*dy)*256/(32*radius),0,256)*intensity/256;
 if(!a)continue;
 U *p=backBits+j*420+i;
 U alpha=(*p>>24)+(255-(*p>>24))*a/256;
 *p=(alpha<<24)|mix(*p,color,a);
 }}
static void gateArt(int progress,int phase13){
 int left=gateStart*(256-progress)/256;
 int wide=72+348*progress/256;
 for(int y=0;y<72;y++)for(int x=0;x<420;x++){
 int a=coverage(x-left,y,wide,72,36);
 int rim=a-coverage(x-left-1,y-1,wide-2,70,35);
 U c=mix(0x151b29,0x233247,clamp(200-(x-left)*2-y,0,220));
 if(x>270)c=mix(c,0x352952,clamp((x-270)*2-y,0,130));
 c=mix(c,y<36?0x86e6e1:0xb39aff,clamp(rim*2/5,0,256));
 backBits[y*420+x]=((U)(a*252/256)<<24)|mix(0,c,a*252/256);
 }
 // Braided segment and two strands separating into the upper and lower rim.
 for(int side=-1;side<=1;side+=2){
 U color=side<0?0x75f3db:0xbca2ff;
 for(int i=0;i<136;i++){
 int x=(left+13)*16+(5*256+3*progress)*i/256;
 int v=wave(phase13+15*i),z=wave(phase13+15*i+256);
 int y=576+side*v/6;
 int t=clamp((i-64)*256/71,0,256);t=t*t*(768-2*t)/65536;
 y+=(576+side*550-y)*t*progress/65536;
 if(i%3==0)bead(x,y,54,color,14);
 bead(x,y,16+side*z/310,color,170+side*z/16);
 if(i%16==0)bead(x,y,23,0xe4fffe,210);
 }
 int join=13*16+(5*256+3*progress)*135/256;
 int span=wide-36-join/16;
 for(int i=0;i<span;i++){
 int light=wave(i*3-phase13*side);
 int a=clamp(174-i/3+light/18,24,222);
 int x=left*16+join+i*16;
 int q=clamp(i*256/60,0,256);q=q*q*(768-2*q)/65536;
 int end=side*wave(phase13+15*135)/6;
 int y=576+side*(550*progress/256)+end*(256-progress)*(256-q)/65536;
 bead(x,y,12,color,a);bead(x,y,42,color,a/16);
 }
 if(progress>170)for(int i=0;i<=64;i++){
 int x=(left+wide-37)*16+wave(i*4)*544/1024,y=576+side*wave(256+i*4)*544/1024;
 bead(x,y,12,color,(progress-170)*(70-i)/86);
 }
 }
 if(progress<255||composingBar)return;
 U*save=px;px=backBits;
 if(gateHover==152){
 for(int i=-17;i<=17;i++)for(int j=-17;j<=17;j++){
 int k=(36+i)*420+36+j;
 int a=clamp(289-i*i-j*j,0,32)*7;
 px[k]=0xff000000|mix(px[k],0x172539,a);
 }
 for(int j=-12;j<=12;j++)for(int sign=-1;sign<=1;sign+=2)
 bead(576+j*8,576+sign*j*8,17,0xe5ffff,256);
 }
 if(!gateTyping){
 W *hint=gateHover==151?L"更多":gateHover==174?L"添加资源":gateHover==153?L"打开对话":gateHover==152?L"收起":L"我想…";
 label(81,22,gateHover>0&&gateHover!=175?85:62,28,hint,0x9caec4,0);
 }
 for(int k=0;k<3;k++){
 int x=k==2?382:296+40*k,id=k==0?174:k==1?151:153;
 if(k==2||gateHover==id){
 for(int j=-20;j<=20;j++)for(int i=-20;i<=20;i++){
 int n=(36+j)*420+x+i;
 U c=k==2?mix(0x90eddf,0xb4bdff,(i+j+40)*3):0x344058;
 if(gateHover==id&&k==2)c=mix(c,0xffffff,66);
 px[n]=0xff000000|mix(px[n],c,clamp((k==2?380:280)-i*i-j*j,0,34)*7);
 }}
 if(k==0){pill(x-7,35,15,2,1,0xdbe5f8);pill(x,29,2,15,1,0xdbe5f8);}
 if(k==1)for(int j=-1;j<=1;j++)bead((x+j*6)*16,576,26,0xdbe5f8,256);
 if(k==2){
 for(int i=0;i<=14;i++)bead(x*16,(29+i)*16,16,0x17243c,256);
 for(int i=-12;i<=12;i++)bead(x*16+i*8,464+(i<0?-i:i)*8,17,0x17243c,256);
 }
 }
 px=save;
}
