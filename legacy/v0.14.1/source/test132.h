static int blits132;
int BitBlt(H dst,int x,int y,int w,int h,H src,int left,int top,U rop){
 assert(w>=40&&w<=55&&h==48&&rop==0xcc0020);blits132++;return 1;
}
static void check132(void){
 static U panel[420*180],buttons[420*48];
 backBits=panel;buttonBits=buttons;
 gateStart=348;playheadForButtons=480;
 int ids[]={152,174,151,153},centers[]={36,296,336,382};
 for(int j=0;j<4;j++){
 gateHover=ids[j];gateArt(256,100);
 int k=gateIndex(ids[j]);assert(k==j);
 GateAction*g=gateActions+k;
 for(int y=12;y<60;y++)for(int x=g->x;x<g->x+g->width;x++)assert(gateHit(x,y)==ids[j]);
 assert(gateHit(centers[j],36)==ids[j]);
 for(int state=0;state<=17;state++){
 Draw d={.id=ids[j],.state=state};assert(gateButton(&d));
 assert(buttonBits[24*420+centers[j]-g->x]!=0x151921);
 }
 }
 assert(blits132==72&&gateIndex(175)==-1);
 gateHover=-1;
 puts("PASS: 4 button mappings, 8976 hit coordinates and 72 draw states");
}
