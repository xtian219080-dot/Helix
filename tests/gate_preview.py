from playwright.sync_api import sync_playwright
from pathlib import Path
with sync_playwright() as w:
 b=w.chromium.launch(channel='msedge')
 p=b.new_page(viewport={'width':640,'height':720})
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
 p.locator("#pinPulse").click()
 assert run('sent.some(m=>m.action==="showPulseCard")')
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
 assert not errors,errors
 print('PASS')
