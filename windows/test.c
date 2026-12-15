// Build on Linux with -fshort-wchar. Mock the OS at the public API boundary.
#include <assert.h>
#define PAGE_SIZE 4
#include "launcher.c"
const unsigned char page[]="test";
static int chrome,fail,called,closed;
static int equal(const W *a,const W *b){while(*a&&*a==*b){a++;b++;}return *a==*b;}
U GetEnvironmentVariableW(const W *key,W *out,U n){
 out[0]=0;
 append(out,equal(key,L"LOCALAPPDATA")?L"C:\\Users\\李 明\\Local":L"C:\\Program Files");
 U i=0;while(out[i])i++;return i;
}
U GetFileAttributesW(const W *p){
 if(fail==1)return -1;
 return equal(p,chrome?L"C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe":L"C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe")?128:-1;
}
int CreateDirectoryW(const W *p,H h){assert(equal(p,L"C:\\Users\\李 明\\Local\\Helix"));return 1;}
H CreateFileW(const W*p,U a,U b,H h,U d,U f,H j){return (H)1;}
int WriteFile(H f,const void *p,U n,U *out,H o){assert(n==4&&p==page);*out=fail==2?1:4;return 1;}
int CloseHandle(H h){closed++;return 1;}
int MoveFileExW(const W *t,const W *p,U flags){return flags==1;}
int DeleteFileW(const W *t){return 1;}
int UrlCreateFromPathW(const W *p,W*out,U*n,U flags){
 assert(equal(p,L"C:\\Users\\李 明\\Local\\Helix\\Helix.html"));
 out[0]=0;append(out,L"file:///C:/Users/李%20明/Local/Helix/Helix.html");return 0;
}
int CreateProcessW(const W *app,W *line,H a,H b,int c,U d,H e,const W*f,H s,H p){
 W expected[256]={0};
 append(expected,L"\"");append(expected,app);append(expected,L"\" --app=\"file:///C:/Users/李%20明/Local/Helix/Helix.html\"");
 assert(equal(line,expected)&&*(U*)s==104);
 called++;return fail!=3;
}
int MessageBoxW(H a,const W*b,const W*c,U d){return 0;}
void ExitProcess(U result){assert(result==(fail!=0));}
int main(void){
 for(chrome=0;chrome<2;chrome++)for(fail=0;fail<=3;fail++){
  closed=called=0;start();assert(called==(!fail||fail==3));if(!fail)assert(closed==3);
 }
 return 0;
}
