const html=require('fs').readFileSync('Helix.html','utf8')
const code=html.split('<script type=module>')[1].split('</script>')[0]
const mocks=`
const crypto=require("node:crypto")
const prompt=()=>"复制课桌"
const assert=require('assert'),elements={},localStorage={}
function element(){return {removeAttribute(){},prepend(b){this.children.unshift(b)},focus(){},children:[],value:'',append(b){this.children.push(b)},replaceChildren(...args){this.children=args},close(){this.open=false},showModal(){this.open=true}}}
const document={getElementById:id=>elements[id]??=element(),createElement:element},confirm=()=>true
document.createTextNode=x=>x
localStorage.getItem=k=>localStorage[k]
localStorage.setItem=(k,v)=>localStorage[k]=v
const factory=element
document.createElement=()=>Object.assign(factory(),{dataset:{},setAttribute(){}})
for(const id of ids)elements[id]=document.createElement()
document.getElementById=id=>elements[id]
localStorage["hx.events"]="old";localStorage.helix2="old"
`
const checks=`
assert.equal($("daily").hidden===true,false)
const tick={habit:{name:"Study",steps:[{minutes:5,who:"我"}]},index:0,since:10000}
assert.equal(remaining(tick,70000),"04:00")
assert.equal(remaining({...tick,paused:true,elapsed:90000},999999),"03:30")
assert.equal(remaining(tick,999999),"00:00")
assert.equal(habitLabel({...tick,index:1}),"")

assert($("layout").hidden && $("topbar").hidden && !$("daily").hidden)
assert.equal(dailyLine(new Date(2026,11,31,1)),dailyLine(new Date(2026,11,31,23)))
assert.notEqual(dailyLine(new Date(2026,11,31,23)),dailyLine(new Date(2027,0,1)))
$("daily").onclick()
assert($("daily").hidden && !$("layout").hidden)
$("returnHome").onclick()
assert(!$("daily").hidden)
$("daily").onclick()
$("welcome").checked=false;$("welcome").onchange();assert.strictEqual(load("hx.welcome",true),false)

$("deskList").onclick();assert($("gallery").open);$("gallery").close()
$("resources").onclick();assert($("resourceMenu").open);$("resourceMenu").close()
$("quick").onclick();assert($("launcher").open);$("launcher").close()
let fetch
;(async()=>{
 fetch=async()=>({status:401,ok:false})
 $("base").value="https://example.org/v1";$("model").value="test"
 await assert.rejects(core.ask("test"),/认证/)
 assert.throws(()=>webUrl("javascript:alert(1)"))
 assert.equal(webUrl("https://example.org"),"https://example.org/")
 const a=makeSpace("a","解剖"),b=makeSpace("b","组胚")
 library.spaces.push(a,b)
 enterSpace("a")
 $("message").value="a only";$("message").oninput()
 let complete
 fetch=()=>new Promise(resolve=>complete=resolve)
 const response=$("send").onclick()
 enterSpace("b")

 assert.equal($("message").value,"")
 complete({ok:true,json:async()=>({choices:[{message:{content:"reply a"}}]})})
 await response
 assert.equal(b.chat.length,0)
 assert.equal(a.chat[1].text,"reply a")
 enterSpace("a")
 const folder={id:"folder",kind:"folder",parent:""}
 dragItem={id:"note",kind:"note",parent:""}
 a.items.push(folder,dragItem)
 dropOn(folder)
 assert.equal(a.items[1].parent,"folder")
 dragItem=a.items[1];dropOn(null)
 assert.equal(a.items[1].parent,"")
 console.log("PASS · isolated workspace data, delayed chat, folder moves")
 assert.throws(()=>parseOutline("AI | -3 | 不合法"))
 assert.throws(()=>parseOutline("AI | 0 | 无时长"))
 assert.equal(parseOutline("协作｜10｜核对").length,1)
 const st=studioState()
 st.tools.push({id:"one",name:"资源甲",url:"https://example.org/private",use:"复述"},{id:"two",name:"资源乙"})
 st.goal="复习";st.selected=["one"]
 const request=planPrompt("advice")
 assert(request.includes("资源甲")&&!request.includes("资源乙")&&!request.includes("private"))
 showStudio("res")
 assert.equal($("toolRows").children.length,2)
 $("toPlan").onclick()
 $("example").onclick()
 assert.equal(parseOutline(st.draft).reduce((n,x)=>n+x.minutes,0),30)
 fetch=async()=>({ok:true,json:async()=>({choices:[{message:{content:"无效的模型输出"}}]})})
 const safe=st.draft
 await $("propose").onclick()
 assert.equal(st.draft,safe)
 fetch=()=>new Promise(resolve=>complete=resolve)
 const late=$("propose").onclick()
 st.draft="我 | 1 | 自己修改"
 complete({ok:true,json:async()=>({choices:[{message:{content:"AI | 1 | 回答"}}]})})
 await late
 assert.equal(st.draft,"我 | 1 | 自己修改")
 st.draft=safe
 $("saveRoutine").onclick()
 assert.equal(st.habits.length,1)
 begin(st.habits[0])
 $("reflection").value="问题";$("reflection").oninput()
 $("pauseRun").onclick();advance(false)
 assert.equal(st.run.index,0)
 const stored=load("hx.spaces",null).spaces.find(w=>w.id==="a")
 assert(stored.studio.run.paused)
 $("studio").close()
 enterSpace("b")
 assert.equal(studioState().habits.length,0)
 enterSpace("a")
 showStudio("run")
 assert.equal($("reflection").value,"问题")
 $("pauseRun").onclick();advance(false)
 assert(stepPrompt(st.run).includes("问题"))
 const assist=$("coach").onclick()
 advance(true)
 complete({ok:true,json:async()=>({choices:[{message:{content:"晚到的反馈"}}]})})
 await assist
 assert.equal(st.run.reply,"")
 for(let i=0;i<3;i++)advance(false)
 assert.equal(st.run.log.length,5)
 assert.equal(st.run.log.filter(l=>l.skipped).length,1)
 assert($("finishStep").hidden)
 console.log("PASS · resource selection, stale response guards, plan validation, 30 min routine, resume and completion")
 const originalSpace=currentSpace
 const draftBefore=currentSpace.draft
 document.documentElement={requestFullscreen:async()=>{document.fullscreenElement=true}}
 document.exitFullscreen=async()=>{document.fullscreenElement=null}
 await $("fullscreen").onclick()
 assert.equal($("fullscreen").textContent,"退出全屏")
 await $("fullscreen").onclick()
 assert.equal($("fullscreen").textContent,"全屏")
 assert.equal(currentSpace,originalSpace)
 assert.equal(currentSpace.draft,draftBefore)
 const web={id:"deskURL",kind:"link",name:"Study",url:"https://example.org/private",parent:""}
 currentSpace.items.push(web,{...web,id:"copyURL"})
 currentSpace.launch=["deskURL","copyURL"]
 assert.equal(launchUrls(currentSpace).length,1)
 let opened=0
 const openBefore=openLink
 openLink=()=>opened++
 showGallery();visit(currentSpace)
 assert.equal(opened,0)
 visit(currentSpace,true)
 assert.equal(opened,1)
 openLink=openBefore
 copyDesk(currentSpace)
 const cloned=library.spaces.at(-1)
 assert.equal(cloned.name,"复制课桌")
 assert.equal(cloned.chat.length,0)
 assert(!cloned.items.some(x=>x.kind==="note"))
 assert.equal(cloned.studio.habits.length,0)
 cloned.items[0].name="独立修改"
 assert.notEqual(cloned.items[0].name,currentSpace.items[0].name)
 console.log("PASS · fullscreen state, launch vs enter, deduplication and copy isolation")
 assert.equal(localStorage["hx.events"],"old")
 assert.equal(localStorage.helix2,"old")
 assert.equal(launchLabel(currentSpace),"打开 1 个网页")
 assert.equal(launchLabel(b),"设置启动网页")
 assert.equal(resourceMatches("Study").length,2)
 console.log("PASS · launch labels, resource search, retained legacy data")
})()
`
const ids=[...html.matchAll(/\sid=([a-zA-Z]+)/g)].map(m=>m[1])
require('assert').equal(ids.length,new Set(ids).size)
new Function("require","ids",mocks+code+"\n"+checks)(require,ids)
