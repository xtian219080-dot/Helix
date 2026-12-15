// Generic, local-machine persistent credential for the current Windows user.
typedef struct{U flags,type;W *target,*comment;U time[2],size;H data;U persist,attrs;H attributes;W *alias,*user;} Credential;
extern int CredReadW(W*,U,U,Credential**),CredWriteW(Credential*,U),CredDeleteW(W*,U,U);
extern void CredFree(H);
extern U GetLastError(void);
static W vaultName[]=L"Helix.Strand.ChatCompletions";
static H rememberButton,testButton;
static int stored,wantStore,testing;
typedef struct{W address[512],key[512];} Record;
static int validKey(W*k){
 if(!*k)return 0;
 for(;*k;k++)if(*k<=32||*k>=127)return 0;
 return 1;
}
static int matches(Record*r,W*url){
 return !r->address[511]&&!r->key[511]&&same(url,r->address)&&validKey(r->key);
}
static void loadVault(void){
 Credential*c=0;
 if(!CredReadW(vaultName,1,0,&c))return;
 if(c->size==sizeof(Record)&&c->data){
 Record*r=c->data;
 if(matches(r,endpoint)){copy(secret,r->key);stored=1;}
 zero(r,sizeof *r);
 }
 CredFree(c);
}
static int updateVault(int keepKey){
 if(!keepKey)return CredDeleteW(vaultName,1,0)||GetLastError()==1168;
 static Record r;
 copy(r.address,newAddr);copy(r.key,newKey);
 Credential c={0,1,vaultName,0,{0},sizeof r,&r,2,0,0,0,L"Helix"};
 int ok=CredWriteW(&c,0);zero(&r,sizeof r);return ok;
}
static void storageLabel(void){
 SetWindowTextW(rememberButton,wantStore?L"记住密钥  ·  开":L"记住密钥  ·  关");
}
static void probeBody(W*m){
 used=0;add(L"{\"model\":");quote(m);
 add(L",\"stream\":true,\"messages\":[{\"role\":\"user\",\"content\":\"Reply only OK\"}]}");body[used]=0;
}
