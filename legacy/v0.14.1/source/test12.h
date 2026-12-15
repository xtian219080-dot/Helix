static void check12(void){
 assert(sizeof(Credential)==80);
 Record rec={L"https://one.example/api",L"demo"};
 assert(matches(&rec,rec.address)&&!matches(&rec,L"https://two.example/api"));
 assert(!validKey(L"abc\r\ninvalid")&&!validKey(L""));
 copy(context,L"PRIVATE_CONTEXT");copy(prompt,L"PRIVATE_TEXT");
 probeBody(L"model-1");
 assert(includes(body,L"Reply only OK")&&!includes(body,L"PRIVATE")&&includes(body,L"model-1"));
 context[0]=prompt[0]=0;
 assert(split(L"https://api.example/v1/chat/completions")&&!split(L"http://example/api"));
 for(int i=0;i<=8;i++)sample(&activity,i%2?L"word.exe":L"browser.exe",L"");
 assert(suggest(&activity,3000)==-1);
 prefs.enabled=1;
 assert(suggest(&activity,3000)==0&&suggest(&activity,100)==-1&&suggest(&activity,90000)==-1);
 feedback(0,4);assert(!prefs.weight[0]&&cool[0]&&quiet);
 feedback(0,2);assert(prefs.weight[0]==-1&&cool[0]==4500);
 feedback(0,1);assert(quiet==750&&prefs.weight[0]==-1);
 feedback(0,0);assert(!prefs.weight[0]);
 feedback(0,3);assert(prefs.off==1);
 quiet=0;zero(cool,sizeof cool);
 for(int i=0;i<750;i++)sample(&activity,L"reader",L"test.PDF");
 assert(suggest(&activity,3000)==-1);prefs.titles=1;assert(suggest(&activity,3000)==1);
 sample(&activity,L"reader",L"other.pdf");assert(suggest(&activity,3000)==-1);
 activity.active=3375;assert(suggest(&activity,3000)==2);
 assert(hitOffer(55,120)==0&&hitOffer(150,120)==1&&hitOffer(262,110)==2&&hitOffer(275,20)==4&&hitOffer(130,20)==5&&hitOffer(2,2)==-1);
 static U surface12[WIDTH*HEIGHT];pixels12=surface12;
 for(offer=0;offer<3;offer++)for(reason=0;reason<=1;reason++){
 drawOffer(1);drawOffer(400);drawOffer(7999);
 assert(!surface12[0]&&(surface12[75*WIDTH+100]>>24)==246);
 }
 offer=-1;quiet=reason=0;zero(&activity,sizeof activity);prefs=(Preferences){0,0,1,0,{0}};
 puts("PASS: suggestion thresholds, cooldowns, feedback, bubble rendering, isolated API probe and credential matching");
}
