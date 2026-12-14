// Local calendar days, independent of DST. No model call or network request.
const lines=[
 "愿你今天多问的一句为什么，成为明天多看懂的一处细节。",
 "当你愿意听完一个人的故事，医学就有了具体的面孔。",
 "今天读懂的一页书，或许有一天能让你把一句解释说得更清楚。",
 "那束让你决定学医的光，也可以照亮今天这一小步。",
 "能坦然说出「我还不确定」，也是一种专业的勇气。",
 "记住一个病名之后，给这个名字背后的人也留一点位置。",
 "愿你有追问到底的耐心，也有及时休息的从容。",
 "每一次认真核对，都是在练习如何让人放心。",
 "把一个复杂的道理讲给同学听，你也会听见自己还没想通的地方。",
 "愿你走得很远，仍记得第一次想成为医生的那个傍晚。",
 "今天只弄懂一个困扰你很久的问题，也值得高兴。",
 "一个人的担心，也值得你像读一张图谱那样细心地读。",
 "把昨天的错误讲明白，就是今天扎实的进步。",
 "愿你保有改变医疗的野心，也保有为一个人停下脚步的温柔。",
 "有些知识要重逢很多次，才会在需要时自然地想起。",
 "一次诚恳的请教，能让两个人看见同一个盲点。",
 "愿你在繁忙里，也给那个热爱医学的自己留一点时间。",
 "学会把陌生的术语换成熟悉的话，也是一门值得练习的医术。",
 "今天仔细听到的一个细节，或许会改变你明天提出的问题。",
 "允许自己慢慢学会那些曾让你觉得遥不可及的事。",
 "愿你每次翻开教材，都还带着一点对生命的好奇。"
]
function dailyLine(date){
 const day=Date.UTC(date.getFullYear(),date.getMonth(),date.getDate())/86400000
 return lines[((day%lines.length)+lines.length)%lines.length]
}
function refreshDaily(){
 $("daily").textContent=dailyLine(new Date())
}
function openDaily(){
 refreshDaily()
 $("topbar").hidden=$("layout").hidden=true
 $("daily").hidden=false
 $("daily").focus()
}
$("daily").onclick=()=>{
 $("daily").hidden=true
 $("topbar").hidden=$("layout").hidden=false
 $("spaces").focus()
}
$("returnHome").onclick=openDaily
if(typeof window!=="undefined"){
 window.addEventListener("focus",refreshDaily)
 window.setInterval(refreshDaily,30000)
}
