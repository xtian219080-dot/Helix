const registry=[
 {id:"home",toggle:"ch",view:"workspace",activate:showHome},
 {id:"teach",toggle:"ct",view:"classroom"},
 {id:"plan",toggle:"cp",view:"calendar",activate:draw}
]
const prefs={home:true,teach:true,plan:true,resume:false,upcoming:false,...load("hx.plugins",{})}
function switchTo(id){
 const enabled=registry.filter(p=>prefs[p.id])
 const active=enabled.find(p=>p.id===id)||enabled[0]
 if(active&&active.id!=="home")prefs.lastTool=active.id
 prefs.current=active?.id
 $("location").textContent=({home:"首页",teach:"Chiron",plan:"Chronos"})[prefs.current]||"插件"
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
 persist("hx.plugins",prefs)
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
for(const key of ["resume","upcoming"]){
 $(key).checked=prefs[key]
 $(key).onchange=()=>{prefs[key]=$(key).checked;switchTo("home")}
}
switchTo(prefs.home?"home":prefs.lastTool||prefs.current)
