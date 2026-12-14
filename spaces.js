// Flat workspaces. The global workspace keeps the original v0.1 storage keys.
function makeSpace(id,name){
 return {id,name,wall:"coast",side:"off",items:[],chat:[],draft:""}
}
let library=load("hx.spaces",null)||{selected:"all",spaces:[makeSpace("all","全局空间")]}
let currentSpace=library.spaces.find(w=>w.id===library.selected)||library.spaces[0]
let folderId="",itemEdit,creating=false,dragItem=null
const scoped=key=>currentSpace.id==="all"?key:key+"."+currentSpace.id
const spaceTitle=id=>library.spaces.find(w=>w.id===(id||"all"))?.name||"全局空间"
function visibleEvents(){
 return load("hx.events",[]).filter(e=>currentSpace.id==="all"||e.space===currentSpace.id)
}
function hiddenEvents(){
 return currentSpace.id==="all"?[]:load("hx.events",[]).filter(e=>e.space!==currentSpace.id)
}
function storeDesk(){return persist("hx.spaces",library)}
function choice(select,id,name){
 const opt=document.createElement("option")
 opt.value=id;opt.textContent=name;select.append(opt)
}
function syncDesk(){
 if(currentSpace.side!=="off")currentSpace.lastSide=currentSpace.side
 $("spaces").replaceChildren()
 for(const w of library.spaces)choice($("spaces"),w.id,w.name)
 $("spaces").value=currentSpace.id
 $("layout").className=currentSpace.wall+" "+currentSpace.side
 applyWallpaper($("layout"),currentSpace)
 $("assistantBox").hidden=currentSpace.side==="off"
 $("toggleAI").title=currentSpace.side==="off"?"展开 AI · Ctrl /":"收起 AI"
 $("message").value=currentSpace.draft
 $("chatSpace").textContent=currentSpace.name+" · 独立对话"
 $("chatInfo").textContent="通过连接设置中的 API 发送桌面指令和最近 8 条消息，请勿输入隐私资料。"
 for(const key of ["resume","upcoming","favBar","searchBar"])$(key).checked=prefs[key]
 paintChat()
}
function enterSpace(id){
 const dest=library.spaces.find(w=>w.id===id)
 if(!dest)return
 $("assistantBox").removeAttribute("style");currentSpace=dest;library.selected=id;storeDesk()
 folderId="";dragItem=null;dragging=null;lessonRequest++
 for(const key of ["topic","doubt","data","report","answer"])$(key).value=""
 prefs=preferences();events=visibleEvents();$("filter").value="全部"
 first=new Date();first.setDate(1)
 s=load(scoped("helix2"),null)
 if(s)render();else start(sample,"离线示范 · 肺循环")
 syncDesk();switchTo(prefs.home?"home":prefs.lastTool)
}
$("spaces").onchange=()=>enterSpace($("spaces").value)
function configure(fresh){
 creating=fresh
 $("spaceName").value=fresh?"":currentSpace.name
 $("spaceName").disabled=!fresh&&currentSpace.id==="all"
 $("dropSpace").hidden=fresh||currentSpace.id==="all"
 $("wall").value=fresh?"coast":currentSpace.wall
 $("side").value=fresh?"off":currentSpace.side
 setupAppearance(fresh)
 $("custom").showModal()
}
$("newSpace").onclick=()=>configure(true)
$("options").onclick=()=>configure(false)
$("saveSpace").onclick=()=>{
 const name=$("spaceName").value.trim()
 if(!name||library.spaces.some(w=>(creating||w!==currentSpace)&&w.name===name))return alert("请填写不重复的空间名。")
 const previous=JSON.stringify(library)
 const w=creating?makeSpace(crypto.randomUUID(),name):currentSpace
 Object.assign(w,{name,wall:$("wall").value,side:$("side").value})
 Object.assign(w,{picture:nextPicture,persona:$("persona").value.trim(),launch:[...launchDraft]})
 if(creating)library.spaces.push(w)
 if(!storeDesk()){
  library=JSON.parse(previous);currentSpace=library.spaces.find(x=>x.id===library.selected);return
 }
 $("custom").close()
 if(creating)enterSpace(w.id)
 else{storeDesk();syncDesk()}
}
$("dropSpace").onclick=()=>{
 const id=currentSpace.id
 if(id==="all"||!confirm("永久删除「"+currentSpace.name+"」的全部笔记、网页、对话、课程和日程？"))return
 if(!persist("hx.events",hiddenEvents()))return
 library.spaces=library.spaces.filter(w=>w.id!==id)
 for(const key of ["hx.plugins","helix2"])localStorage.removeItem(scoped(key))
 $("custom").close();enterSpace("all")
}
function editItem(kind,i){
 itemEdit=i||{name:"",kind,parent:folderId}
 $("entryHeading").textContent=({folder:"文件夹",link:"网页快捷方式",note:"笔记"})[kind]
 $("itemName").value=itemEdit.name
 $("itemNote").value=i?.text||""
 $("itemUrl").value=i?.url||""
 $("autoLabel").hidden=kind!=="link";$("autoOpen").checked=!!i&&!!currentSpace.launch?.includes(i.id)
 $("linkLabel").hidden=kind!=="link";$("noteLabel").hidden=kind!=="note"
 $("dropItem").hidden=!i;$("parentLabel").hidden=kind==="folder"
 $("parentFolder").replaceChildren();choice($("parentFolder"),"","桌面")
 for(const f of currentSpace.items.filter(x=>x.kind==="folder"))choice($("parentFolder"),f.id,f.name)
 $("parentFolder").value=itemEdit.parent
 $("entry").showModal()
}
for(const kind of ["folder","link","note"])$(kind).onclick=()=>editItem(kind)
function webUrl(value){
 const url=new URL(value)
 if(!["https:","http:"].includes(url.protocol)||url.username||url.password)throw Error()
 return url.href
}
$("saveItem").onclick=()=>{
 const name=$("itemName").value.trim()
 if(!name&&itemEdit.kind!=="link")return $("itemName").focus()
 if(itemEdit.kind==="link"){
  try{itemEdit.url=webUrl($("itemUrl").value)}catch{return alert("请填写有效的 http 或 https 网址。")}
 }
 if(itemEdit.kind==="note")itemEdit.text=$("itemNote").value
 itemEdit.name=name||new URL(itemEdit.url).hostname
 if(itemEdit.parent!==$("parentFolder").value)delete itemEdit.pos
 itemEdit.parent=itemEdit.kind==="folder"?"":$("parentFolder").value
 if(!itemEdit.id){itemEdit.id=crypto.randomUUID();currentSpace.items.push(itemEdit)}
 if(itemEdit.kind==="link"){
  const ids=new Set(currentSpace.launch)
  if($("autoOpen").checked)ids.add(itemEdit.id);else ids.delete(itemEdit.id)
  currentSpace.launch=[...ids]
 }
 if(storeDesk()){$("entry").close();drawDesk()}
}
$("dropItem").onclick=()=>{
 if(!confirm("删除该项目？文件夹内的内容将移回桌面。"))return
 currentSpace.items=currentSpace.items.filter(x=>x!==itemEdit)
 for(const x of currentSpace.items)if(x.parent===itemEdit.id)x.parent=""
 storeDesk();$("entry").close();drawDesk()
}
function dropOn(target){
 if(!dragItem||dragItem===target)return
 const arr=currentSpace.items
 delete dragItem.pos
 if(target?.kind==="folder"&&dragItem.kind!=="folder")dragItem.parent=target.id
 else if(!target)dragItem.parent=""
 else{
  arr.splice(arr.indexOf(dragItem),1)
  arr.splice(arr.indexOf(target),0,dragItem)
 }
 dragItem=null;storeDesk();drawDesk()
}
$("rootFolder").onclick=()=>{folderId="";drawDesk()}
$("rootFolder").ondragover=e=>e.preventDefault()
$("rootFolder").ondrop=e=>{e.preventDefault();dropOn(null)}
function drawDesk(){
 const w=currentSpace,grid=$("icons")
 $("crumb").hidden=!folderId
 $("folderName").textContent=w.items.find(x=>x.id===folderId)?.name||""
 $("folder").hidden=!!folderId
 grid.replaceChildren()
 for(const x of w.items.filter(x=>x.parent===folderId)){
  const tile=document.createElement("div"),open=document.createElement("button"),more=document.createElement("button")
  tile.className="tile "+x.kind
  open.textContent=x.name;open.title=x.url||x.name
  open.onclick=()=>{
   if(x.kind==="folder"){folderId=x.id;drawDesk()}
   if(x.kind==="link")window.open(webUrl(x.url),"_blank","noopener,noreferrer")
   if(x.kind==="note")editItem("note",x)
  }
  more.textContent="•••";more.title="编辑 "+x.name;more.onclick=()=>editItem(x.kind,x)
  tile.append(open,more);tile.draggable=true
  tile.ondragstart=e=>{dragItem=x;e.dataTransfer.setData("text/plain",x.id)}
  tile.ondragover=e=>e.preventDefault()
  tile.ondragend=()=>dragItem=null
  tile.ondrop=e=>{e.preventDefault();e.stopPropagation();dropOn(x)}
  placeIcon(tile,x);grid.append(tile)
 }
}
const pending=new Set()
function paintChat(){
 $("messages").replaceChildren()
 for(const m of currentSpace.chat){
  const p=document.createElement("p");p.className=m.role;p.textContent=m.text;$("messages").append(p)
 }
 if(!currentSpace.chat.length)$("messages").textContent="今天想弄懂什么？"
 $("send").disabled=pending.has(currentSpace)
 $("messages").scrollTop=$("messages").scrollHeight
}
$("toggleAI").onclick=$("hideChat").onclick=()=>{
 currentSpace.side=currentSpace.side==="off"?currentSpace.lastSide||"right":"off"
 storeDesk();syncDesk()
 if(currentSpace.side!=="off")$("message").focus()
}
$("clearChat").onclick=()=>{
 if(!pending.has(currentSpace)&&confirm("清空本空间的对话记录？")){
  currentSpace.chat=[];storeDesk();paintChat()
 }
}
$("message").oninput=()=>{currentSpace.draft=$("message").value;storeDesk()}
$("message").onkeydown=e=>{
 if(!e.isComposing&&e.key==="Enter"&&(e.ctrlKey||e.metaKey)){e.preventDefault();$("send").click()}
}
$("send").onclick=async()=>{
 const w=currentSpace,input=$("message").value,text=input.trim()
 if(!text||pending.has(w))return
 pending.add(w);paintChat();$("chatInfo").textContent="思考中…"
 const request={instructions:w.persona||"",space:w.name,history:w.chat.slice(-8),question:text}
 try{
  const reply=await core.ask("作为医学生的学习助手，简明解释并用一个问题检查理解。不要提供个人诊疗建议。请遵循 instructions 中的教学偏好。对话数据："+JSON.stringify(request))
  if(!library.spaces.includes(w))return
  w.chat.push({role:"user",text},{role:"assistant",text:reply})
  if(w.draft===input)w.draft=""
  storeDesk()
  if(currentSpace===w){$("message").value=w.draft;$("chatInfo").textContent="仅供学习，医学内容请核对教材。"}
 }catch(err){if(currentSpace===w)$("chatInfo").textContent=err.message}
 finally{pending.delete(w);if(currentSpace===w)paintChat()}
}
