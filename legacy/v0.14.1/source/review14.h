// A local candidate is the sole trigger. This request has no conversation,
// program names, titles, workspace names, links or resource directory.
static int reviewType,hasReviewed;
static U reviewTime;
static H reviewWindow;
static void reviewBody(int k){
 W info[180]={0};
 W *events[]={L"应用往返切换次数",L"资料窗口前台分钟数",L"连续活动分钟数"};
 copy(info,events[k]);append(info,L"：");
 number(info,k==0?activity.changes:(k==1?activity.steady:activity.active)/75);
 append(info,prefs.weight[k]<0?L"；曾拒绝类似请求":prefs.weight[k]>0?L"；曾接受类似请求":L"；无明确偏好");
 used=0;add(L"{\"model\":");quote(model);
 add(L",\"stream\":true,\"messages\":[{\"role\":\"system\",\"content\":");
 quote(L"你是 Helix，用户的数字延伸。判断现在是否值得打扰。没有明显帮助只输出 SKIP。否则只输出一句不超过20个汉字的中文问句，以问号结束。只可按事件类型分别建议组合两个应用、整理选文笔记或静默十分钟。不要声称已阅读内容。");
 add(L"},{\"role\":\"user\",\"content\":");quote(info);add(L"}]}");body[used]=0;
}
static int suitable14(W*s){
 int n=length(s);if(n<3||n>24||s[n-1]!=L'？')return 0;
 for(;*s;s++)if(*s<32||*s=='/'||*s=='<'||*s=='>')return 0;
 return 1;
}
static int startReview(int k,H fg){
 if(!aiSuggest||!*secret||running)return 0;
 U now=GetTickCount();
 if(hasReviewed&&now-reviewTime<600000)return 0;
 if(!split(endpoint))return 0;
 reviewType=k;reviewWindow=fg;reviewTime=now;hasReviewed=1;
 reviewBody(k);
 copy(headers,L"Content-Type: application/json\r\nAuthorization: Bearer ");
 append(headers,secret);append(headers,L"\r\n");
 assessing=running=1;
 H thread=CreateThread(0,0,worker,0,0,0);
 if(!thread){running=assessing=0;zero(headers,sizeof headers);return 0;}
 CloseHandle(thread);return 1;
}
static void finishReview(void){
 assessing=0;int k=reviewType;
 if(current==chat)refresh();
 U inputTime[2]={8,0};
 if(!aiSuggest||!prefs.enabled||busy||current||hidden||pressed||collecting||gateClosing||
 !IsWindowVisible(win)||GetTickCount()-reviewTime>20000||reviewWindow!=GetForegroundWindow()||
 !GetLastInputInfo(inputTime)||suggest(&activity,GetTickCount()-inputTime[1])!=k){
 cool[k]=375;return;
 }
 if(!failure&&same(skip(answer),L"SKIP")){cool[k]=750;return;}
 if(!failure&&suitable14(skip(answer)))copy(question14,skip(answer));
 presentOffer(k,0);
}
