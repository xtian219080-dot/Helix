# Helix
- 面向医学生的中文学习工作台，保持轻量和本地优先。迭代聚焦 Chiron 教学与 Chronos 月历。
- template.html 与 style.css 管界面，core.js 管连接，spaces.js 管平级空间、桌面、助手和数据范围，app.js 管内置插件切换，chiron.js 与 chronos.js 分别管理业务。build.mjs 按顺序合并为同一模块，禁止重复顶层变量名。
- 不要直接修改生成的 Helix.html。提交前 npm test，检查生成文件差异。
- 不要读取真实密钥、上传用户数据或调用付费模型。测试用模拟响应。保持纯文本渲染模型输出。
- 不新增第三方插件、课表、通知抓取或会员自动登录，除非用户要求。保留无 API 的离线体验。
