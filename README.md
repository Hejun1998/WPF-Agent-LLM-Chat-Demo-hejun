# WPF-Agent-LLM-Chat-Demo-hejun

<div align="center">

🤖 **AI Copilot** - 基于 WPF 的智能对话桌面应用

[![.NET](https://img.shields.io/badge/.NET-8.0-blue.svg)](https://dotnet.microsoft.com/)
[![WPF](https://img.shields.io/badge/UI-WPF-purple.svg)](https://docs.microsoft.com/dotnet/desktop/wpf/)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

一款功能丰富的 Windows 桌面 AI 对话助手，支持多平台 AI 模型和智能体集成

</div>

---

## 📖 项目简介

**WPF-Agent-LLM-Chat-Demo-hejun** 是一个基于 .NET 8.0 和 WPF 技术构建的桌面 AI 对话应用程序。它提供了现代化的用户界面和流畅的交互体验，支持多种 AI 服务提供商和智能体平台，帮助用户高效地进行 AI 对话、文档处理和代码预览。

### ✨ 核心亮点

- 🎯 **双模式支持**：同时支持 AI 模型直连和智能体平台
- 🌊 **流式响应**：实时显示 AI 回复，无需等待完整响应
- 📁 **文件上传**：支持文档上传和智能解析（腾讯云 COS）
- 👁️ **代码预览**：内置 HTML/SVG 实时预览功能
- 💬 **会话管理**：多会话切换、导出、重命名
- 🎨 **美观界面**：类 Kimi 风格的现代化 UI 设计

---

## 🚀 功能特性

### 1. AI 对话核心功能

#### 支持的 AI 模型（20+ 厂商）

- 🔹 **Kimi** (月之暗面)
- 🔹 **DeepSeek** (深度求索)
- 🔹 **通义千问** (阿里云)
- 🔹 **智谱清言** (清华智谱)
- 🔹 **百川智能**
- 🔹 **MiniMax**
- 🔹 **阶跃星辰**
- 🔹 **零一万物**
- 🔹 **OpenAI**
- 🔹 **Anthropic Claude**
- 🔹 **Azure OpenAI**
- 🔹 **Google Gemini**
- 🔹 **Meta Llama**
- 🔹 **Cohere**
- 🔹 **Mistral**
- 🔹 **Perplexity**
- 以及更多自定义模型...

#### 智能体平台

- ✅ **腾讯云 LKE** 智能体平台
- 支持多平台配置和切换
- 自定义平台端点配置

### 2. 会话管理

- ➕ 创建新会话
- 📝 会话重命名
- 🗑️ 删除会话
- 📤 导出对话记录（Markdown 格式）
- 💾 自动保存会话历史
- 🔄 快速会话切换

### 3. 文件处理

- 📎 文件上传功能
- ☁️ 腾讯云 COS 云存储集成
- 📄 文档智能解析
- 📊 实时上传进度显示
- 🗂️ 支持多种文档格式

### 4. 代码与内容预览

- 👁️ HTML 网页实时预览
- 🎨 SVG 矢量图形预览
- 💻 代码块语法高亮
- 📋 Markdown 渲染
- 🔍 可预览内容自动检测

### 5. 用户体验优化

- 🌊 流式响应显示
- ⏹️ 支持中途停止生成
- 🎯 侧边栏折叠/展开
- 🌐 一键打开浏览器
- ⚙️ 可视化配置管理
- 📱 响应式布局设计

---

## 🛠️ 技术架构

### 技术栈

| 类别                    | 技术                  | 版本           |
| ----------------------- | --------------------- | -------------- |
| **框架**          | .NET                  | 8.0            |
| **UI 框架**       | WPF                   | -              |
| **Markdown 渲染** | Markdig + Markdig.Wpf | 0.22.0 / 0.5.0 |
| **代码编辑器**    | AvalonEdit            | 6.3.1          |
| **Web 视图**      | WebView2              | 1.0.3719.77    |
| **JSON 处理**     | System.Text.Json      | 8.0.0          |
| **HTTP 客户端**   | HttpClient            | -              |
| **云存储**        | Tencent COS SDK       | 5.4.51         |
| **云服务**        | Tencent Cloud LKE SDK | 3.0.1375       |

### 项目结构

```
WPF-Agent-LLM-Chat-Demo-hejun/
├── EmbeddedGPT.Core/              # 核心业务层
│   ├── Cadence/                   # Cadence Socket 客户端
│   │   ├── CadenceClient.cs
│   │   └── ICadenceClient.cs
│   ├── Chat/                      # 聊天核心模块
│   │   ├── Helpers/               # UI 辅助工具
│   │   ├── Models/                # 数据模型
│   │   ├── Services/              # 会话管理服务
│   │   ├── UI/                    # 消息渲染器
│   │   ├── UnifiedChatService.cs  # 统一聊天服务
│   │   ├── ChatClient.cs          # 智能体客户端
│   │   ├── ModelClient.cs         # 模型客户端
│   │   └── ChatController.cs      # 聊天控制器
│   ├── Configuration/             # 配置管理
│   │   ├── AgentConfigService.cs  # 智能体配置
│   │   └── PlatformSelectionService.cs
│   ├── FileUpload/                # 文件上传服务
│   │   └── FileUploadService.cs
│   └── Preview/                   # 预览服务
│       └── PreviewService.cs
├── Windows/                       # UI 表现层
│   ├── ChatDemo/                  # 主窗口
│   │   ├── ChatDemoWindow.xaml
│   │   └── ChatDemoWindow.xaml.cs
│   └── Common/                    # 通用对话框
│       ├── AgentConfigWindow.xaml
│       ├── ModelEditDialog.xaml
│       └── ...
├── App.xaml                       # 应用入口
└── EmbeddedGPT.sln                # 解决方案文件
```

### 架构设计模式

- **分层架构**：表现层 (WPF) + 业务逻辑层 (Core)
- **依赖注入**：接口化服务设计
- **观察者模式**：事件驱动的消息传递
- **策略模式**：智能体/模型双路由策略
- **单例模式**：配置服务全局管理

---

## 📦 安装与运行

### 前置要求

- ✅ Windows 10/11 操作系统
- ✅ [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) 或更高版本
- ✅ [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)

### 快速开始

#### 方法一：从源码编译

```bash
# 1. 克隆仓库
git clone https://github.com/Hejun1998/WPF-Agent-LLM-Chat-Demo-hejun.git

# 2. 进入项目目录
cd WPF-Agent-LLM-Chat-Demo-hejun

# 3. 还原依赖
dotnet restore

# 4. 编译项目
dotnet build

# 5. 运行应用
dotnet run --project EmbeddedGPT.csproj
```

#### 方法二：使用 Visual Studio

1. 使用 Visual Studio 2022 打开 `EmbeddedGPT.sln`
2. 等待 NuGet 包还原完成
3. 按 `F5` 或点击"启动"按钮运行

### 发布应用

```bash
# 发布为独立应用
dotnet publish -c Release -r win-x64 --self-contained true

# 发布为依赖框架应用
dotnet publish -c Release -r win-x64 --self-contained false
```

---

## ⚙️ 配置说明

### 首次运行配置

应用首次运行时会自动创建配置文件：

- `agents.json` - 智能体和平台配置
- `models.json` - AI 模型配置

### 配置智能体平台

1. 点击左侧边栏的"🌐 平台/模型厂商"图标
2. 选择或添加平台（如腾讯云 LKE）
3. 配置平台端点和认证信息
4. 添加智能体并设置 AppKey

### 配置 AI 模型

1. 点击"⚙️ 配置管理"按钮
2. 选择模型厂商（如 Kimi、DeepSeek 等）
3. 输入 API Key
4. 选择要使用的模型

### 配置文件示例

**agents.json**

```json
{
  "Platforms": [
    {
      "PlatformName": "腾讯云LKE",
      "BaseEndpoint": "https://wss.lke.cloud.tencent.com",
      "Endpoints": {
        "ChatEndpoint": "/v1/qbot/chat/sse",
        "DocParseEndpoint": "/v1/qbot/chat/docParse"
      },
      "Agents": [
        {
          "AgentName": "默认智能体",
          "AppKey": "your-app-key-here",
          "Description": "腾讯云LKE默认智能体应用"
        }
      ]
    }
  ],
  "CurrentPlatform": "腾讯云LKE",
  "CurrentAgent": "默认智能体"
}
```

**models.json**

```json
{
  "Providers": [
    {
      "ProviderName": "KIMI",
      "IsCustom": false,
      "ApiKey": "your-api-key-here",
      "IsConfigured": true,
      "Models": []
    }
  ],
  "CurrentProvider": "KIMI",
  "CurrentModel": "moonshot-v1-8k"
}
```

---

## 🎯 使用指南

### 基本对话流程

1. **选择服务模式**

   - 通过左侧边栏选择智能体或 AI 模型
2. **开始对话**

   - 在底部输入框输入问题
   - 按 `Enter` 或点击"发送"按钮
3. **查看回复**

   - AI 回复以流式方式实时显示
   - 支持 Markdown 格式渲染
4. **管理会话**

   - 点击"➕ 新会话"创建新对话
   - 右键会话可重命名或删除
   - 支持导出为 Markdown 文件

### 文件上传功能

1. 点击输入框左侧的"📎"按钮
2. 选择要上传的文件
3. 等待上传和解析完成
4. 在对话中引用已上传的文档

### 代码预览功能

1. AI 回复中包含 HTML 或 SVG 代码时
2. 点击右下角的"👁️ 预览"按钮
3. 在弹出的窗口中查看实时预览
4. 支持保存代码到本地

### 快捷操作

- `Ctrl + Enter` - 发送消息
- `Esc` - 停止当前生成
- 双击会话 - 切换会话
- 右键会话 - 打开上下文菜单

---

## 📸 界面展示

> 💡 **提示**：请将应用截图放入 `screenshots/` 文件夹，然后取消下面图片注释即可显示

### 主界面
<!-- ![主界面](screenshots/main-interface.png) -->
<img src="screenshots/main-interface.png" alt="主界面" width="800"/>

### 会话管理
<!-- ![会话管理](screenshots/session-management.png) -->
<img src="screenshots/session-management.png" alt="会话管理" width="800"/>

### 代码预览
<!-- ![代码预览](screenshots/code-preview.png) -->
<img src="screenshots/code-preview.png" alt="代码预览" width="800"/>

### 配置管理
<!-- ![配置管理](screenshots/configuration.png) -->
<img src="screenshots/configuration.png" alt="配置管理" width="800"/>

---

## 🔧 开发指南

### 添加新的 AI 模型厂商

1. 在 `PredefinedProviders` 类中添加厂商常量
2. 在 `UnifiedChatService.GetModelApiUrl()` 中添加 URL 映射
3. （可选）在配置界面添加厂商选项

### 自定义消息渲染

修改 `MessageBubbleRenderer.cs` 来自定义消息气泡样式：

```csharp
public Border CreateUserBubble(string content, DateTime timestamp, double maxWidth)
{
    // 自定义用户消息气泡
}
```

### 扩展文件上传功能

实现 `IFileUploadService` 接口来支持其他云存储服务。

---

## 🤝 贡献指南

欢迎贡献代码、报告问题或提出建议！

### 贡献步骤

1. Fork 本仓库
2. 创建特性分支 (`git checkout -b feature/AmazingFeature`)
3. 提交更改 (`git commit -m 'Add some AmazingFeature'`)
4. 推送到分支 (`git push origin feature/AmazingFeature`)
5. 开启 Pull Request

### 代码规范

- 遵循 C# 编码规范
- 添加适当的注释
- 保持代码简洁清晰
- 测试新功能

---

## 📝 许可证

本项目采用 MIT 许可证 - 详见 [LICENSE](LICENSE) 文件

---

## 🙏 致谢

- [.NET Team](https://dotnet.microsoft.com/) - 优秀的跨平台框架
- [Markdig](https://github.com/xoofx/markdig) - 强大的 Markdown 解析器
- [AvalonEdit](https://github.com/icsharpcode/AvalonEdit) - WPF 文本编辑器
- [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) - 现代 Web 渲染引擎
- [腾讯云](https://cloud.tencent.com/) - 提供 LKE 和 COS 服务

---

## 📧 联系方式

- **作者**: HeJun
- **GitHub**: https://github.com/Hejun1998

---

<div align="center">

**如果这个项目对你有帮助，请给个 ⭐ Star 支持一下！**

Made with ❤️ by HeJun

</div>
