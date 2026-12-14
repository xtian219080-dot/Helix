import fs from 'node:fs'
const read=f=>fs.readFileSync(f,'utf8')
const js=['core','spaces','chiron','chronos','home','daily','studio','desktops','app'].map(x=>read(x+'.js')).join('\n')
fs.writeFileSync('Helix.html',read('template.html').replace('/*CSS*/',()=>read('style.css')).replace('/*JS*/',()=>js))
