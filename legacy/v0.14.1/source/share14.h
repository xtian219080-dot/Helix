static void pulseMenu(void);
static void finishReview(void);
static void local14(W*question,W*result){
 copy(localQuestion,question);copy(localAnswer,result);localScene=scene;
 SetWindowTextW(input,L"");refresh();note(L"仅本机");
}
static int extra14(int flags,U now){
 attached[0]=0;
 if((flags&1)&&!describeActivity(attached,now))return 0;
 if(flags&2){
 append(attached,L"\r\nHelix 中登记的资源（仅元数据）：\r\n");
 if(!catalog14(attached,6200,1,0))append(attached,L"暂无资源。");
 }
 return 1;
}
static void contextMenu14(void){
 H m=CreatePopupMenu();
 AppendMenuW(m,0,1,L"查看最近活动 · 本机");
 AppendMenuW(m,0,2,L"查看全部空间资源 · 本机");
 AppendMenuW(m,0,3,L"查看默认共享的资源");
 AppendMenuW(m,2048,0,0);
 AppendMenuW(m,attachNext&1?8:0,4,L"下一条附上最近活动");
 AppendMenuW(m,attachNext&2?8:0,5,L"下一条附上跨空间目录");
 AppendMenuW(m,*pinned14?8:0,7,*pinned14?L"停止共享固定目录":L"固定共享一份目录快照…");
 AppendMenuW(m,0,6,L"感知与主动询问…");
 int k=popup(chat,m);
 if(!k)return;
 if(k==6){pulseMenu();refresh();return;}
 if(k==7){
 if(*pinned14){zero(pinned14,sizeof pinned14);note(L"已停止共享");return;}
 if(!*secret){MessageBoxW(chat,L"先配置 AI 连接，或选择仅在本机查看。",name,64);return;}
 extra14(2,GetTickCount());
 static W consent[7400];
 copy(consent,L"将以下目录附在本空间后续每条 API 请求中？仅限当前运行和当前连接。切换空间、重新保存资源或连接后自动停止。回答可能保存。\r\n");
 append(consent,endpoint);append(consent,L"\r\n");append(consent,attached);
 if(MessageBoxW(chat,consent,L"共享固定目录",36|256)==6){copy(pinned14,attached);note(L"目录共享中");}
 zero(consent,sizeof consent);zero(attached,sizeof attached);return;
 }
 if(k<=3){
 if(k==3){attached[0]=0;if(!catalog14(attached,6200,0,here))copy(attached,L"本空间暂无已授权的资源。");}
 else extra14(k,GetTickCount());
 MessageBoxW(chat,attached,k==3?L"每次对话默认共享":L"本机预览",64);
 zero(attached,sizeof attached);return;
 }
 attachNext^=k==4?1:2;
 note(attachNext?L"发送前预览":L"");
}
static int prepare14(void){
 int flags=attachNext;
 if(activityQuery(prompt))flags|=1;
 if(resourceQuery(prompt)&&!*pinned14)flags|=2;
 if(!flags)return 1;
 int valid=extra14(flags,GetTickCount());
 if(!valid||!*secret){
 local14(prompt,attached);attachNext=0;zero(attached,sizeof attached);return 0;
 }
 static W review[7600];
 copy(review,L"本次附加信息将发往：");append(review,endpoint);
 append(review,L"\r\n回答可能引用这些信息并进入对话记录。\r\n是：发送   否：只在本机查看   取消：保留草稿\r\n\r\n");
 append(review,attached);
 int id=MessageBoxW(chat,review,L"本次上下文 · 发送前确认",3|256);
 zero(review,sizeof review);
 if(id==6&&(!(flags&1)||fresh(GetTickCount()))){attachNext=0;return 1;}
 if(id==6)note(L"活动已过期");
 if(id==7){local14(prompt,attached);attachNext=0;}
 zero(attached,sizeof attached);return 0;
}
