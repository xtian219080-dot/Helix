// Worker owns the byte buffer. Decode UTF-8 only at full line boundaries.
typedef struct{int buffered,checked,start,stream,done,finished,size;} DeltaReader;
static W piece[LIMIT];
static int eventLine(DeltaReader*r,W*s){
 s=skip(s);
 if(same(s,L"[DONE]")){r->done=1;return 1;}
 if(!*s)return 1;
 if(field(s,L"error"))return 0;
 W *a=field(s,L"choices");
 if(!a||*a!='[')return 0;
 W *choice=skip(a+1);if(*choice==']')return 1;
 W *reason=field(choice,L"finish_reason");
 if(reason&&*reason=='"')r->finished=1;
 W *delta=field(choice,L"delta");
 W *content=field(delta,L"content");
 if(!content)content=field(field(choice,L"message"),L"content");
 if(!content||*content=='n')return 1;
 if(!stringEnd(content,piece))return 0;
 int n=length(piece);
 if(n>=LIMIT-r->size)return 0;
 copy(answer+r->size,piece);r->size+=n;return 1;
}
static int drain(DeltaReader*r,int eof){
 int consumed=r->start;
 for(int i=r->checked;i<r->buffered+eof;i++){
 if(i<r->buffered&&raw[i]!='\n'&&raw[i]!='\r')continue;
 int off=consumed;
 if(i-off>=3&&(unsigned char)raw[off]==239&&(unsigned char)raw[off+1]==187&&(unsigned char)raw[off+2]==191)off+=3;
 if(i-off>=5&&raw[off]=='d'&&raw[off+1]=='a'&&raw[off+2]=='t'&&raw[off+3]=='a'&&raw[off+4]==':'){
 r->stream=1;
 int bytes=i-off-5;
 if(bytes){
 int n=MultiByteToWideChar(65001,8,raw+off+5,bytes,response,CAP-1);
 if(!n)return 0;
 response[n]=0;
 if(!eventLine(r,response))return 0;
 }
 }
 if(r->done)return 1;
 consumed=i+1;
 }
 if(!eof&&r->stream&&consumed){
 r->start=0;r->buffered-=consumed;
 for(int j=0;j<r->buffered;j++)raw[j]=raw[consumed+j];
 }
 if(!r->stream)r->start=consumed;
 r->checked=r->buffered;
 if(eof&&!r->stream){
 int n=MultiByteToWideChar(65001,8,raw,r->buffered,response,CAP-1);
 response[n]=0;return n&&parse(response);
 }
 return !eof||(r->size&&r->finished);
}
