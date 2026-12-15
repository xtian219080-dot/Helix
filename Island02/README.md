# Helix Island 0.2 · Windows x64

退出旧岛。解压整个目录，在 Windows 10/11（.NET Framework 4.8）上双击 Start.cmd，用本机 C# 编译器构建并运行。以后双击 HelixIsland02.exe 即可。未签名。

单击胶囊，再点「问 Helix」。Alt + Shift + H 直接呼出或收起聊天。右键胶囊或托盘可打开 AI 连接设置。右键快捷位可设置本地应用。沿用旧版的 %LOCALAPPDATA%\\HelixIsland.ini。

- 无 API 时可以复制问题并打开 ChatGPT 或 Gemini，再按 Ctrl + V 粘贴。系统剪贴板会被覆盖，请勿输入患者身份信息。
- 内置对话需要可信的 HTTPS Chat Completions 完整端点、模型 ID 和独立 API 密钥。密钥只在内存中，接口与模型存入配置。Ctrl + Enter 发送，Enter 换行。请求可能产生 API 费用。
- 每个场景独立保留草稿和最近四轮问答，发送时包含前三轮问答及新问题。退出丢弃对话。不会读取其他窗口或上传本地文件。切换接口或密钥会清空历史。
- 只支持主屏幕。聊天窗口保持置顶，点击 × 收起，右键托盘退出。初次构建会先运行离线测试，不调用模型。
