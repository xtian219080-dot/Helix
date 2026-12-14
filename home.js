// Home owns no course data. Cards only read enabled plugins.
function showHome(){
 drawDesk()
 editingPins=false
 $("findPlugin").value=""
 refreshLauncher()
 const cards=$("cards")
 cards.replaceChildren()
 function card(text,action){
  const b=document.createElement("button")
  b.textContent=text
  b.onclick=action
  cards.append(b)
 }
 if(prefs.resume&&prefs.teach){
  card("继续学习 · "+(s.i+1)+" / 4\n"+s.course.title,()=>switchTo("teach"))
 }
 if(prefs.upcoming&&prefs.plan){
  const today=stamp(new Date())
  const next=events.filter(e=>e.date>=today).sort((a,b)=>(a.date+a.time).localeCompare(b.date+b.time)).slice(0,3)
  if(!next.length)card("近期日程\n添加第一项安排",()=>{switchTo("plan");edit(today)})
  for(const e of next)card(e.date+"  "+(e.time||"全天")+"\n"+e.title,()=>{
   first=new Date(e.date.slice(0,7)+"-01T12:00")
   $("filter").value="全部"
   switchTo("plan")
  })
 }
}

let editingPins=false
function matchingPlugins(query){
 const term=query.trim().toLowerCase()
 return registry.filter(p=>p.name&&prefs[p.id]&&
  [p.name,p.label,p.tags].join(" ").toLowerCase().includes(term))
}
function refreshLauncher(){
 const term=$("findPlugin").value.trim()
 $("searchBox").hidden=!prefs.searchBar
 $("favGroup").hidden=!prefs.favBar&&!term
 $("launcher").hidden=!prefs.favBar&&!prefs.searchBar
 $("customize").hidden=!!term
 $("customize").textContent=editingPins?"完成":"编辑"
 $("favTitle").textContent=term?"搜索结果":editingPins?"选择常用插件":"常用插件"
 const list=$("shortcuts")
 list.replaceChildren()
 for(const p of matchingPlugins(term)){
  const pinned=prefs.pins.includes(p.id)
  if(!term&&!editingPins&&!pinned)continue
  const b=document.createElement("button")
  b.dataset.tool=p.id
  b.textContent=p.label+"\n"+p.name
  if(editingPins){
   b.setAttribute("aria-pressed",String(pinned))
   b.onclick=()=>{
    prefs.pins=pinned?prefs.pins.filter(id=>id!==p.id):[...prefs.pins,p.id]
    persist(scoped("hx.plugins"),prefs)
    refreshLauncher()
   }
  }else b.onclick=()=>switchTo(p.id)
  list.append(b)
 }
 $("emptyHint").textContent=list.children.length?"":term?"未找到已启用的插件，试试「教学」或「日历」。":editingPins?"请先在插件设置中启用工具。":"点击编辑，选择常用插件。"
}
$("customize").onclick=()=>{editingPins=!editingPins;refreshLauncher()}
$("findPlugin").oninput=()=>{editingPins=false;refreshLauncher()}
$("findPlugin").onkeydown=e=>{
 if(e.isComposing)return
 if(e.key==="Escape"){
  e.preventDefault()
  $("findPlugin").value=""
  $("findPlugin").oninput()
 }
 if(e.key==="Enter"&&$("findPlugin").value.trim()){
  const firstMatch=matchingPlugins($("findPlugin").value)[0]
  if(firstMatch)switchTo(firstMatch.id)
 }
}
document.onkeydown=e=>{
 if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==="k"&&$("daily").hidden&&prefs.home&&prefs.searchBar&&!document.querySelector("dialog[open]")){
  e.preventDefault()
  switchTo("home")
  $("findPlugin").focus()
 }
}
