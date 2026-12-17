from playwright.sync_api import sync_playwright
from pathlib import Path
with sync_playwright() as w:
 b=w.chromium.launch(channel='msedge')
 p=b.new_page(viewport={'width':484,'height':620},device_scale_factor=2)
 errors=[]
 p.on('pageerror',lambda e:errors.append(str(e)))
 p.add_init_script('''window.sent=[];window.chrome.webview={postMessage:m=>sent.push(m),addEventListener:(k,f)=>window.receive=m=>f({data:m})};Object.defineProperty(navigator,'clipboard',{value:{readText:async()=>window.clip}})''')
 p.goto(Path('dist/UI/gate.html').resolve().as_uri())
 run=p.evaluate
 def state(**kw):run('payload=>receive({type:"state",payload})',kw)
 state(activeSessionId='a',sessions=[dict(id=i,title=i) for i in 'ab'],messages=[])
 run('receive({type:"stageReady",targetMode:"input"})')
 p.wait_for_timeout(700)
 print(errors)
 p.set_default_timeout(6000)
 assert not p.locator("#pinPulse").count()
 assert not p.locator("#btnSend").is_visible()
 assert run("""(()=>{const r=x=>document.querySelector(x).getBoundingClientRect(),mid=x=>r(x).y+r(x).height/2;return Math.abs(mid('#promptInput')-mid('#dnaAnchor'))<2 && r('#promptInput').height<34})()""")
 p.locator("#dnaAnchor").click(button="right")
 assert p.locator("#btnSettings").is_visible()
 p.locator("#dnaAnchor").click(button="right")
 plus=p.locator('#btnPlus')
 plus.hover()
 before=plus.bounding_box()
 plus.click()
 for i in range(12):
  p.wait_for_timeout(28)
  after=plus.bounding_box()
  assert after and abs(before['x']-after['x'])<1 and abs(before['y']-after['y'])<1,(before,after)
  assert run("()=>{let b=document.querySelector('#btnPlus'),r=b.getBoundingClientRect();return document.elementFromPoint(r.x+18,r.y+18)?.closest('button')===b}")
 plus.click()
 p.wait_for_timeout(500)
 box=p.locator('#promptInput')
 box.fill('我不要打开antigravity')
 p.locator('#btnChat').click()
 assert box.input_value()=='我不要打开antigravity' and p.locator('#btnChat').get_attribute('aria-expanded')=='true'
 actions=[dict(label=s,type="open_resource",target=str(i)) for i,s in enumerate(["QQ.exe · QQ.exe","QQ · QQ.lnk","管理资源"])]
 body="有多个匹配项。选择后会先确认，不会直接启动。"
 history=[dict(id="qq",role="assistant",content=body,surface=dict(category="action_receipt",blocks=[dict(kind="status",heading="请选择要使用的资源",body=body,actions=actions)]))]
 state(messages=history)
 p.wait_for_timeout(420)
 dimensions=run("""()=>[...document.querySelectorAll('[data-msg-id=qq] .bubble,[data-msg-id=qq] .hx-act-row button')].map(e=>[e.clientWidth,e.scrollWidth,e.clientHeight])""")
 print('QQ inline',dimensions)
 p.locator('[data-msg-id=qq] .bubble').screenshot(path='qq.png')
 assert len(dimensions)==4 and dimensions[0][0]>260 and all(a>=b and h<52 for a,b,h in dimensions[1:]),dimensions
 state(messages=[])
 p.locator('#btnChat').click()
 p.wait_for_timeout(400)
 actions[0]["label"]="QQ · 应用程序"
 actions[1]["label"]="QQ · 快捷方式"
 state(messages=[dict(id="q",role="user",content="打开qq")]+history)
 p.locator('#btnChat').click()
 p.wait_for_timeout(500)
 for width in [320,484,720,484]:
  p.set_viewport_size(dict(width=width,height=620))
  p.wait_for_timeout(180)
  layout=run("""()=>{let row=document.querySelector('[data-msg-id=qq]'),bubble=row.querySelector('.bubble');return [row.clientWidth,bubble.clientWidth,bubble.scrollWidth,...Array.from(row.querySelectorAll('.hx-act-row button'),b=>b.clientHeight)]}""")
  print('restored',width,layout)
  assert len(layout)==6 and layout[1]>=layout[0]-40 and layout[2]<=layout[1]+1 and max(layout[3:])<52,layout
 p.locator('[data-msg-id=qq] .bubble').screenshot(path='qq.png')
 state(messages=[])
 p.locator('#btnChat').click()
 assert box.input_value()=='我不要打开antigravity' and not run('sent.some(m=>m.action==="submitInput")')
 box.fill('/')
 p.locator('[data-guide="1"]').click()
 assert '短答题' in box.input_value()
 box.fill('甲')
 state(activeSessionId='b')
 assert box.input_value()==''
 box.fill('乙')
 state(activeSessionId='a',isStreaming=True)
 assert box.input_value()=='甲'
 box.press('Enter')
 assert not run('sent.some(m=>m.action==="stopStream")')
 state(isStreaming=False,pendingHandoffReturn=dict(id='h',resourceTitle='Gemini.exe',status='dispatched'))
 box.dispatch_event('keydown',dict(key='Enter',isComposing=True))
 assert box.input_value()=='甲'
 assert '.exe' not in p.locator('#handoffReturnBar').inner_text()
 run('window.clip="【来自 Helix 的上下文接力 → Gemini】"')
 p.locator('[data-hrb-clip]').click()
 inp=p.locator('#hrbManualInput')
 assert not inp.input_value()
 inp.fill('【来自 Helix 的上下文接力')
 inp.press('Enter')
 assert not run('sent.some(m=>m.action==="distillHandoff")')
 inp.fill('结论一\n结论二')
 state(isStreaming=False)
 assert inp.input_value()=='结论一\n结论二'
 inp.press('Enter')
 assert run('sent.at(-1).text')=='结论一\n结论二'
 box.press('Enter')
 assert run('sent.at(-1).text')=='甲'
 run("""receive({type:"chatFinished",id:"mock",fullText:"",autoFocusSurface:{title:"复习",sessionId:"a",blocks:[{kind:"checklist",items:[{id:"x",text:"复述"}]}]}})""")
 assert p.locator('#focusSurface .hx-check-item').count()==1
 run("""document.querySelector('[data-plus=synapse]').click()""")
 p.locator('#synText').fill('减少打断')
 p.wait_for_timeout(450)
 p.locator("#inlineDrawer").screenshot(path="synapse.png")
 p.locator("[data-shape=pill]").click()
 p.wait_for_timeout(320)
 assert p.locator(".moon-chip span").inner_text()=="减少打断"
 p.wait_for_timeout(450)
 edges=run("""()=>["#gatePanel","#inlineDrawer",".moon-chip"].map(s=>{let r=document.querySelector(s).getBoundingClientRect();return [r.top,r.bottom]})""")
 print("Capsule bounds",edges)
 assert edges[1][0]>=edges[0][0] and edges[1][1]<=edges[0][1],edges
 p.locator("#inlineDrawer").screenshot(path="capsule.png")
 p.locator(".moon-chip [data-shape=tiny]").click()
 p.locator(".moon-chip button").first.click()
 assert p.locator("#synText").input_value()=="减少打断"
 assert not p.locator("#promptInput").is_visible()
 p.locator('[data-syn=prepare]').click()
 assert run('sent.at(-1).op')=="quick" and not run('sent.some(x=>["run","fill","model"].includes(x.op))')
 run("""receive({type:"synapseReply",op:"quick",error:"测试保留草稿"})""")
 assert p.locator("#synText").input_value()=="减少打断"
 p.locator('[data-syn=add]').evaluate('b=>b.click()')
 assert run('sent.at(-1).text')=='减少打断'
 state(synapseTasks=[dict(id='s1',need='减少打断',source='主动记录',status='待接力',log=[],plan='集中提问',agent='',revision=1)])
 run("""receive({type:"synapseReply",id:"s1",op:"add"})""")
 p.locator('[data-syn=preview]').evaluate('b=>b.click()')
 assert '集中提问' in p.locator('#synPacket').input_value()
 assert not run('sent.some(x=>x.op==="sent")')
 p.locator('[data-syn=sent]').evaluate('b=>b.click()')
 assert run('sent.at(-1).op')=='sent'
 state(synapseTasks=[dict(id="s1",need="核对反馈",status="执行中",log=[],revision=2)])
 run("""document.querySelector('[data-plus=synapse]').click()""")
 assert p.locator(".orbit button").count()==1
 p.locator(".orbit button").evaluate("b=>b.click()")
 assert p.locator('[data-syn=abort]').count()==1
 run("""receive({type:"synapseReply",id:"s1",op:"run"})""")
 assert not run('sent.some(x=>x.op==="run")')
 state(hasApiKey=True,synapseTasks=[],activeFocusSurface=dict(id='f',title='复习',blocks=[dict(kind='checklist',items=[dict(id='a',text='复习')])]))
 run("""document.querySelector('[data-plus=synapse]').click()""")
 p.locator('#synText').fill('只拟方案，不执行')
 p.locator('[data-syn=extract]').evaluate("b=>b.click()")
 assert run("sent.at(-1).op")=="extract"
 run("""receive({type:'synapseReply',op:'extract',draft:'【明确】不要启动软件'})""")
 p.locator('[data-candidate]').evaluate('b=>b.click()')
 assert p.locator('#synText').input_value()=='【明确】不要启动软件'
 run("""document.querySelector('.syn-card [data-close-drawer]').click()""")
 assert run("""()=>{const h=document.querySelector('#focusSurface .hx-surface-head'), f=document.getElementById('focusSurface');
 if(!h)return false;
 const capture=f.setPointerCapture; f.setPointerCapture=()=>{};
 const drag=x=>{for(const [type,pos] of [['pointerdown',10],['pointermove',x],['pointerup',x]])h.dispatchEvent(new PointerEvent(type,{clientX:pos,clientY:10,pointerId:1,bubbles:true}))};
 const count=()=>sent.filter(m=>m.action==='showPulseCard'&&m.atPointer).length;
 drag(30);if(count())return false;drag(99);f.setPointerCapture=capture;
 return count()===1&&!f.classList.contains('tethered')}"""
 )
 for width in [320,468]:
  assert run("""width=>{const root=document.createElement('section');root.style.cssText='position:absolute;left:0;top:0;width:'+width+'px';document.body.append(root);
   HelixBlocks.renderSurface(root,{title:'考前复习',blocks:['summary','checklist','resources','compare','choice','keypoints','status'].map(kind=>({kind,heading:'本节重点',body:'复习与自测',items:[{id:'1',text:'复述要点'}],resources:[{title:'课程资料'}],columns:[{title:'甲',points:['左']},{title:'乙',points:['右']}],options:[{label:'自己复述'}],points:['机制']}))},{});
   const pass=root.querySelectorAll('.hx-block').length===7 && root.scrollWidth<=width+1;root.remove();return pass}""",width)
 p.evaluate("""()=>{document.body.innerHTML='<main id="sheet" style="width:940px;padding:36px;background:#101a2a;display:grid;grid-template-columns:1fr 1fr;gap:18px"></main>';const sheet=document.querySelector("#sheet");document.body.style="overflow:visible;width:940px;height:auto";document.documentElement.style="overflow:visible;height:auto";for(const b of [{kind:"summary",heading:"这一节先抓住一条主线",body:"先说清信号从哪里出发、在哪里交叉，最后到达哪里。再合上课本，试着复述一次。"},{kind:"checklist",heading:"今晚的复习",items:[{text:"浏览本节图谱",done:true},{text:"闭卷画出传导通路"},{text:"整理两道错题"}]},{kind:"resources",heading:"手边的资料",resources:[{title:"神经解剖 · 第三章.pdf",reason:"刚下载的课件"},{title:"NotebookLM",reason:"整理课程材料"}]},{kind:"compare",heading:"两种复习方式",columns:[{title:"看图",points:["找位置","标注结构"]},{title:"复述",points:["回忆路径","检查遗漏"]}]},{kind:"choice",heading:"接下来想怎么学？",options:[{id:"1",label:"先给我一点提示"},{id:"2",label:"让我自己试试"}]},{kind:"keypoints",heading:"复述时的三个问题",points:["从哪里开始？","中途经过哪些结构？","最终到达哪里？"]},{kind:"status",heading:"已请求打开 NotebookLM",body:"请在浏览器中确认页面加载结果。"}]){let el=document.createElement("div");sheet.append(el);HelixBlocks.renderSurface(el,{blocks:[b]},{})}}""")
 p.wait_for_timeout(550)
 p.locator("#sheet").screenshot(path="cards.png")
 p.goto(Path('dist/UI/settings.html').resolve().as_uri())
 run("""receive({type:'selectTab',tab:'resources'})""")
 assert p.locator('[data-relay=desktop]').count()==1
 p.locator('[data-relay=browser]').click()
 assert run("sent.some(m=>m.action==='relaySetup'&&m.op==='browser')")
 state(version="0.30.0-beta.4")
 assert p.locator('.version-pill').inner_text()=="v0.30.0-beta.4"
 state(savedAgents=[dict(id="a",path="Agent.exe",mode="desktop",active=False)])
 p.locator('[data-relay=activate]').click()
 assert run("sent.some(m=>m.op==='activate'&&m.id==='a')")
 assert not errors,errors
 print('PASS')
