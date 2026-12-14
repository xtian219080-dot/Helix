function launchLabel(w){
 const count=launchUrls(w).length
 return count?"打开 "+count+" 个网页":"设置启动网页"
}
function refreshLaunchButton(){
 $("prepare").textContent=launchLabel(currentSpace)
 $("prepare").title=launchUrls(currentSpace).join("\n")||"选择要一键打开的网页"
}
function resourceMatches(query){
 const term=query.toLowerCase().trim()
 return [...currentSpace.items,...(currentSpace.studio?.tools||[])].filter(t=>
  [t.name,t.use,t.url].join(" ").toLowerCase().includes(term))
}
function visitResource(t){
 $("launcher").close()
 if(t.url)return openLink(t)
 if(!t.kind)return showStudio("res")
 if(t.kind==="note")return editItem("note",t)
 folderId=t.id;$("icons").hidden=false;drawDesk()
}
function showMatches(){
 const list=$("shortcuts"),hits=resourceMatches($("findPlugin").value)
 list.replaceChildren()
 for(const t of hits){
  const type=({folder:"文件夹",note:"笔记",link:"网页"})[t.kind]||"资源"
  list.append(makeButton(type+" · "+t.name,()=>visitResource(t)))
 }
 $("emptyHint").textContent=hits.length?"":"暂无匹配资源"
}
$("quick").onclick=()=>{
 $("plugins").close()
 $("findPlugin").value=""
 showMatches()
 $("launcher").showModal()
 $("findPlugin").focus()
}
$("findPlugin").oninput=showMatches
$("findPlugin").onkeydown=e=>{
 if(e.isComposing||e.key!=="Enter")return
 const t=resourceMatches($("findPlugin").value)[0]
 if(t)visitResource(t)
}
document.onkeydown=e=>{
 if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==="k"&&$("daily").hidden&&!document.querySelector("dialog[open]")){
  e.preventDefault();$("quick").onclick()
 }
}
