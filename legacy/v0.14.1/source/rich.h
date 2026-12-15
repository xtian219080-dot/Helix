// ASCII RTF with escaped UTF-16 code units, no embedded objects or links.
extern H LoadLibraryW(W*);
static int richMode;
static char doc14[10000000];
static U written14,read14;
static void emit14(const char*s){
 while(*s&&written14<sizeof(doc14)-1)doc14[written14++]=*s++;
}
static void integer14(int n){
 if(n<0){emit14("-");n=-n;}
 if(n>=10)integer14(n/10);
 char s[]={48+n%10,0};emit14(s);
}
static void literal14(W c){
 if(c==13)return;
 if(c==10){emit14("\\line ");return;}
 if(c<32||c>=127){emit14("\\u");integer14((short)c);emit14("?");return;}
 if(c=='{'||c=='}'||c=='\\')emit14("\\");
 char v[]={(char)c,0};emit14(v);
}
static void markdown14(W*s){
 int code=0;
 while(*s){
 W*end=s;while(*end&&*end!=10)end++;
 if(end-s>=3&&s[0]=='`'&&s[1]=='`'&&s[2]=='`'){code=!code;s=*end?end+1:end;continue;}
 emit14("{");
 if(code)emit14("\\f1\\fs20\\cf4\\highlight5 ");
 else if(*s=='#'){while(s<end&&*s=='#')s++;if(*s==' ')s++;emit14("\\b\\fs26\\cf2 ");}
 else if(*s=='>'){s++;emit14("\\cf4  |  ");}
 else if((*s=='-'||*s=='*')&&s[1]==' '){s+=2;emit14("\\bullet  ");}
 int strong=0,inlineCode=0;
 while(s<end){
 if(!code&&*s=='`'){inlineCode=!inlineCode;emit14(inlineCode?"{\\f1\\cf4\\highlight5 ":"}");s++;continue;}
 if(!code&&!inlineCode&&*s=='*'&&s[1]=='*'){strong=!strong;emit14(strong?"\\b ":"\\b0 ");s+=2;continue;}
 literal14(*s++);
 }
 if(inlineCode)emit14("}");
 emit14("}");
 if(*s){s++;emit14("\\line ");}
 }
}
static void message14(int user,W*s){
 emit14(user?"\\pard\\qr\\li540\\sa160\\sl300\\slmult1\\cf1\\fs22\\highlight3  ":"\\pard\\ql\\ri120\\sa190\\sl315\\slmult1\\cf1\\fs22\\highlight0 ");
 if(user){while(*s)literal14(*s++);}
 else markdown14(s);
 emit14(" \\highlight0\\par ");
}
static void format14(void){
 written14=read14=0;
 emit14("{\\rtf1\\ansi\\deff0\\uc1{\\fonttbl{\\f0 Microsoft YaHei UI;}{\\f1 Consolas;}}{\\colortbl;\\red232\\green239\\blue250;\\red147\\green233\\blue222;\\red52\\green68\\blue100;\\red185\\green194\\blue255;\\red34\\green43\\blue64;}\\f0 ");
 for(int i=0;i<count;i++)message14(!(i%2),turns[i]);
 if(inFlight){message14(1,prompt);message14(0,liveCount?live:L"…");}
 if(localScene==scene){message14(1,localQuestion);message14(0,localAnswer);}
 if(!count&&!inFlight&&localScene!=scene)message14(0,L"想从哪里开始？");
 emit14("}");doc14[written14]=0;
}
static U transfer14(I cookie,unsigned char*buf,int bytes,int*got){
 U size=written14-read14;if(size>(U)bytes)size=bytes;
 for(U j=0;j<size;j++)buf[j]=doc14[read14++];
 *got=size;return 0;
}
#pragma pack(push,4)
typedef struct{I cookie;U error;U(*callback)(I,unsigned char*,int,int*);} EditStream14;
#pragma pack(pop)
static int styled14(void){
 if(!richMode)return 0;
 format14();if(written14>=sizeof(doc14)-1)return 0;
 EditStream14 io={0,0,transfer14};
 SendMessageW(history,11,0,0);SendMessageW(history,207,0,0);
 SendMessageW(history,0x449,2,(I)&io);
 SendMessageW(history,207,1,0);SendMessageW(history,11,1,0);
 if(io.error||!read14)return 0;
 SendMessageW(history,177,-1,-1);SendMessageW(history,183,0,0);
 InvalidateRect(history,0,1);paintedText=inFlight?liveCount:0;return 1;
}
