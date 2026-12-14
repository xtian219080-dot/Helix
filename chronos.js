function stamp(d){
 return [d.getFullYear(),String(d.getMonth()+1).padStart(2,"0"),String(d.getDate()).padStart(2,"0")].join("-")
}
function dates(first){
 const offset=(first.getDay()+6)%7
 return Array.from({length:42},(_,i)=>stamp(new Date(first.getFullYear(),first.getMonth(),1+i-offset)))
}
function forMonth(events,prefix,kind){
 return events.filter(e=>e.date.startsWith(prefix)&&(kind==="全部"||kind===e.kind))
 .sort((a,b)=>(a.date+a.time).localeCompare(b.date+b.time))
}
function load(name,fallback){
 try{return JSON.parse(localStorage.getItem(name))??fallback}catch{return fallback}
}
function persist(name,obj){
 try{localStorage.setItem(name,JSON.stringify(obj));return true}
 catch{alert("本地存储不可用，请检查浏览器设置。");return false}
}
let events=visibleEvents(),editing,first=new Date()
first.setDate(1)
function edit(date,event,title=""){
 editing=event
 $("task").value=event?.title??title
 $("date").value=date
 $("kind").value=event?.kind??"复习"
 $("time").value=event?.time??""
 $("remove").hidden=!event
 $("editor").showModal()
}
function commit(next){
 if(!persist("hx.events",hiddenEvents().concat(next)))return
 events=next
 $("editor").close()
 draw()
}
$("form").onsubmit=e=>{
 e.preventDefault()
 const title=$("task").value.trim()
 if(!title)return $("task").focus()
 const date=$("date").value
 first=new Date(date.slice(0,7)+"-01T12:00")
 $("filter").value="全部"
 commit([...events.filter(x=>x!==editing),{space:editing?.space||currentSpace.id,title,date,time:$("time").value,kind:$("kind").value}])
}
$("remove").onclick=()=>{if(confirm("确定删除这项日程？"))commit(events.filter(x=>x!==editing))}
let dragging=null
function eventButton(e,full){
 const b=document.createElement("button")
 b.textContent=(full&&currentSpace.id==="all"?"["+spaceTitle(e.space)+"] ":"")+(full?e.date+"　"+e.kind+"　":"")+(e.time||"全天")+" "+e.title
 b.dataset.kind=e.kind;b.className="event";b.title=b.textContent
 b.onclick=()=>edit(e.date,e)
 b.draggable=true
 b.ondragstart=ev=>{dragging=e;ev.dataTransfer.setData("text/plain",e.date)}
 b.ondragend=()=>dragging=null
 return b
}
function draw(){
 const grid=$("grid"),prefix=stamp(first).slice(0,7),today=stamp(new Date())
 const shown=forMonth(events,prefix,$("filter").value)
 $("month").textContent=first.getFullYear()+" 年 "+(first.getMonth()+1)+" 月"
 $("count").textContent="本月显示 "+shown.length+" 项  ·  其中考试 "+shown.filter(e=>e.kind==="考试").length+" 场"
 grid.replaceChildren()
 for(const w of "一二三四五六日"){
 const el=document.createElement("small");el.textContent=w;grid.append(el)}
 for(const date of dates(first)){
 const cell=document.createElement("div"),day=document.createElement("button")
 day.textContent=Number(date.slice(-2));day.className=date===today?"current":"day"
 day.title=date;day.setAttribute("aria-label","添加 "+date+" 日程")
 cell.append(day)
 cell.onclick=ev=>{if(ev.target===cell||ev.target===day)edit(date)}
 if(!date.startsWith(prefix))cell.className="outside"
 else for(const e of shown.filter(e=>e.date===date))cell.append(eventButton(e,false))
 cell.ondragover=ev=>ev.preventDefault()
 cell.ondrop=ev=>{
 ev.preventDefault()
 if(!dragging)return
 first=new Date(date.slice(0,7)+"-01T12:00")
 commit(events.map(e=>e===dragging?{...e,date}:e));dragging=null}
 grid.append(cell)}
 $("list").replaceChildren(...shown.map(e=>eventButton(e,true)))
 if(!shown.length)$("list").textContent="暂无匹配日程，点击日期添加。"
}
$("prev").onclick=()=>{first.setMonth(first.getMonth()-1);draw()}
$("after").onclick=()=>{first.setMonth(first.getMonth()+1);draw()}
$("today").onclick=()=>{first=new Date();first.setDate(1);draw()}
$("filter").onchange=draw
$("add").onclick=()=>edit(stamp(new Date()).startsWith(stamp(first).slice(0,7))?stamp(new Date()):stamp(first))
