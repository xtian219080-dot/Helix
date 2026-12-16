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
 box=p.locator('#promptInput')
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
 for width in [320,468]:
  assert run("""width=>{const root=document.createElement('section');root.style.cssText='position:absolute;left:0;top:0;width:'+width+'px';document.body.append(root);
   HelixBlocks.renderSurface(root,{title:'考前复习',blocks:['summary','checklist','resources','compare','choice','keypoints','status'].map(kind=>({kind,heading:'本节重点',body:'复习与自测',items:[{id:'1',text:'复述要点'}],resources:[{title:'课程资料'}],columns:[{title:'甲',points:['左']},{title:'乙',points:['右']}],options:[{label:'自己复述'}],points:['机制']}))},{});
   const pass=root.querySelectorAll('.hx-block').length===7 && root.scrollWidth<=width+1;root.remove();return pass}""",width)
 assert not errors,errors
 print('PASS')
