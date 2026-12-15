// Helix Windows preview. No elevation, server, downloads or script shell.
typedef unsigned short W;
typedef unsigned int U;
typedef void *H;
typedef __UINTPTR_TYPE__ Size;
extern U GetEnvironmentVariableW(const W*,W*,U);
extern U GetFileAttributesW(const W*);
extern int CreateDirectoryW(const W*,H);
extern H CreateFileW(const W*,U,U,H,U,U,H);
extern int WriteFile(H,const void*,U,U*,H);
extern int CloseHandle(H);
extern int MoveFileExW(const W*,const W*,U);
extern int DeleteFileW(const W*);
extern int UrlCreateFromPathW(const W*,W*,U*,U);
extern int MessageBoxW(H,const W*,const W*,U);
extern void ExitProcess(U);
extern int CreateProcessW(const W*,W*,H,H,int,U,H,const W*,H,H);
extern const unsigned char page[];
#define MAX 32768
static W browser[MAX],path[MAX],tmp[MAX],url[MAX],cmd[MAX];
static int append(W *out,const W *part){
 U n=0;
 while(out[n])n++;
 while(*part){if(n>=MAX-1)return 0;out[n++]=*part++;}
 out[n]=0;return 1;
}
static int findBrowser(void){
 const W *dirs[]={L"ProgramFiles(x86)",L"ProgramFiles",L"LOCALAPPDATA"};
 const W *apps[]={L"\\Microsoft\\Edge\\Application\\msedge.exe",L"\\Google\\Chrome\\Application\\chrome.exe"};
 for(int a=0;a<2;a++)for(int i=0;i<3;i++){
  U n=GetEnvironmentVariableW(dirs[i],browser,MAX);
  if(n&&n<MAX&&append(browser,apps[a])){
   U attr=GetFileAttributesW(browser);
   if(attr!=0xffffffff && !(attr&16))return 1;
  }
 }
 return 0;
}
static int installPage(void){
 U n=GetEnvironmentVariableW(L"LOCALAPPDATA",path,MAX);
 if(!n||n>=MAX||!append(path,L"\\Helix"))return 0;
 CreateDirectoryW(path,0);
 tmp[0]=0;
 if(!append(path,L"\\Helix.html")||!append(tmp,path)||!append(tmp,L".tmp"))return 0;
 H f=CreateFileW(tmp,0x40000000,0,0,2,128,0);
 if(f==(H)-1)return 0;
 U count=0;
 int ok=WriteFile(f,page,PAGE_SIZE,&count,0);
 CloseHandle(f);
 if(ok&&count==PAGE_SIZE&&MoveFileExW(tmp,path,1))return 1;
 DeleteFileW(tmp);return 0;
}
static int launch(void){
 U size=MAX;
 if(UrlCreateFromPathW(path,url,&size,0)<0)return 0;
 cmd[0]=0;
 if(!append(cmd,L"\"")||!append(cmd,browser)||!append(cmd,L"\" --app=\"")||!append(cmd,url)||!append(cmd,L"\""))return 0;
 Size startup[13]={104},pi[3]={0};
 if(!CreateProcessW(browser,cmd,0,0,0,0,0,0,startup,pi))return 0;
 CloseHandle((H)pi[0]);CloseHandle((H)pi[1]);return 1;
}
void start(void){
 const W *error=0;
 if(!findBrowser())error=L"未找到 Microsoft Edge 或 Google Chrome，请先安装其中一个浏览器。";
 else if(!installPage())error=L"无法写入本地应用目录。请检查剩余空间与写入权限。";
 else if(!launch())error=L"浏览器启动失败。请检查 Edge 或 Chrome 是否可用。";
 if(error)MessageBoxW(0,error,L"Helix · Windows Preview",16);
 ExitProcess(error!=0);
}
