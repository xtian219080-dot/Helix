static H rows141[4],rowIcon[4],prev141,next141,remove141,empty141;
static int first141;
static void release141(void){
 for(int k=0;k<4;k++){if(rowIcon[k])DestroyIcon(rowIcon[k]);rowIcon[k]=0;}
}
static void cleanName(W*out,W*s){
 trimcopy(out,*s?s:L"未命名",80);
 int n=length(out);if(n>4&&(suffixIs(out,L".exe")||suffixIs(out,L".lnk")))out[n-4]=0;
}
static void cards141(void){
 release141();
 first141=selected<0?0:selected/4*4;
 for(int i=0;i<4;i++){
 int j=first141+i;H h=rows141[i];
 if(j>=editor.size){ShowWindow(h,0);continue;}
 Resource*r=&editor.items[j].data;
 if(localPath(r->path)){
 ShellInfo data={0};if(SHGetFileInfoW(r->path,0,&data,sizeof data,257))rowIcon[i]=data.icon;
 }
 W name141[80];cleanName(name141,r->title);SetWindowTextW(h,name141);
 ShowWindow(h,8);InvalidateRect(h,0,1);
 }
 ShowWindow(empty141,editor.size?0:8);
 EnableWindow(prev141,first141>0);EnableWindow(next141,first141+4<editor.size);
 EnableWindow(remove141,editor.size>0);
 copy(line,L"资源   ");number(line,editor.size);
 if(editor.size>4){append(line,L"    ·    ");number(line,first141/4+1);append(line,L" / ");number(line,(editor.size+3)/4);}
 SetWindowTextW(spaceInfo,line);
}
static I paintCard(Draw*d){
 int k=d->id-190,j=first141+k;
 if((U)k>=4||j>=editor.size)return 1;
 Resource*r=&editor.items[j].data;
 int active=j==selected;
 U bg=d->state&1?0x344968:active?0x253e4c:0x1c2737;
 GdiFlush();
 for(int y=0;y<37;y++)for(int x=0;x<384;x++)
 buttonBits[y*WIDTH+x]=buttonPixel(x,y,384,37,bg);
 if(rowIcon[k])DrawIconEx(buttonDC,12,10,rowIcon[k],17,17,0,0,3);
 SetBkMode(buttonDC,1);SelectObject(buttonDC,small);
 SetTextColor(buttonDC,active?0xd8f8a2:0xd7c6b2);
 Rect icon={6,0,36,37};if(!rowIcon[k])DrawTextW(buttonDC,website(r->path)?L"◎":*r->path?L"▣":L"◇",-1,&icon,37);
 W s[80];cleanName(s,r->title);
 Rect textBox={39,0,206,37};SetTextColor(buttonDC,0xfff4ed);DrawTextW(buttonDC,s,-1,&textBox,0x8824);
 W badges[64];copy(badges,systemInput(r->path)?L"系统组件":website(r->path)?L"网页":!*r->path?L"能力":suffixIs(r->path,L".exe")||suffixIs(r->path,L".lnk")?L"应用":L"文件");
 if(r->launch)append(badges,L"  ·  启动");
 if(*r->layout.exe)append(badges,L"  ·  布局");
 if(r->share)append(badges,L"  ·  AI");
 Rect right={208,0,372,37};SetTextColor(buttonDC,active?0xd9ef97:0xd6baa1);DrawTextW(buttonDC,badges,-1,&right,0x8826);
 BitBlt(d->dc,0,0,384,37,buttonDC,0,0,0xcc0020);return 1;
}
