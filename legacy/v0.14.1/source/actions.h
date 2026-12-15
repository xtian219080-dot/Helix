static void menu(Pt p,int item){
 SetForegroundWindow(win);H m=CreatePopupMenu();
 int j=cardIndex(item);
 if(j>=0)AppendMenuW(m,0,9,L"编辑此资源");
 for(int i=0;i<quantity;i++)AppendMenuW(m,i==scene?8:0,100+i,spaces[i]->p.title);
 AppendMenuW(m,2048,0,0);AppendMenuW(m,0,1,L"设置");AppendMenuW(m,0,2,L"从当前桌面创建");AppendMenuW(m,0,7,L"AI 对话");
 AppendMenuW(m,0,10,L"材料处理权限");AppendMenuW(m,0,11,L"处理材料    Alt + Shift + Q");
 AppendMenuW(m,0,3,L"回到右侧中央");AppendMenuW(m,0,4,hidden?L"显示 Strand":L"隐藏到托盘");AppendMenuW(m,0,6,L"退出 Helix Strand");
 AppendMenuW(m,2048,0,0);AppendMenuW(m,0,20,L"切换配色");AppendMenuW(m,0,21,L"切换转速");AppendMenuW(m,0,22,L"切换大小");
 int choice=popup(win,m);
 if(choice>=100)pickScene(choice-100);
 if(choice==10)showPanel(lgHub);
 if(choice==11)beginAsk(0);
 if(choice==1)showPanel(hub);
 if(choice==2)draft(2,0);
 if(choice==9){draft(0,j);if(current==space)expandOptions(1);}
 if(choice==7)showPanel(chat);
 if(choice==20)style.tint=(style.tint+1)%4;
 if(choice==21)style.speed=(style.speed+1)%3;
 if(choice==22)style.size=(style.size+1)%3;
 if(choice>=20&&choice<=22)keepStyle();
 if(choice==3){center();keepStyle();animate(0);}
 if(choice==4){hidden=!hidden;ShowWindow(win,hidden?0:8);animate(0);}
 if(choice==6)quit();
 cached=-100;render();
}
static void click(Pt p){
 int id=hit(p);
 if(id<0){toggle();return;}
 if(id==17){if(permitted(here,LG_ASK,LG_PIN))beginAsk(0);else showPanel(lgHub);return;}
 if(id==8){draft(0,0);if(current==space)chooseImport();return;}
 if(id==13){launch();return;}
 if(id==9||id==7){showPanel(id==9?hub:chat);return;}
 if(id==10){animate(0);return;}
 if(id<3){if(offset+id>=quantity)draft(1,0);else pickScene(offset+id);return;}
 if(id==14||id==15){slide(id==14?-1:1);cached=-100;render();return;}
 int n=cardIndex(id);if(n<0)return;
 if(n>=here->size){draft(0,0);if(current==space)chooseImport();return;}
 Resource*r=&here->items[n].data;W*s=r->path;
 if(!*s){MessageBoxW(win,*r->ability?r->ability:L"仅登记的资源，可右键编辑能力描述。",r->title,64);return;}
 busy=1;
 if(!allowed(s)||ShellExecuteW(win,L"open",s,0,0,1)<=32)MessageBoxW(win,L"无法打开，请右键编辑资源。",name,48);
 else{flash=1;SetTimer(win,3,700,0);animate(0);}busy=0;
}
