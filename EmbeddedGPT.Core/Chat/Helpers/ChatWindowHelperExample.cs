using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using EmbeddedGPT.Core.Chat.Models;
using EmbeddedGPT.Core.Configuration;

namespace EmbeddedGPT.Core.Chat.Helpers;

/// <summary>
/// ChatWindowHelper 使用示例
/// 展示如何在 CadenceWindow 和 DebugWindow 中使用 ChatWindowHelper
/// </summary>
public class ChatWindowHelperExample
{
    /// <summary>
    /// 示例：在 CadenceWindow 中使用
    /// </summary>
    public class CadenceChatWindow : ChatWindowHelper
    {
        // 实现抽象属性
        protected override StackPanel ChatPanel => ChatMessagesPanel;
        protected override ScrollViewer ChatScrollViewer => ChatScrollViewerControl;
        protected override TextBox InputTextBox => InputTextBoxControl;
        protected override Button? SendButton => SendButtonControl;
        protected override Button? StopButton => StopButtonControl;
        protected override Button? ClearButton => ClearButtonControl;
        protected override Button? SaveButton => SaveButtonControl;
        protected override Button? NewSessionButton => NewSessionButtonControl;
        
        // 平台/智能体选择器
        protected override ComboBox? PlatformComboBox => PlatformComboBoxControl;
        protected override ComboBox? AgentComboBox => AgentComboBoxControl;
        
        protected override ObservableCollection<ChatSession> Sessions => _sessions;
        protected override ListBox? SessionListBox => SessionListBoxControl;
        
        // 你的 UI 控件
        private readonly StackPanel ChatMessagesPanel;
        private readonly ScrollViewer ChatScrollViewerControl;
        private readonly TextBox InputTextBoxControl;
        private readonly Button SendButtonControl;
        private readonly Button StopButtonControl;
        private readonly Button ClearButtonControl;
        private readonly Button SaveButtonControl;
        private readonly Button NewSessionButtonControl;
        private readonly ListBox SessionListBoxControl;
        private readonly ComboBox? PlatformComboBoxControl;
        private readonly ComboBox? AgentComboBoxControl;
        private readonly ObservableCollection<ChatSession> _sessions = new();
        
        public CadenceChatWindow(
            IAgentConfigService configService,
            StackPanel chatPanel,
            ScrollViewer scrollViewer,
            TextBox inputBox,
            Button sendButton,
            Button stopButton,
            Button clearButton,
            Button saveButton,
            Button newSessionButton,
            ListBox sessionListBox,
            ComboBox? platformComboBox = null,
            ComboBox? agentComboBox = null)
            : base(configService)
        {
            ChatMessagesPanel = chatPanel;
            ChatScrollViewerControl = scrollViewer;
            InputTextBoxControl = inputBox;
            SendButtonControl = sendButton;
            StopButtonControl = stopButton;
            ClearButtonControl = clearButton;
            SaveButtonControl = saveButton;
            NewSessionButtonControl = newSessionButton;
            SessionListBoxControl = sessionListBox;
            PlatformComboBoxControl = platformComboBox;
            AgentComboBoxControl = agentComboBox;
            
            // 初始化会话
            InitializeSessions();
            
            // 绑定事件
            BindEvents();
        }
        
        private void BindEvents()
        {
            // 发送按钮
            SendButton.Click += async (s, e) =>
            {
                var message = InputTextBox.Text.Trim();
                if (!string.IsNullOrEmpty(message))
                {
                    await SendAiMessageAsync(message);
                    InputTextBox.Text = "";
                }
            };
            
            // 回车发送
            InputTextBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
                {
                    SendButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    e.Handled = true;
                }
            };
            
            // 停止按钮
            StopButton.Click += (s, e) => StopAiResponse();
            
            // 清空按钮
            ClearButton.Click += (s, e) => ClearCurrentSession();
            
            // 保存按钮
            SaveButton.Click += (s, e) =>
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
                    DefaultExt = "txt",
                    FileName = $"{_currentSession?.Title ?? "会话"}_{DateTime.Now:yyyyMMdd_HHmmss}"
                };
                
