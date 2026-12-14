const html=require('fs').readFileSync('Helix.html','utf8')
const code=html.split('<script type=module>')[1].split('</script>')[0]
const mocks=`
const assert=require('assert'),elements={},localStorage={}
function element(){return {focus(){},children:[],value:'',append(b){this.children.push(b)},replaceChildren(...args){this.children=args},close(){this.open=false},showModal(){this.open=true}}}
const document={getElementById:id=>elements[id]??=element(),createElement:element},confirm=()=>true
document.createTextNode=x=>x
localStorage.getItem=k=>localStorage[k]
localStorage.setItem=(k,v)=>localStorage[k]=v
const factory=element
document.createElement=()=>Object.assign(factory(),{dataset:{},setAttribute(){}})
for(const id of ids)elements[id]=document.createElement()
document.getElementById=id=>elements[id]
elements.filter.value="全部"
`
const checks=`
assert($("layout").hidden && $("topbar").hidden && !$("daily").hidden)
assert.equal(dailyLine(new Date(2026,11,31,1)),dailyLine(new Date(2026,11,31,23)))
assert.notEqual(dailyLine(new Date(2026,11,31,23)),dailyLine(new Date(2027,0,1)))
$("daily").onclick()
assert($("daily").hidden && !$("layout").hidden)
$("returnHome").onclick()
assert(!$("daily").hidden)
$("daily").onclick()
$("welcome").checked=false;$("welcome").onchange();assert.strictEqual(load("hx.welcome",true),false)

assert.equal($("shortcuts").children.length,2)
$("customize").onclick()
$("shortcuts").children[0].onclick()
$("customize").onclick()
assert.deepEqual(load("hx.plugins",{}).pins,["plan"])
assert.equal($("shortcuts").children.length,1)
assert.equal(matchingPlugins(" CHIRON ")[0].id,"teach")
assert.equal(matchingPlugins("日历")[0].id,"plan")
assert.equal(matchingPlugins("no-match").length,0)
$("findPlugin").value="教师";$("findPlugin").oninput()
$("findPlugin").onkeydown({key:"Enter",isComposing:true})
assert(!$("workspace").hidden)
$("findPlugin").onkeydown({key:"Enter"})
assert(!$("classroom").hidden)
$("home").onclick()
for(const key of ["searchBar","favBar"]){$(key).checked=false;$(key).onchange()}
assert($("launcher").hidden)
for(const key of ["searchBar","favBar"]){$(key).checked=true;$(key).onchange()}
assert(!$("launcher").hidden)

assert(!$("workspace").hidden);assert.equal($("cards").children.length,0)
$("resume").checked=true;$("resume").onchange();assert.equal($("cards").children.length,1)
$("cards").children[0].onclick();assert(!$("classroom").hidden)
$("ch").checked=false;$("ch").onchange()
assert.equal(dates(new Date(2024,1,1))[0],"2024-01-29")
assert(dates(new Date(2024,1,1)).includes("2024-02-29"))
assert(dates(new Date(2026,11,1)).includes("2027-01-01"))
$("schedule").onclick()
assert($("editor").open&&$("task").value.includes("肺动脉"))
$("date").value="2099-12-01";$("form").onsubmit({preventDefault(){}})
assert.equal(events.length,1)
$("ch").checked=true;$("ch").onchange();$("upcoming").checked=true;$("upcoming").onchange()
assert.equal($("cards").children.length,2);$("cards").children[1].onclick();assert(!$("calendar").hidden)
$("ch").checked=false;$("ch").onchange()
assert.equal(forMonth(events,"2099-12","考试").length,0)
edit(events[0].date,events[0]);$("task").value="test";$("form").onsubmit({preventDefault(){}})
assert.equal(events[0].title,"test")
dragging=events[0];$("grid").children[8+(first.getDay()+6)%7].ondrop({preventDefault(){}})
assert.equal(events[0].date,"2099-12-02")
edit(events[0].date,events[0]);$("remove").onclick()
assert.equal(load("hx.events",null).length,0)
$("cp").checked=false;$("cp").onchange();assert($("calendar").hidden);assert.equal(matchingPlugins("日历").length,0)
$("topic").value="循环";$("doubt").value="血氧疑惑";assert(promptFor().includes("血氧疑惑"));accept(JSON.stringify(sample),'测试')
for(let n of [1,0,2]){$("answers").children[n].onclick();$("next").onclick()}
assert(!$("review").hidden);assert.throws(grading)
$("results").scrollIntoView=()=>{}
$("answer").value='测试回答';$("answer").oninput();s=JSON.parse(localStorage.helix2);render();assert(grading().includes('测试回答'))
let fetch=async()=>({ok:true,json:async()=>({choices:[{message:{content:JSON.stringify(fields)}}]})})
$("base").value="https://example.org/v1";$("model").value="test"
$("grade").onclick().then(()=>{
assert(!($("results").hidden));$("retry").onclick();assert(s.rounds.length===1);assert(!s.draft);assert(!$("history").hidden)
$("answer").value='更好的回答';$("answer").oninput();assert(grading().includes('测试回答'));receive(JSON.stringify(fields));assert.equal(s.rounds.length,2)
}).then(async()=>{
 const before=JSON.stringify(s)
 assert.throws(()=>accept("not json","测试"))
 assert.throws(()=>receive("{}"))
 fetch=async()=>({status:401,ok:false})
 await $("grade").onclick()
 assert($("reviewError").textContent.includes("认证"))
 assert.equal(JSON.stringify(s),before)
 fetch=async()=>({ok:true,json:async()=>({choices:[]})})
 await assert.rejects(core.ask("test"),/兼容性/)
 $("ct").checked=false;$("ct").onchange()
 assert(!$("blank").hidden)
 $("ct").checked=true;$("ct").onchange()
 assert(!$("classroom").hidden)
 assert.equal(JSON.stringify(s),before)
 assert.throws(()=>webUrl("javascript:alert(1)"))
 assert.equal(webUrl("https://example.org"),"https://example.org/")
 const a=makeSpace("a","解剖"),b=makeSpace("b","组胚")
 library.spaces.push(a,b)
 enterSpace("a")
 assert.equal(s.draft,"")
 assert.equal(prefs.plan,true)
 edit("2026-12-24",null,"测试 A");$("form").onsubmit({preventDefault(){}})
 assert.equal(events[0].space,"a")
 $("message").value="a only";$("message").oninput()
 let complete
 fetch=()=>new Promise(resolve=>complete=resolve)
 const response=$("send").onclick()
 enterSpace("b")
 assert.equal(events.length,0)
 assert.equal($("message").value,"")
 complete({ok:true,json:async()=>({choices:[{message:{content:"reply a"}}]})})
 await response
 assert.equal(b.chat.length,0)
 assert.equal(a.chat[1].text,"reply a")
 edit("2026-12-25",null,"测试 B");$("form").onsubmit({preventDefault(){}})
 enterSpace("all")
 assert.equal(events.length,2)
 assert.equal(s.rounds.length,2)
 enterSpace("a")
 assert.equal(events.length,1)
 const folder={id:"folder",kind:"folder",parent:""}
 dragItem={id:"note",kind:"note",parent:""}
 a.items.push(folder,dragItem)
 dropOn(folder)
 assert.equal(a.items[1].parent,"folder")
 dragItem=a.items[1];dropOn(null)
 assert.equal(a.items[1].parent,"")
 console.log("PASS · isolated workspace data, delayed chat, calendar merge, folder moves")
 console.log("PASS · calendar, plugin toggles, lessons, feedback, API error recovery")
})
`
const ids=[...html.matchAll(/\sid=([a-zA-Z]+)/g)].map(m=>m[1])
require('assert').equal(ids.length,new Set(ids).size)
new Function("require","ids",mocks+code+"\n"+checks)(require,ids)
