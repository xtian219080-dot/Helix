// Cache a translucent, softly tapered shell in premultiplied BGRA.
static void membrane(int tint){
 static U film[180][58];static int last=-1;
 int key=style.size*4+tint;
 if(key!=last){
 last=key;
 int height=60+style.size*10;
 for(int y=0;y<180;y++)for(int x=0;x<58;x++){
 int dy=2*y-179,dx=2*x-57;
 int v=dy<0?-dy:dy;
 int radius=40+style.size*5+wave(y*4)/420;
 int end=v-(height*2-radius);if(end<0)end=0;
 int d=radius*radius-dx*dx-end*end;
 int coverage=clamp(128+d*60/radius,0,256);
 int rim=clamp(256-(d>0?d:-d)*29/radius,0,256);
 int gleam=clamp(95-y-(dx+28)*(dx+28)/4,0,95);
 U base=mix(0x304965,0x211f3c,y*256/180);
 U c=mix(base,0xd5ebff,clamp(rim/3+gleam,0,200));
 U a=(139+rim/5+gleam/4)*coverage/256;
 film[y][x]=(a<<24)|mix(0,c,a);
 }}
 for(int y=0;y<180;y++)for(int x=0;x<58;x++)px[y*WIDTH+x]=film[y][x];
}
