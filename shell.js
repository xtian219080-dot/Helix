// Browser-only controls. Switching views preserves the original data keys.
function remaining(run,now=Date.now()){
 const budget=run.habit.steps[run.index].minutes*60000
 const elapsed=(run.elapsed||0)+(run.since&&!run.paused?Math.max(0,now-run.since):0)
 const seconds=Math.max(0,Math.ceil((budget-elapsed)/1000))
 return String(Math.floor(seconds/60)).padStart(2,"0")+":"+String(seconds%60).padStart(2,"0")
}
function habitLabel(run){
 if(!run||run.index>=run.habit.steps.length)return ""
 const step=run.habit.steps[run.index]
 return (run.paused?"Ⅱ ":"● ")+run.habit.name+"　"+(run.index+1)+"/"+run.habit.steps.length+" · "+step.who+" "+remaining(run)
}
function refreshShell(){
 $("clock").textContent=new Date().toLocaleTimeString("zh-CN",{hour:"2-digit",minute:"2-digit"})
 const text=habitLabel(currentSpace.studio?.run)
 if($("capsule").textContent!==text)$("capsule").textContent=text;$("capsule").hidden=!text
}
$("capsule").onclick=()=>showStudio("run")
$("deskList").onclick=showGallery
$("quick").onclick=()=>{
 $("plugins").close()
 switchTo("home")
 if(!prefs.searchBar&&!prefs.favBar)return
 $("launcher").showModal()
 if(prefs.searchBar)$("findPlugin").focus()
}
$("toolsPage").onclick=()=>{$("resourceMenu").close();showStudio("res")}
$("resources").onclick=()=>$("resourceMenu").showModal()
for(const [id,dialog] of Object.entries({settings:"plugins",options:"plugins",link:"resourceMenu",note:"resourceMenu",folder:"resourceMenu",align:"resourceMenu"})){
 const original=$(id).onclick
 $(id).onclick=()=>{
  $(dialog).close()
  if(dialog==="resourceMenu"&&prefs.current!=="home")switchTo("home")
  original()
 }
}
if(typeof window!=="undefined"){
 $("spaces").addEventListener("change",()=>{$("icons").hidden=false})
 $("daily").addEventListener("click",()=>$("spaces").blur())

 refreshShell()
 window.setInterval(refreshShell,1000)
 let hiding
 function reveal(){
  document.body.classList.add("awake")
  clearTimeout(hiding)
  hiding=setTimeout(()=>document.body.classList.remove("awake"),2600)
 }
 $("daily").addEventListener("click",reveal)
 $("peek").onclick=reveal
 $("topEdge").onpointerenter=reveal
 document.addEventListener("pointermove",e=>{
  if(e.clientY<=10||e.clientY>=innerHeight-18)reveal()
 })
 if($("daily").hidden)reveal()
 document.addEventListener("keydown",e=>{
  if(!$("daily").hidden||document.querySelector("dialog[open]"))return
  if(e.key==="Tab")reveal()
  if(e.key==="Escape"&&!$("assistantBox").hidden)$("hideChat").click()
  if((e.ctrlKey||e.metaKey)&&e.key==="/"){e.preventDefault();$("toggleAI").click()}
 })
 const bg=e=>!e.target.closest("button,dialog,textarea,input,select,article,aside,header,.tile,#assistantBox")&&prefs.current==="home"
 $("layout").oncontextmenu=e=>{if(bg(e)){e.preventDefault();$("resources").click()}}
 $("layout").ondblclick=e=>{if(bg(e))$("icons").hidden=!$("icons").hidden}
 const box=$("assistantBox"),handle=$("handle")
 handle.onpointerdown=e=>{
  if(e.target.closest("button")||e.button!==0)return
  const rect=box.getBoundingClientRect(),dx=e.clientX-rect.left,dy=e.clientY-rect.top
  handle.setPointerCapture(e.pointerId)
  handle.onpointermove=m=>{
   box.style.left=Math.max(0,Math.min(innerWidth-box.offsetWidth,m.clientX-dx))+"px"
   box.style.top=Math.max(0,Math.min(innerHeight-box.offsetHeight,m.clientY-dy))+"px"
   box.style.right="auto"
  }
 }
 handle.onlostpointercapture=()=>handle.onpointermove=null
 window.addEventListener("resize",()=>box.removeAttribute("style"))
}
