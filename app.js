const registry=[
 {id:"teach",toggle:"ct",view:"classroom"},
 {id:"plan",toggle:"cp",view:"calendar",activate:draw}
]
const prefs=load("hx.plugins",{teach:true,plan:true,current:"teach"})
function switchTo(id){
 const enabled=registry.filter(p=>prefs[p.id])
 const active=enabled.find(p=>p.id===id)||enabled[0]
 prefs.current=active?.id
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
 $(p.toggle).onchange=()=>{prefs[p.id]=$(p.toggle).checked;switchTo(prefs.current)}
}
$("manage").onclick=$("enable").onclick=()=>$("plugins").showModal()
$("schedule").onclick=()=>{
 const d=new Date();d.setDate(d.getDate()+1)
 switchTo("plan");edit(stamp(d),null,"复习 · "+s.course.title)
}
switchTo(prefs.current)
