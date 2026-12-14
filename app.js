const registry=[
 {id:"home",toggle:"ch",view:"workspace",activate:showHome},
 {id:"teach",name:"Chiron",label:"互动小课",tags:"老师 教学 复述 学习 教师 讲解 答疑",toggle:"ct",view:"classroom"},
 {id:"plan",name:"Chronos",label:"月历",tags:"日历 计划 考试 日程 时间 复习",toggle:"cp",view:"calendar",activate:draw}
]
function preferences(){return {searchBar:true,favBar:true,pins:["teach","plan"],home:true,teach:true,plan:true,resume:false,upcoming:false,...load(scoped("hx.plugins"),{}),home:true}}
let prefs=preferences()
function switchTo(id){
 if($("launcher").open)$("launcher").close()
 const enabled=registry.filter(p=>prefs[p.id])
 const active=enabled.find(p=>p.id===id)||enabled[0]
 if(active&&active.id!=="home")prefs.lastTool=active.id
 prefs.current=active?.id
 $("location").textContent=({home:"桌面",teach:"Chiron",plan:"Chronos"})[prefs.current]||"工具"
 $("searchBar").disabled=$("favBar").disabled=!prefs.home
 $("resume").disabled=!prefs.home||!prefs.teach
 $("upcoming").disabled=!prefs.home||!prefs.plan
 for(const p of registry){
  $(p.toggle).checked=!!prefs[p.id]
  $(p.id).hidden=!prefs[p.id]
  $(p.id).className=p===active?"primary":""
  $(p.view).hidden=p!==active
 }
 $("schedule").hidden=!prefs.plan
 $("blank").hidden=!!active
 active?.activate?.()
 persist(scoped("hx.plugins"),prefs)
}
for(const p of registry){
 $(p.id).onclick=()=>switchTo(p.id)
 $(p.toggle).onchange=()=>{prefs[p.id]=$(p.toggle).checked;switchTo(prefs.current==="home"&&!prefs.home?prefs.lastTool:prefs.current)}
}
$("manage").onclick=$("enable").onclick=()=>$("plugins").showModal()
$("schedule").onclick=()=>{
 const d=new Date();d.setDate(d.getDate()+1)
 switchTo("plan");edit(stamp(d),null,"复习 · "+s.course.title)
}
for(const key of ["resume","upcoming","favBar","searchBar"]){
 $(key).checked=prefs[key]
 $(key).onchange=()=>{prefs[key]=$(key).checked;switchTo("home")}
}
$("welcome").checked=load("hx.welcome",true)
$("welcome").onchange=()=>persist("hx.welcome",$("welcome").checked)
syncDesk()
switchTo(prefs.home?"home":prefs.lastTool||prefs.current)
if($("welcome").checked)openDaily()
