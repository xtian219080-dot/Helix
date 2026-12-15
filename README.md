# Helix v0.15

> **人的数字延伸（Digital Extension）** — 减少从想法到行动之间的一切摩擦。

Helix 日常只有三种纯粹的形态：

```
双螺旋（待机感知） ──▶ 输入与对话（一体化玻璃面板） ──▶ 设置中心（双栏统一收纳）
```

---

## v0.15 核心进化（基于 v0.14.1 全面升级）

### 1. UI 全面重构 · Gate（.NET 8 原生核心 + Edge WebView2 Liquid Glass）
- **双螺旋与对话一体化**：待机时保持竖直旋转的双螺旋；唤醒后左下角保留交织的双螺旋锚点，**上侧薄荷青 Digital Strand** 随对话内容向上延展，**下侧淡紫 Human Strand** 始终承托输入区域，整个界面共享一块连续的深色磨砂玻璃材质。
- **微信式自适应聊天气泡**：用户消息靠右（低饱和度淡紫蓝玻璃气泡），Helix 回复靠左配双螺旋头像（深灰蓝玻璃气泡）；支持标题、列表、引用、表格、代码块一键复制、SSE 实时流式输出、断网保留部分回答、悬停复制/引用/重新生成。
- **告别传统弹窗与拼接感**：彻底移除常驻标题栏、旧版黑色矩形聊天框、白色系统滚动条和刺眼的系统提示弹窗。

### 2. 重定义首页三个按钮
| 入口 | 功能 |
|---|---|
| **双螺旋（左侧）** | 单击唤醒或收起（悬停显示收起符号），拖动自由定位 |
| **`＋` Everything is Input** | 统一多模态输入：文件、文件夹、图片（支持 Ctrl+V 粘贴）、**原生屏幕区域截图**、网页链接、引用已有资源、历史记忆、当前感知 |
| **`···` 设置中心** | 打开双栏 9 分类独立设置中心（常规 / 外观 / 智能 / 感知 / 记忆 / 资源 / 自动化 / 隐私 / 关于） |
| **`↑` 智能提交** | 零摩擦执行本地意图，或自然展开对话（`Enter` 发送，`Shift+Enter` 换行，`Esc` 收起保留草稿） |

### 3. 彻底移除「工作空间」+ 无损迁移 v0.14.1 数据
不再需要手动创建、维护或切换工作空间。旧版能力全部自然融入统一架构：
- **Link 全局资源库**：自动发现开始菜单、注册表与运行中的常用软件，自动过滤 `TextInputHost.exe` 等系统噪声，支持别名（如 `QQ` → `QQ.exe`）。
- **Strand 连续记忆**：所有对话与偏好统一沉淀，随时可检索与管理。
- **Nexus 统一身份与自动上下文**：不再依赖硬编码关键词，每轮对话在授权范围内自动结合唤醒前活动（Pulse）、可用资源（Link）与个人记忆（Strand），像数字延伸一样自然回答「你知道我在干什么吗」「我有哪些资源」「帮我规划医学导论学习」。
- **Reach 零摩擦直达 & 动态准备**：打开 QQ、微信、浏览器、已知网页及已登记文件**直接执行不再反复确认**；说「我想学习」「我想开发」「继续昨天的事情」即可一键准备关联资源。
- **自动兼容升级**：首次启动 Helix v0.15 会只读解析本机 `%LOCALAPPDATA%\HelixStrand.v09`、`HelixStrand.v09.ini` 及 Windows 凭据管理器中的 `Helix.Strand.ChatCompletions` / `Helix.Strand.AppPair.v13`，原文件保持不动，安全无损升级。

---

## 下载与使用（Windows 10 / 11 x64）

1. 前往本仓库右侧的 **[Releases](https://github.com/xtian219080-dot/Helix/releases)** 下载 **`Helix-v0.15-win-x64-zero-install.zip`**（**仅约 1 MB，免装 .NET 8**，直接复用 Windows 10/11 系统自带的 .NET Framework 4.8 与 Edge WebView2）。
2. 如电脑上正在运行旧版 `HelixStrand0141.exe`，请先从系统托盘退出旧版。
3. 解压压缩包，双击 **`Helix.exe`** 即可直接使用！

### 常用快捷键
- `Alt + Shift + H`：全局唤醒 / 收起 Helix
- `Alt + Shift + S`：将其他应用中选中的文本一键附入 Helix 输入栏
- `Alt + Shift + Q`：快速打开材料输入栏

---

## 项目结构

```text
├── src/
│   ├── Helix.Core/       # 跨平台核心引擎（Link / Strand / Nexus / Pulse / Reach / v0.14.1 迁移器）
│   └── Helix.Desktop/    # Windows 原生核心（WPF + WebView2 + Win32 DPAPI / 凭据库 / 感知 / 截图）
│       └── UI/           # Liquid Glass 玻璃前端（gate.html / settings.html / bubble.html）
├── tests/
│   └── Helix.Tests/      # 离线自动化验证套件（二进制迁移、意图路由、上下文注入、感知学习）
├── legacy/
│   └── v0.14.1/          # 归档的旧版 Helix Strand v0.14.1 C/Win32 源码
└── .github/workflows/
    └── build-release.yml # GitHub Actions 自动测试、打包 Windows x64 并发布 Release
```

## 本地构建与测试

```bash
# 运行离线自动化测试
dotnet run --project tests/Helix.Tests/Helix.Tests.csproj -c Release

# 在 Windows 上发布绿色便携版
dotnet publish src/Helix.Desktop/Helix.Desktop.csproj -c Release -r win-x64 --self-contained true -o dist/Helix-v0.15-win-x64
```
