// Home owns no course data. Cards only read enabled plugins.
function showHome(){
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