                if (dialog.ShowDialog() == true)
                {
                    SaveSessionToFile(dialog.FileName);
                }
            };
            
            // 新建会话按钮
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
            SessionListBox.ContextMenu = new ContextMenu();
            var renameMenuItem = new MenuItem { Header = "重命名" };
            renameMenuItem.Click += async (s, e) =>
            {
                if (SessionListBox.SelectedItem is ChatSession selectedSession)
                {
                    var newName = Microsoft.VisualBasic.Interaction.InputBox(
                        "请输入新名称:", 
                        "重命名会话", 
                        selectedSession.Title);
                    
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
                        "确认删除",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    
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
            // 更新状态栏等 UI
            // 例如：StatusText.Text = status;
        }
        
        protected override void ShowWelcomeMessage()
        {
            // 显示欢迎消息
            var welcomeText = new TextBlock
            {
                Text = "🤖 欢迎使用 AI 助手！",
                FontSize = 16,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(20)
            };
            ChatPanel.Children.Add(welcomeText);
        }
    }
    
    /// <summary>
    /// 示例：在 DebugWindow 中使用
    /// </summary>
    public class DebugChatWindow : ChatWindowHelper
    {
        // 实现抽象属性
        protected override StackPanel ChatPanel => DebugChatPanel;
        protected override ScrollViewer ChatScrollViewer => DebugScrollViewer;
        protected override TextBox InputTextBox => DebugInputBox;
        protected override Button? SendButton => DebugSendButton;
        protected override Button? StopButton => DebugStopButton;
        protected override Button? ClearButton => DebugClearButton;
        protected override Button? SaveButton => DebugSaveButton;
        protected override Button? NewSessionButton => DebugNewSessionButton;
        
        // 平台/智能体选择器
        protected override ComboBox? PlatformComboBox => DebugPlatformComboBox;
        protected override ComboBox? AgentComboBox => DebugAgentComboBox;
        
        protected override ObservableCollection<ChatSession> Sessions => _debugSessions;
        protected override ListBox? SessionListBox => DebugSessionListBox;
        
        // 你的 UI 控件
        private readonly StackPanel DebugChatPanel;
        private readonly ScrollViewer DebugScrollViewer;
        private readonly TextBox DebugInputBox;
        private readonly Button DebugSendButton;
        private readonly Button DebugStopButton;
        private readonly Button DebugClearButton;
        private readonly Button DebugSaveButton;
        private readonly Button DebugNewSessionButton;
        private readonly ListBox DebugSessionListBox;
        private readonly ComboBox? DebugPlatformComboBox;
        private readonly ComboBox? DebugAgentComboBox;
        private readonly ObservableCollection<ChatSession> _debugSessions = new();
        
        public DebugChatWindow(
            IAgentConfigService configService,
            StackPanel chatPanel,
            ScrollViewer scrollViewer,
            TextBox inputBox,
            Button sendButton,
            Button stopButton,
            Button clearButton,
            Button saveButton,
            Button newSessionButton,
            ListBox sessionListBox,
            ComboBox? platformComboBox = null,
            ComboBox? agentComboBox = null)
            : base(configService)
        {
            DebugChatPanel = chatPanel;
            DebugScrollViewer = scrollViewer;
            DebugInputBox = inputBox;
            DebugSendButton = sendButton;
            DebugStopButton = stopButton;
            DebugClearButton = clearButton;
            DebugSaveButton = saveButton;
            DebugNewSessionButton = newSessionButton;
            DebugSessionListBox = sessionListBox;
            DebugPlatformComboBox = platformComboBox;
            DebugAgentComboBox = agentComboBox;
            
            InitializeSessions();
            BindEvents();
        }
        
        private void BindEvents()
        {
            // 发送按钮
            SendButton.Click += async (s, e) =>
            {
                var message = InputTextBox.Text.Trim();
                if (!string.IsNullOrEmpty(message))
                {
                    await SendAiMessageAsync(message);
                    InputTextBox.Text = "";
                }
            };
            
            // 回车发送
            InputTextBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
                {
                    SendButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    e.Handled = true;
                }
            };
            
            // 停止按钮
            StopButton.Click += (s, e) => StopAiResponse();
            
            // 清空按钮
            ClearButton.Click += (s, e) => ClearCurrentSession();
            
            // 保存按钮
            SaveButton.Click += (s, e) =>
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
                    DefaultExt = "txt",
                    FileName = $"{_currentSession?.Title ?? "会话"}_{DateTime.Now:yyyyMMdd_HHmmss}"
                };
                
                if (dialog.ShowDialog() == true)
                {
                    SaveSessionToFile(dialog.FileName);
                }
            };
            
            // 新建会话按钮
            NewSessionButton.Click += (s, e) => CreateNewSession();
            
            // 会话列表双击切换
            SessionListBox.MouseDoubleClick += (s, e) =>
            {
                if (SessionListBox.SelectedItem is ChatSession session)
                {
                    SwitchToSession(session);
                }
            };
            
            // 会话列表右键菜单
            SessionListBox.ContextMenu = new ContextMenu();
            var renameMenuItem = new MenuItem { Header = "重命名" };
            renameMenuItem.Click += (s, e) =>
            {
                if (SessionListBox.SelectedItem is ChatSession selectedSession)
                {
                    var newName = Microsoft.VisualBasic.Interaction.InputBox(
                        "请输入新名称:", 
                        "重命名会话", 
                        selectedSession.Title);
                    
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
                        "确认删除",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    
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
            // 更新状态栏等 UI
        }
        
        protected override void ShowWelcomeMessage()
        {
            var welcomeText = new TextBlock
            {
                Text = "🔍 Debug 模式 AI 助手已就绪",
                FontSize = 16,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(20)
            };
            ChatPanel.Children.Add(welcomeText);
        }
    }
}
