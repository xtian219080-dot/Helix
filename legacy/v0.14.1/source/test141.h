static void test141(void){
 static Space a,b;Space*vals[]={&a,&b};Space**old=spaces;int oldN=quantity;
 spaces=vals;quantity=2;
 Resource*r=&push(&a)->data;copy(r->title,L"QQ.exe");copy(r->path,L"C:\\apps\\QQ.exe");
 int ambiguous;
 assert(same(openTarget(L"帮我打开 qq",&ambiguous),r->path)&&!ambiguous);
 assert(!*openTarget(L"打开 Q",&ambiguous)&&!ambiguous);
 copy(r->title,L"腾讯聊天");assert(same(openTarget(L"打开QQ",&ambiguous),r->path));
 Resource*q=&push(&b)->data;copy(q->title,L"QQ");copy(q->path,L"D:\\alt\\qq.exe");
 assert(!*openTarget(L"打开 QQ",&ambiguous)&&ambiguous);
 copy(q->path,r->path);assert(same(openTarget(L"打开 QQ",&ambiguous),r->path)&&!ambiguous);
 W label141[80];cleanName(label141,L"Gemini.exe");assert(same(label141,L"Gemini"));
 cleanName(label141,L"学习资料.pdf");assert(same(label141,L"学习资料.pdf"));
 assert(systemInput(L"C:\\Windows\\TextInputHost.exe"));
 release(a.items);release(b.items);spaces=old;quantity=oldN;
 static U v[420*128];backBits=v;gateY=work.b-72;lookupMode=1;lookupFrame();
 assert(panelSize.y==128&&panelOrigin.y+128==work.b);lookupMode=0;
 puts("PASS: aliases, ambiguous resources, exact path deduplication, card labels, system input filter and inline panel bounds");
}
