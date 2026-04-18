# ChatWindowHelper 使用指南

## 概述

`ChatWindowHelper` 是一个可复用的聊天功能基类，提供了完整的 AI 对话功能，包括：

- ✅ Markdown 渲染和流式回复
- ✅ 参考文献显示
- ✅ 会话管理（新建、删除、重命名、保存）
- ✅ 代码块语法高亮
- ✅ URL 自动转链接
- ✅ 消息气泡 UI

## 快速开始

### 1. 继承 ChatWindowHelper

```csharp
public class MyChatWindow : ChatWindowHelper
{
    // 实现抽象属性（指向你的 UI 控件）
    protected override StackPanel ChatPanel => MyChatPanel;
    protected override ScrollViewer ChatScrollViewer => MyScrollViewer;
    protected override TextBox InputTextBox => MyInputBox;
    protected override Button? SendButton => MySendButton;
    protected override Button? StopButton => MyStopButton;
    protected override Button? ClearButton => MyClearButton;
    protected override Button? SaveButton => MySaveButton;
    protected override Button? NewSessionButton => MyNewSessionButton;
    
    protected override ObservableCollection<ChatSession> Sessions => _sessions;
    protected override ListBox? SessionListBox => MySessionListBox;
    
    private readonly ObservableCollection<ChatSession> _sessions = new();
    
    public MyChatWindow(IAgentConfigService configService)
        : base(configService)
    {
        InitializeSessions();
        BindEvents();
    }
    
    private void BindEvents()
    {
        // 绑定发送按钮
        SendButton.Click += async (s, e) =>
        {
            var message = InputTextBox.Text.Trim();
            if (!string.IsNullOrEmpty(message))
            {
                await SendAiMessageAsync(message);
                InputTextBox.Text = "";
            }
        };
        
        // 绑定回车发送
        InputTextBox.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
            {
                SendButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                e.Handled = true;
            }
        };
        
        // 绑定停止按钮
        StopButton.Click += (s, e) => StopAiResponse();
        
        // 绑定清空按钮
        ClearButton.Click += (s, e) => ClearCurrentSession();
        
        // 绑定保存按钮
        SaveButton.Click += (s, e) =>
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "文本文件 (*.txt)|*.txt",
                DefaultExt = "txt",
                FileName = $"{_currentSession?.Title}_{DateTime.Now:yyyyMMdd_HHmmss}"
            };
            
            if (dialog.ShowDialog() == true)
            {
                SaveSessionToFile(dialog.FileName);
            }
        };
        
        // 绑定新建会话按钮
        NewSessionButton.Click += (s, e) => CreateNewSession();
        
        // 会话列表双击切换
        SessionListBox.MouseDoubleClick += (s, e) =>
        {
            if (SessionListBox.SelectedItem is ChatSession session)
            {
                SwitchToSession(session);
            }
        };
        
        // 会话列表右键菜单（重命名/删除）
        SetupSessionContextMenu();
    }
    
    private void SetupSessionContextMenu()
    {
        SessionListBox.ContextMenu = new ContextMenu();
        
        var renameMenuItem = new MenuItem { Header = "重命名" };
        renameMenuItem.Click += (s, e) =>
        {
            if (SessionListBox.SelectedItem is ChatSession selectedSession)
            {
                var newName = Microsoft.VisualBasic.Interaction.InputBox(
                    "请输入新名称:", "重命名会话", selectedSession.Title);
                if (!string.IsNullOrEmpty(newName))
                {
                    RenameSession(selectedSession, newName);
                }
            }
        };
        SessionListBox.ContextMenu.Items.Add(renameMenuItem);
        
        var deleteMenuItem = new MenuItem { Header = "删除" };
        deleteMenuItem.Click += (s, e) =>
        {
            if (SessionListBox.SelectedItem is ChatSession selectedSession)
            {
                var result = MessageBox.Show(
                    $"确定要删除会话 \"{selectedSession.Title}\" 吗？",
                    "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                
                if (result == MessageBoxResult.Yes)
                {
                    DeleteSession(selectedSession);
                }
            }
        };
        SessionListBox.ContextMenu.Items.Add(deleteMenuItem);
    }
    
    protected override void UpdateUIState(string status)
    {
        // 更新你的状态栏 UI
        // StatusText.Text = status;
    }
    
    protected override void ShowWelcomeMessage()
    {
        var welcomeText = new TextBlock
        {
            Text = "👋 欢迎使用 AI 助手！",
            FontSize = 16,
            Foreground = Brushes.Gray,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(20)
        };
        ChatPanel.Children.Add(welcomeText);
    }
}
```

### 2. 在窗口中使用

```csharp
public partial class MainWindow : Window
{
    private MyChatWindow _chatWindow;
    
    public MainWindow()
    {
        InitializeComponent();
        
        var configService = new AgentConfigService();
        _chatWindow = new MyChatWindow(configService);
    }
}
```

## 核心功能

### 发送消息

```csharp
// 发送 AI 消息
await SendAiMessageAsync("你好，请问...");

// 发送带上下文的消息（如选中的日志）
await SendAiMessageAsync("分析这段日志", selectedLogContent);
```

### 会话管理

```csharp
// 新建会话
CreateNewSession();

// 切换到会话
SwitchToSession(session);

// 清空当前会话
ClearCurrentSession();

// 删除会话
DeleteSession(session);

// 重命名会话
RenameSession(session, "新名称");

// 保存会话到文件
SaveSessionToFile("path/to/file.txt");
```

### UI 更新

```csharp
// 刷新聊天显示
RefreshChatDisplay();

// 更新 UI 状态（在子类中实现）
UpdateUIState("思考中...");
```

## 自定义

### 自定义欢迎消息

```csharp
protected override void ShowWelcomeMessage()
{
    var welcomeText = new TextBlock
    {
        Text = "你的自定义欢迎消息",
        FontSize = 16,
        Foreground = Brushes.Gray
    };
    ChatPanel.Children.Add(welcomeText);
}
```

### 自定义 UI 状态

```csharp
protected override void UpdateUIState(string status)
{
    StatusText.Text = status;
    LoadingProgress.Visibility = status == "思考中..." ? Visibility.Visible : Visibility.Collapsed;
}
```

## 功能特性

### ✅ 开箱即用

- Markdown 渲染（Markdig 库）
- 流式回复支持
- 代码块语法高亮
- URL 自动转链接
- 参考文献显示
- 完整的会话管理

### ✅ 高度可定制

- 自定义 UI 控件
- 自定义欢迎消息
- 自定义状态显示
- 自定义会话操作

### ✅ 完全复用

- 一次编写，多处使用
- CadenceWindow 和 DebugWindow 共享相同逻辑
- 易于维护和扩展

## 注意事项

1. **必须实现的属性**：所有 UI 控件属性都必须重写
2. **事件绑定**：在构造函数或初始化方法中绑定事件
3. **会话初始化**：调用 `InitializeSessions()` 初始化会话列表
4. **UI 线程**：所有 UI 操作会自动在 UI 线程执行

## 完整示例

参考 `ChatWindowHelperExample.cs` 中的 `CadenceChatWindow` 和 `DebugChatWindow` 实现。
