// Browser fullscreen keeps the same DOM, drafts and timers alive.
function syncScreen(){
 $("fullscreen").textContent=document.fullscreenElement?"退出全屏":"全屏"
}
$("fullscreen").onclick=async()=>{
 try{
  if(document.fullscreenElement)await document.exitFullscreen()
  else await document.documentElement.requestFullscreen()
 }catch{alert("当前浏览器未允许网页全屏。可尝试按 F11 切换。")}
 syncScreen()
}
document.onfullscreenchange=syncScreen

let nextPicture="",launchDraft=new Set(),imageTicket=0
function applyWallpaper(el,w){
 if(!el.style)return
 el.style.backgroundImage=w.picture?.startsWith("data:image/jpeg;base64,")?
  'linear-gradient(#ffffff44,#ffffff55),url("'+w.picture+'")':""
}
function websites(w){
 return [...w.items.filter(x=>x.kind==="link"),...(w.studio?.tools||[]).filter(t=>t.url)]
}
function launchUrls(w){
 return [...new Set(websites(w).filter(t=>w.launch?.includes(t.id)).map(t=>webUrl(t.url)))]
}
function visit(w,launch=false){
 const urls=launch?launchUrls(w):[]
 if(urls.length>1&&!confirm("准备打开以下网页，浏览器可能会拦截多个弹窗。\n"+urls.join("\n")))return
 $("gallery").close()
 if(currentSpace!==w)enterSpace(w.id)
 else if(prefs.home)switchTo("home")
 if(!launch)return
 if(!urls.length){configure(false);return}
 for(const url of urls)openLink({url})
}
$("prepare").onclick=()=>visit(currentSpace,true)
function setupAppearance(fresh){
 imageTicket++
 nextPicture=fresh?"":currentSpace.picture||""
 $("wallpaper").value="";$("saveSpace").disabled=false
 $("picInfo").textContent=nextPicture?" 正在使用本地壁纸":" 图片仅保存在本机"
 $("persona").value=fresh?"":currentSpace.persona||""
 launchDraft=new Set(fresh?[]:currentSpace.launch)
 const list=$("launchChoices")
 list.replaceChildren()
 for(const t of fresh?[]:websites(currentSpace)){
  const row=document.createElement("label"),box=document.createElement("input")
  box.type="checkbox";box.checked=launchDraft.has(t.id)
  box.onchange=()=>box.checked?launchDraft.add(t.id):launchDraft.delete(t.id)
  row.textContent=t.name+" · "+new URL(t.url).hostname
  row.prepend(box);list.append(row)
 }
 if(!list.children.length)list.textContent="先在桌面添加网页，勾选「加入启动环境」。"
}
$("clearPic").onclick=()=>{
 imageTicket++;nextPicture="";$("wallpaper").value=""
 $("saveSpace").disabled=false;$("picInfo").textContent=" 保存后应用预设背景"
}
$("wallpaper").onchange=async()=>{
 const file=$("wallpaper").files[0]
 if(!file)return
 const ticket=++imageTicket
 $("saveSpace").disabled=true
 try{
  if(!["image/png","image/jpeg","image/webp"].includes(file.type)||file.size>12000000)throw Error()
  const img=await createImageBitmap(file)
  if(ticket!==imageTicket){img.close();return}
  const canvas=document.createElement("canvas"),k=Math.min(1,1440/Math.max(img.width,img.height))
  canvas.width=Math.max(1,Math.round(img.width*k));canvas.height=Math.max(1,Math.round(img.height*k))
  canvas.getContext("2d").drawImage(img,0,0,canvas.width,canvas.height)
  img.close()
  nextPicture=canvas.toDataURL("image/jpeg",.72)
  $("picInfo").textContent=" 已压缩，保存后生效"
 }catch{if(ticket===imageTicket)$("picInfo").textContent=" 请选择 12 MB 以内的 PNG、JPEG 或 WebP"}
 finally{if(ticket===imageTicket)$("saveSpace").disabled=false}
}
function copyDesk(w){
 const name=prompt("新桌面名称（复制壁纸、网页、文件夹、助手指令和插件偏好，不复制笔记、对话或日程）",w.name+" 副本")?.trim()
 if(!name)return
 if(name.length>36||library.spaces.some(x=>x.name===name))return alert("名称重复或超过 36 字。")
 const d=makeSpace(crypto.randomUUID(),name)
 for(const key of ["picture","wall","side","persona"])d[key]=w[key]
 d.items=structuredClone(w.items.filter(i=>i.kind!=="note"))
 const tools=structuredClone(w.studio?.tools||[])
 studioState(d).tools=tools
 d.launch=[...(w.launch||[])]
 library.spaces.push(d)
 if(!storeDesk()){library.spaces.pop();return}
 persist("hx.plugins."+d.id,load(w.id==="all"?"hx.plugins":"hx.plugins."+w.id,{}))
 showGallery()
}
function showGallery(){
 const grid=$("previews");grid.replaceChildren()
 for(const w of library.spaces){
  const card=document.createElement("article"),pic=document.createElement("div")
  pic.className="preview "+w.wall
  applyWallpaper(pic,w)
  for(const x of w.items.filter(i=>!i.parent).slice(0,8)){
   const dot=document.createElement("i");dot.className=x.kind;dot.title=x.name;pic.append(dot)
  }
  const title=document.createElement("strong"),summary=document.createElement("small")
  title.textContent=(w===currentSpace?"● ":"")+w.name
  summary.textContent=w.items.length+" 项 · "+launchUrls(w).length+" 个启动网页"
  const buttons=document.createElement("div");buttons.className="row"
  buttons.append(makeButton("进入桌面",()=>visit(w)),makeButton("启动环境",()=>visit(w,true)),makeButton("复制",()=>copyDesk(w)))
  card.append(pic,title,summary,buttons);grid.append(card)
 }
 if(!$("gallery").open)$("gallery").showModal()
}
$("overview").onclick=showGallery
$("newSpace").onclick=()=>{$("gallery").close();configure(true)}
function placeIcon(tile,x){
 if(!x.pos||!tile.style)return
 tile.style.left="calc("+100*x.pos.x+"% - "+x.pos.x*108+"px)"
 tile.style.top=x.pos.y+"px"
 tile.className+=" positioned"
}
$("icons").ondragover=e=>e.preventDefault()
$("icons").ondrop=e=>{
 e.preventDefault()
 if(!dragItem)return
 const grid=$("icons"),rect=grid.getBoundingClientRect()
 dragItem.pos={x:Math.min(1,Math.max(0,(e.clientX-rect.left-54)/Math.max(1,rect.width-108))),
 y:Math.max(0,Math.round(e.clientY-rect.top-42))}
 dragItem=null;storeDesk();drawDesk()
}

$("align").onclick=()=>{
 for(const x of currentSpace.items)if(x.parent===folderId)delete x.pos
 storeDesk();drawDesk()
}
