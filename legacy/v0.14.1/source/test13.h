static void check13(void){
 int amb=0;assert(same(openTarget(L"帮我打开 github",&amb),resources[4])&&!amb);
 assert(same(openTarget(L"打开记事本",&amb),resources[2]));
 assert(!openTarget(L"不要打开记事本",&amb)&&!*openTarget(L"打开不存在",&amb));
 assert(same(openTarget(L"打开 https://example.com/",&amb),L"https://example.com/"));
 assert(sizeof(PairRule)<=2560);
 assert(preparation(L"我想学习")==0&&preparation(L"继续编程开发")==1);
 assert(preparation(L"帮我准备动画")==2&&preparation(L"不要准备学习")==-1);
 assert(preparation(L"解释：我想学习")==-1);
 W oldTitle[48];copy(oldTitle,spaces[2]->p.title);copy(spaces[2]->p.title,L"学习英语");
 assert(preparation(L"我想学习")==-2);copy(spaces[2]->p.title,oldTitle);
 PairRule r={0};
 copy(r.trigger,L"C:\\test\\demo.exe");
 assert(pairPath(r.trigger)&&!pairPath(L"https://example.org/demo.exe")&&!pairPath(L"C:\\test\\demo.bat"));
 for(int i=0;i<4;i++)assert(!observePair(&r,r.trigger,31));
 assert(!observePair(&r,L"else",20));
 for(int i=0;i<4;i++)assert(!observePair(&r,r.trigger,31));
 assert(observePair(&r,r.trigger,31));
 for(int i=0;i<12;i++)assert(!observePair(&r,r.trigger,31));
 r.paused=1;for(int i=0;i<12;i++)assert(!observePair(&r,r.trigger,32));
 assert(gateHit(30,30)==152&&gateHit(100,36)==175&&gateHit(296,36)==174&&gateHit(336,36)==151&&gateHit(380,36)==153&&gateHit(-1,-1)==-1);
 static U bits[420*72];backBits=bits;
 for(int j=0;j<2;j++)for(int i=0;i<=64;i++){
 gateStart=j*348;gateArt(i*4,i*17);
 if(i==64){assert(!bits[0]);assert((bits[36*420+182]>>24)>230);}
 }
 puts("PASS: gate frames and hits, intent resolution, ambiguity, paired apps, pause and deduplication");
}
