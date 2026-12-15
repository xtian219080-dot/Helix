// Native edit controls stay in an inset rectangle. The backing layer owns all edge pixels.
extern int BitBlt(H,int,int,int,int,H,int,int,U);
static H backing,backDC,buttonDC;
static U *backBits,*buttonBits;
static int coverage(int x,int y,int width,int height,int radius){
 int dx=2*x+1-width,dy=2*y+1-height;
 dx=(dx<0?-dx:dx)-width+2*radius;
 dy=(dy<0?-dy:dy)-height+2*radius;
 if(dx<=0||dy<=0)return 256;
 int d=4*radius*radius-dx*dx-dy*dy;
 if(d>5*radius)return 256;
 if(d< -5*radius)return 0;
 int samples=0;
 for(int j=-7;j<=7;j+=2)for(int i=-7;i<=7;i+=2){
 int a=8*dx+i,b=8*dy+j;
 samples+=a*a+b*b<=256*radius*radius;
 }
 return samples*4;
}
// Key out only the flat dialog background. The backing owns translucency.
#define PANEL_KEY 0x211915
static int glass;
static Pt panelOrigin,panelSize;
static int glassAlpha(int preset){return preset==1?195:preset==2?255:240;}
static U edge(int x,int y,int height){
 U a=coverage(x,y,420,height,23)*glassAlpha(glass)/256;
 U base=mix(0x28394f,0x141925,clamp(y*350/height+x/10,0,256));
 int rim=clamp(256-coverage(x-1,y-1,418,height-2,22),0,256);
 base=mix(base,0xc2deff,rim*(height-y+64)/(height*6));
 return a<<24|mix(0,base,a+(a==255));
}
static void presentPanel(U alpha){
 Pt zero={0,0};U blend=0x01000000|(alpha<<16);
 if(!UpdateLayeredWindow(backing,0,&panelOrigin,&panelSize,backDC,&zero,0,&blend,2))ExitProcess(5);
}
static void background(int x,int y,int height,int alpha){
 panelOrigin=(Pt){x,y};panelSize=(Pt){420,height};
 GdiFlush();
 for(int j=0;j<height;j++)for(int i=0;i<420;i++)backBits[j*420+i]=edge(i,j,height);
 presentPanel(alpha);
 ShowWindow(backing,8);
}
static I gateMouse(H,U,I,I);
static I layerProc(H hwnd,U msg,I a,I b){return gateMouse(hwnd,msg,a,b);}
static void initLayers(H inst){
 int info[11]={40,420,-480,0x200001};
 backDC=CreateCompatibleDC(0);H bm=CreateDIBSection(backDC,info,0,&backBits,0,0);
 if(!bm||!backDC)ExitProcess(5);
 SelectObject(backDC,bm);buttonDC=surface(&buttonBits);
 Class layer={0,layerProc,0,0,inst,0,0,0,0,L"HelixFrame04"};
 if(!RegisterClassW(&layer))ExitProcess(5);
 backing=CreateWindowExW(0x8080088,layer.name,L"",0x80000000,0,0,420,480,0,0,inst,0);
 if(!backing)ExitProcess(5);
}
static U buttonPixel(int x,int y,int width,int height,U color){
 return mix(0x151921,color,coverage(x,y,width,height,11));
}
static I drawButton(Draw*d){
 W s[96];GetWindowTextW(d->ctrl,s,96);
 int primary=d->id==153||d->id==114||d->id==124||d->id==109||d->id==12||d->id==22||d->id==32||d->id==18||d->id==52;
 U color=(d->state&4)?0x292b35:(d->state&1)?0x8191ad:primary?0xbfceff:d->id>=150&&d->id<=159?0x253549:0x363849;
 Rect r=d->box;int width=r.r-r.x,height=r.b-r.y;
 if(width>WIDTH||height>HEIGHT)return 0;
 GdiFlush();
 for(int y=0;y<height;y++)for(int x=0;x<width;x++)
 buttonBits[y*WIDTH+x]=buttonPixel(x,y,width,height,color);
 SetBkMode(buttonDC,1);SetTextColor(buttonDC,primary&&!(d->state&4)?0x312017:0xffebdc);
 SelectObject(buttonDC,small);Rect local={0,0,width,height};DrawTextW(buttonDC,s,-1,&local,37);
 BitBlt(d->dc,r.x,r.y,width,height,buttonDC,0,0,0xcc0020);return 1;
}
