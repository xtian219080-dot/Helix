// Compiled first-party Ligase registry. The host owns all external actions.
enum {LG_ASK=1, LG_CLIP=2, LG_WEB=4, LG_PIN=8};
enum {TO_DRAFT,TO_GPT,TO_GEMINI};
typedef struct {
 U key,grants;W *id,*title,*author,*version,*inputType,*outputType;
 W *actions[4],*instructions[4];
} Ligase;
static const Ligase registry[]={
 {LG_ASK,LG_CLIP|LG_WEB|LG_PIN,L"helix.ask",L"材料处理",L"Helix",L"1.0",L"text/plain",L"draft",
 {L"解释",L"翻译",L"总结",L"自定义"},
 {L"请用易懂的中文解释下面的内容，给出一个例子，再问我一个检验理解的问题。",
 L"请在中英文之间翻译下面的内容，保留原文结构，标注关键术语的双语对应。",
 L"请概括下面内容的核心观点和依据，不要补充材料中没有的信息。",
 L""}}
};
static const Ligase*plugin(U key){
 for(U i=0;i<sizeof registry/sizeof registry[0];i++)if(registry[i].key==key)return registry+i;
 return 0;
}
static int permitted(Space*s,U id,U grant){
 const Ligase*l=plugin(id);return l&&(s->ligase&id)&&!(grant&~l->grants)&&(s->ligase&grant)==grant;
}
static int assemble(const Ligase*l,int task,W*material,W*custom,W*out){
 if(!l||task<0||task>=4||!*skip(material))return 0;
 W*instruction=task==3?custom:l->instructions[task];
 int n=length(instruction),m=length(material);
 if(n+m+(n?4:0)>4096)return -1;
 copy(out,instruction);if(n)append(out,L"\r\n\r\n");append(out,material);return 1;
}
static int appendDraft(W*out,W*q){
 if(length(out)+(*out?4:0)+length(q)>4096)return 0;
 if(*out)append(out,L"\r\n\r\n");
 append(out,q);return 1;
}
