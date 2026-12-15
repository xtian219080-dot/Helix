// WinHTTP and standard controls. UI owns the conversation until Send.
// A single worker operates on a frozen request and posts completion.
extern H CreateThread(H,I,U(*)(H),H,U,H);
extern int WideCharToMultiByte(U,U,W*,int,char*,int,H,H),MultiByteToWideChar(U,U,char*,int,W*,int);
extern H WinHttpOpen(W*,U,H,H,U),WinHttpConnect(H,W*,W,U),WinHttpOpenRequest(H,W*,W*,H,H,H,U);
extern int WinHttpSetTimeouts(H,int,int,int,int),WinHttpSetOption(H,U,H,U),WinHttpSendRequest(H,W*,U,H,U,U,I),WinHttpReceiveResponse(H,H),WinHttpQueryHeaders(H,U,H,H,U*,H),WinHttpQueryDataAvailable(H,U*),WinHttpReadData(H,H,U,U*),WinHttpCloseHandle(H);
extern I SendMessageW(H,U,I,I);
extern H SetFocus(H);
extern int SetWindowTextW(H,W*),GetWindowTextW(H,W*,int),EnableWindow(H,int),IsDialogMessageW(H,H),IsWindowVisible(H);
#define LIMIT 32768
#define CAP 300000
static W endpoint[512],model[128],secret[512],host[256],route[512],headers[640];
static W (*turns)[LIMIT],prompt[4097],answer[LIMIT],body[CAP],response[CAP],decoded[LIMIT],display[CAP*2];
static char request[CAP*4],raw[CAP];
static int count,running,used;
static W *failure;
static H chat,settings,history,input,status,sendBtn,addr,modelEdit,token,apply;
static W chatClass[]=L"HelixChat04",settingsClass[]=L"HelixSettings04";
static int length(const W*s){int n=0;while(s[n])n++;return n;}
static void copy(W*d,const W*s){while((*d++=*s++));}
static int same(const W*a,const W*b){while(*a&&*a==*b){a++;b++;}return *a==*b;}
static int split(W*s){
 W *prefix=L"https://";while(*prefix)if(*s++!=*prefix++)return 0;
 int i=0;
 while(*s&&*s!='/'){
 W c=*s++;
 if(i>=254||!((c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9')||c=='.'||c=='-'))return 0;
 host[i++]=c;
 }
 host[i]=0;
 if(!i||!*s||!s[1]||length(s)>=512)return 0;
 for(W*p=s;*p;p++)if(*p<=32||*p>=127||*p=='?'||*p=='#'||*p==92)return 0;
 copy(route,s);return 1;
}
static void put(W c){if(used<CAP-1)body[used++]=c;}
static void add(W*s){while(*s)put(*s++);}
static void quote(W*s){
 put('"');while(*s){
 W c=*s++;
 if(c=='"'||c==92){put(92);put(c);}
 else if(c==10)add(L"\\n");else if(c==13)add(L"\\r");else put(c<32?' ':c);
 }put('"');
}
static W context[32768];
static int pulse;
static int composeExtra(W*extra){
 used=0;add(L"{\"model\":");quote(model);add(L",\"stream\":true,\"messages\":[");
 if(context[0]){add(L"{\"role\":\"system\",\"content\":");quote(context);add(L"},");}
 for(int i=count>6?2:0;i<=count;i++){
 if(i==count&&extra&&*extra){add(L"{\"role\":\"user\",\"content\":");quote(extra);add(L"},");}
 add(i%2?L"{\"role\":\"assistant\",\"content\":":L"{\"role\":\"user\",\"content\":");
 quote(i==count?prompt:turns[i]);put('}');if(i<count)put(',');
 }
 add(L"]}");body[used]=0;return used<CAP-1;
}
static int compose(void){return composeExtra(0);}
static W *skip(W*s){while(*s&&*s<=32)s++;return s;}
static W *stringEnd(W*s,W*out){
 if(*s!='"')return 0;
 int n=0;s++;
 while(*s&&*s!='"'){
 W c=*s++;
 if(c==92){
 c=*s++;if(!c)return 0;
 if(c=='u'){
 c=0;for(int j=0;j<4;j++){
 int t=*s++;if(t>='0'&&t<='9')t-='0';else if((t|32)>='a'&&(t|32)<='f')t=(t|32)-87;else return 0;
 c=c*16+t;
 }
 }else if(c=='n')c=10;else if(c=='r')c=13;else if(c=='t')c=9;
 }
 if(out){if(n>=LIMIT-1||!c)return 0;out[n++]=c;}
 }
 if(out)out[n]=0;
 return *s?s+1:0;
}
static W *field(W*s,W*key){
 if(!s||*s!='{')return 0;
 int depth=1;s++;
 while(*s&&depth){
 if(*s=='"'){
 W*start=s;s=stringEnd(s,0);if(!s)return 0;
 if(depth==1&&*skip(s)==':'&&s-start<64&&stringEnd(start,decoded)&&same(decoded,key))return skip(skip(s)+1);
 }else{if(*s=='{'||*s=='[')depth++;if(*s=='}'||*s==']')depth--;s++;}
 }return 0;
}
static int parse(W*s){
 W*v=field(skip(s),L"choices");if(!v||*v!='[')return 0;
 v=field(field(skip(v+1),L"message"),L"content");
 return v&&stringEnd(v,answer)&&*answer;
}
#include "stream.h"
static U worker(H unused){
 H sess=0,conn=0,req=0;
 U policy=0,code=0,len=4,n=0;DeltaReader reader={0};answer[0]=0;
 failure=L"连接失败，请检查网络、HTTPS 地址及超时。";
 int bytes=WideCharToMultiByte(65001,0,body,used,request,sizeof request,0,0);
 if(!bytes)goto done;
 sess=WinHttpOpen(L"HelixStrand/0.14.1",0,0,0,0);
 if(!sess)goto done;
 WinHttpSetTimeouts(sess,10000,15000,30000,90000);
 conn=WinHttpConnect(sess,host,443,0);if(!conn)goto done;
 req=WinHttpOpenRequest(conn,L"POST",route,0,0,0,0x800000);
 if(!req||!WinHttpSetOption(req,88,&policy,4))goto done;
 if(!WinHttpSendRequest(req,headers,(U)-1,request,bytes,bytes,0)||!WinHttpReceiveResponse(req,0))goto done;
 if(!WinHttpQueryHeaders(req,0x20000013,0,&code,&len,0))goto done;
 if(code!=200){
 failure=code==401||code==403?L"认证失败，请检查密钥与模型权限。":code==404?L"请检查完整路径和模型 ID。":code==400?L"请求格式或模型不兼容，请检查 Chat Completions 支持。":code==429?L"请求受限，请检查额度或稍后重试。":L"请求失败，请检查完整接口地址和模型名称。";goto done;}
 for(;;){
 int room=CAP-1-reader.buffered;
 if(!room){failure=L"单条响应过长。";goto done;}
 U available=0;n=0;
 if(!WinHttpQueryDataAvailable(req,&available))goto done;
 if(available>(U)room)available=room;
 if(available>8192)available=8192;
 if(available&&!WinHttpReadData(req,raw+reader.buffered,available,&n))goto done;
 int before=reader.size;
 reader.buffered+=n;
 if(!drain(&reader,!n)){
 failure=reader.size?L"输出中断，已保留部分回答。":L"未收到有效回答，请检查接口与模型。";goto done;}
 if(reader.size>before)SendMessageW(chat,0x8021,before,reader.size);
 if(!n||reader.done)break;
 }
 failure=answer[0]?0:L"模型未返回文字。";
done:
 if(req)WinHttpCloseHandle(req);
 if(conn)WinHttpCloseHandle(conn);
 if(sess)WinHttpCloseHandle(sess);
 PostMessageW(chat,0x8020,0,0);return 0;
}
static void remember(void){
 if(count==8){for(int i=0;i<6;i++)copy(turns[i],turns[i+2]);count=6;}
 copy(turns[count++],prompt);copy(turns[count++],answer);
}
static W live[LIMIT];
static int inFlight,liveCount,paintedText;
