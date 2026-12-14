
const $=id=>document.getElementById(id)
const core={
 async ask(prompt){
 const base=$("base").value.trim().replace(/\/+$/,""),model=$("model").value.trim(),key=$("key").value.trim()
 if(!base||!model)throw Error("请在连接设置填写 Base URL 和模型，或使用网页模式。")
 const url=new URL(base+"/chat/completions")
 if(url.protocol!=="https:"&&!(url.protocol==="http:"&&["localhost","127.0.0.1"].includes(url.hostname)))throw Error("远程地址必须使用 HTTPS。")
 if(!confirm("将把本次请求及相关上下文发往 "+url.origin+"，可能计费。确认服务可信？"))throw Error("已取消。")
 const r=await fetch(url,{method:"POST",redirect:"error",signal:AbortSignal.timeout(90000),headers:{"Content-Type":"application/json",...(key?{Authorization:"Bearer "+key}:{})},body:JSON.stringify({model,messages:[{role:"user",content:prompt}],stream:false})})
 if(r.status===401)throw Error("模型接口拒绝认证。请核对服务地址与 API Key。草稿已保留。")
 if(!r.ok)throw Error("HTTP "+r.status+"，请检查地址、密钥、额度和模型。")
 const payload=await r.json().catch(()=>null)
 const content=payload?.choices?.[0]?.message?.content
 if(typeof content!=="string"||!content.trim())throw Error("服务未返回有效的 Chat Completions 文本。请检查模型兼容性。")
 return content
 }}
$("notice").textContent="填写包含版本路径的服务根地址，自动追加 /chat/completions。仅限可信且允许浏览器跨域的服务。密钥不会写入学习记录。"
$("settings").onclick=()=>$("panel").showModal()
$("forget").onclick=()=>$("key").value=""
$("base").oninput=$("forget").onclick
function load(name,fallback){
 try{return JSON.parse(localStorage.getItem(name))??fallback}catch{return fallback}
}
function persist(name,obj){
 try{localStorage.setItem(name,JSON.stringify(obj));return true}
 catch{alert("本地存储不可用，请检查浏览器设置。");return false}
}
