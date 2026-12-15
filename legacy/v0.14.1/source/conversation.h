#include "rich.h"
static void transcript(void){
 if(styled14())return;
 int n=0;
 for(int i=0;i<count+(inFlight?2:0);i++){
 W *tag=i%2?L"AI\r\n":L"你\r\n";
 copy(display+n,tag);n+=length(tag);
 for(W*p=i<count?turns[i]:i==count?prompt:live;*p;p++){
 if(*p==13)continue;
 if(*p==10)display[n++]=13;
 display[n++]=*p;
 }
 if(i!=count+1){copy(display+n,L"\r\n\r\n");n+=4;}
 }
 if(localScene==scene){
 if(n<560000){copy(display+n,localQuestion);append(display+n,L"\r\n");append(display+n,localAnswer);n=length(display);}
 }
 paintedText=inFlight?liveCount:0;display[n]=0;SetWindowTextW(history,display);
 SendMessageW(history,177,n,n);SendMessageW(history,183,0,0);
}

// Append only new text, never rewrite the input field while the user drafts.
extern int GetWindowTextLengthW(H);
static void paintDelta(void){
 if(!inFlight||paintedText>=liveCount)return;
 if(richMode){U a=0,b=0;SendMessageW(history,176,(I)&a,(I)&b);if(a!=b)return;if(styled14())return;}
 static W tail[LIMIT*2];int n=0;
 while(paintedText<liveCount){
 W c=live[paintedText++];if(c==13)continue;
 if(c==10)tail[n++]=13;
 tail[n++]=c;
 }
 tail[n]=0;
 U first=0,last=0;
 SendMessageW(history,176,(I)&first,(I)&last);
 int end=GetWindowTextLengthW(history);
 SendMessageW(history,207,0,0);
 SendMessageW(history,177,end,end);
 SendMessageW(history,194,0,(I)tail);
 SendMessageW(history,207,1,0);
 if(first!=last)SendMessageW(history,177,first,last);
 else SendMessageW(history,183,0,0);
}
