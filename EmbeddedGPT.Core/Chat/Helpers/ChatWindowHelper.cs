using EmbeddedGPT.Core.Chat.Models;
using EmbeddedGPT.Core.Chat.Services;
using EmbeddedGPT.Core.Configuration;
using Markdig;
using Mdw = Markdig.Wpf;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;
using System.Net.Http;

namespace EmbeddedGPT.Core.Chat.Helpers;

/// <summary>
/// 聊天窗口辅助基类 - 提供可复用的聊天功能
/// 包含：消息渲染、Markdown 支持、流式回复、参考文献、会话管理等
/// </summary>
public abstract class ChatWindowHelper
{
    #region 字段
    
    protected readonly UnifiedChatService _unifiedChatService;
    protected readonly IAgentConfigService _configService;
    protected readonly HttpClient _httpClient;
    protected readonly IPlatformSelectionService _platformSelectionService;
    
    // UI 元素（由子类提供）
    protected abstract StackPanel ChatPanel { get; }
    protected abstract ScrollViewer ChatScrollViewer { get; }
    protected abstract TextBox InputTextBox { get; }
    protected abstract Button? SendButton { get; }
    protected abstract Button? StopButton { get; }
    protected abstract Button? ClearButton { get; }
    protected abstract Button? SaveButton { get; }
    protected abstract Button? NewSessionButton { get; }
    
    // 会话列表（由子类提供）
    protected abstract ObservableCollection<ChatSession> Sessions { get; }
    protected abstract ListBox? SessionListBox { get; }
    
    // AI 相关状态
    protected string _currentAiContent = string.Empty;
    protected CancellationTokenSource? _aiCancellationTokenSource;
    protected FlowDocumentScrollViewer? _currentMarkdownViewer;
    protected Border? _currentAiBubble;
    protected StackPanel? _currentReferencesPanel;
    protected List<ReferenceInfo> _cachedReferences = new();
    protected bool _isAIProcessing = false;
    
    // Markdown 管道
    protected MarkdownPipeline? _markdownPipeline;
    
    // 正则表达式常量
    private static readonly Regex UrlRegex = new Regex(
        @"(https?://|www\.)[^\s<>\""{}|\\^`\[\]]+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    
    private static readonly Regex ImageUrlRegex = new Regex(
        @"https?://[^\s<>\""{}|\\^`\[\]]+\.(?:jpg|jpeg|png|gif|bmp|webp|svg)(?:\?[^\s]*)?",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    
    // 当前会话
    protected ChatSession? _currentSession = null;
    protected int _sessionCounter = 1;
    protected string _visitorBizId = string.Empty;
    
    // 平台/智能体选择 UI（由子类提供，可选）
    protected virtual ComboBox? PlatformComboBox => null;
    protected virtual ComboBox? AgentComboBox => null;
    
    #endregion

    #region 构造函数
    
    protected ChatWindowHelper(IAgentConfigService configService)
    {
        _configService = configService;
        _httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        _platformSelectionService = new PlatformSelectionService(_configService);
        _unifiedChatService = new UnifiedChatService(_configService);
        _visitorBizId = Guid.NewGuid().ToString("N")[..16];
        
        // 初始化 Markdown 管道
        _markdownPipeline = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .Build();
        
        // 订阅核心事件
        SubscribeToCoreEvents();
        
        // 初始化平台选择器
        InitializePlatformSelector();
    }
    
    #endregion

    #region 初始化
    
    /// <summary>
    /// 初始化会话管理
    /// </summary>
    protected void InitializeSessions()
    {
        if (SessionListBox != null)
        {
            SessionListBox.ItemsSource = Sessions;
        }
        CreateNewSession();
    }
    
    /// <summary>
    /// 初始化平台选择器
    /// </summary>
    private void InitializePlatformSelector()
    {
        // 如果子类提供了平台和智能体 ComboBox，则初始化
        if (PlatformComboBox == null || AgentComboBox == null)
            return;
        
        // 加载平台列表
        var platforms = _platformSelectionService.GetAllPlatformOptions();
        PlatformComboBox.ItemsSource = platforms;
        
        // 恢复上次选择或默认选择
        var currentPlatform = _platformSelectionService.GetCurrentPlatform();
        PlatformComboBox.SelectedItem = currentPlatform;
        
        // 绑定事件
        PlatformComboBox.SelectionChanged += (s, e) =>
        {
            if (PlatformComboBox.SelectedItem is string selectedPlatform)
            {
                _platformSelectionService.SelectPlatform(selectedPlatform);
                UpdateAgentComboBox();
            }
        };
        
        AgentComboBox.SelectionChanged += (s, e) =>
        {
            if (AgentComboBox.SelectedItem is string selectedAgent)
            {
                _platformSelectionService.SetCurrentSelection(
                    _platformSelectionService.GetCurrentPlatform(),
                    selectedAgent
                );
            }
        };
        
        // 监听选择变化事件
        _platformSelectionService.OnPlatformChanged += platform =>
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                UpdateUIState($"已选择：{platform}");
            });
        };
        
        _platformSelectionService.OnAgentOrModelChanged += agentOrModel =>
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                UpdateUIState($"已选择：{_platformSelectionService.GetCurrentPlatform()} - {agentOrModel}");
            });
        };
        
        // 初始化智能体 ComboBox
        UpdateAgentComboBox();
    }
    
    /// <summary>
    /// 更新智能体 ComboBox
    /// </summary>
    private void UpdateAgentComboBox()
    {
        if (AgentComboBox == null) return;
        
        var currentPlatform = _platformSelectionService.GetCurrentPlatform();
        var agentsOrModels = _platformSelectionService.GetAgentsOrModels(currentPlatform);
        
        AgentComboBox.ItemsSource = agentsOrModels;
        if (agentsOrModels.Any())
        {
            AgentComboBox.SelectedItem = agentsOrModels.First();
        }
    }
    
    /// <summary>
    /// 订阅 Core 模块事件
    /// </summary>
    private void SubscribeToCoreEvents()
    {
        _unifiedChatService.MessageReceived += OnMessageReceived;
        _unifiedChatService.ReferencesReceived += OnReferencesReceived;
        _unifiedChatService.ResponseCompleted += OnResponseCompleted;
        _unifiedChatService.ErrorOccurred += OnErrorOccurred;
    }
    
    #endregion

    #region 事件处理（核心逻辑）
    
    private void OnMessageReceived(object? sender, ChatMessageEventArgs e)
    {
        System.Diagnostics.Debug.WriteLine($"[ChatWindowHelper] MessageReceived - Content 长度：{e.Content?.Length ?? 0}");
        
        Application.Current?.Dispatcher.Invoke(() =>
        {
            // 如果是第一条 AI 回复，创建消息框
            if (_currentMarkdownViewer == null)
            {
                System.Diagnostics.Debug.WriteLine("[ChatWindowHelper] 首次收到，开始创建消息框...");
                CreateAiMessageBubble();
            }
            
            _currentAiContent = e.Content;
            UpdateMarkdownContent(_currentAiContent);
            
            // 更新会话消息
            if (_currentSession?.Messages.LastOrDefault(m => m.Role == "assistant") is ChatMessage lastMessage)
            {
                lastMessage.Content = _currentAiContent;
            }
        });
    }
    
    private void OnReferencesReceived(object? sender, ReferencesEventArgs e)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            _cachedReferences = e.References?.ToList() ?? new List<ReferenceInfo>();
        });
    }
    
    private void OnResponseCompleted(object? sender, ResponseCompletedEventArgs e)
    {
        System.Diagnostics.Debug.WriteLine($"[OnResponseCompleted] 收到完成事件，_currentAiContent 长度：{_currentAiContent?.Length ?? 0}");
        
        Application.Current?.Dispatcher.Invoke(() =>
        {
            System.Diagnostics.Debug.WriteLine($"[OnResponseCompleted] Dispatcher 调用开始");
            _isAIProcessing = false;
            System.Diagnostics.Debug.WriteLine($"[OnResponseCompleted] 准备调用 UpdateMarkdownContent");
            UpdateMarkdownContent(_currentAiContent);
            System.Diagnostics.Debug.WriteLine($"[OnResponseCompleted] UpdateMarkdownContent 调用完成");
            ShowReferences(_cachedReferences);
            
            // 更新 UI 状态
            UpdateUIState("就绪");
            
            // 【重置】清空累加器和 Viewer 引用，为下次对话做准备
            System.Diagnostics.Debug.WriteLine($"[OnResponseCompleted] 准备重置，当前长度：{_currentAiContent?.Length ?? 0}");
            _currentAiContent = "";
            _currentMarkdownViewer = null;
            
            System.Diagnostics.Debug.WriteLine($"[ChatWindowHelper] AI 回复完成，最终长度={_currentAiContent.Length}");
        });
    }
    
    private void OnErrorOccurred(object? sender, ChatErrorEventArgs e)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            _isAIProcessing = false;
            
            _currentAiContent = $"❌ 请求失败：{e.Message}";
            UpdateMarkdownContent(_currentAiContent);
            
            UpdateUIState("就绪");
            
            // 【重置】清空引用，为下次对话做准备
            _currentMarkdownViewer = null;
        });
    }
    
    #endregion

    #region 发送消息（核心方法）
    
    /// <summary>
    /// 发送 AI 消息（由子类调用）
    /// </summary>
    protected async Task SendAiMessageAsync(string message, string? selectedLogContent = null)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        if (_currentSession == null)
        {
            CreateNewSession();
        }

        // 组合提示词：如果有选中的日志内容
        string finalMessage = message;
        if (!string.IsNullOrEmpty(selectedLogContent))
        {
            finalMessage = $"我选中的日志内容是：\n```\n{selectedLogContent}\n```\n\n我的问题是：{message}";
        }

        // 创建用户消息 UI
        CreateUserMessageBubble(message, DateTime.Now);

        // 添加用户消息到会话
        var userMessage = new ChatMessage
        {
            Id = Guid.NewGuid().ToString(),
            Role = "user",
            Content = finalMessage,
            Timestamp = DateTime.Now
        };
        _currentSession!.Messages.Add(userMessage);

        // 重置状态
        _currentAiContent = "";
        _currentMarkdownViewer = null;
        _cachedReferences = null;

        // 添加 AI 消息到会话
        var aiMessage = new ChatMessage
        {
            Id = Guid.NewGuid().ToString(),
            Role = "assistant",
            Content = "",
            Timestamp = DateTime.Now
        };
        _currentSession.Messages.Add(aiMessage);

        // 更新 UI 状态
        UpdateUIState("思考中...");

        try
        {
            _aiCancellationTokenSource = new CancellationTokenSource();
            
            await _unifiedChatService.SendMessageAsync(
                message: finalMessage,
                sessionId: _currentSession.Id,
                visitorBizId: _visitorBizId,
                requestId: Guid.NewGuid().ToString("N"),
                cancellationToken: _aiCancellationTokenSource.Token);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ChatWindowHelper] 发送消息异常：{ex.Message}");
            UpdateLastAiMessage($"❌ 请求失败：{ex.Message}");
            _isAIProcessing = false;
            UpdateUIState("就绪");
        }
    }
    
    /// <summary>
    /// 停止 AI 回复
    /// </summary>
    protected void StopAiResponse()
    {
        _aiCancellationTokenSource?.Cancel();
        _unifiedChatService.StopAsync().ConfigureAwait(false);
    }
    
    #endregion

    #region UI 渲染（消息气泡）
    
    /// <summary>
    /// 创建用户消息气泡
    /// </summary>
    protected void CreateUserMessageBubble(string message, DateTime timestamp)
    {
        var container = CreateMessageContainer();
        
        // 用户头像
        var avatarBorder = CreateAvatarBorder("👤", Color.FromRgb(33, 150, 243));
        
        // 消息气泡
        var border = CreateMessageBorder(
            Brushes.White, 
            new CornerRadius(12, 12, 2, 12),
            ChatScrollViewer.ActualWidth - 100);
        
        var contentPanel = new StackPanel();
        var textBox = new TextBox
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            Foreground = Brushes.Black,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            IsReadOnly = true,
            SelectionBrush = new SolidColorBrush(Color.FromRgb(0, 120, 215)),
            SelectionOpacity = 0.4,
            Padding = new Thickness(0)
        };
        contentPanel.Children.Add(textBox);
        
        var timeText = new TextBlock
        {
            Text = timestamp.ToString("HH:mm"),
            FontSize = 10,
            Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100)),
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 4, 0, 0)
        };
        contentPanel.Children.Add(timeText);
        border.Child = contentPanel;
        
        // 布局
        var placeholder = new Border { Width = 44 };
        Grid.SetColumn(placeholder, 0);
        Grid.SetColumn(border, 1);
        Grid.SetColumn(avatarBorder, 2);
        
        container.Children.Add(placeholder);
        container.Children.Add(border);
        container.Children.Add(avatarBorder);
        
        ChatPanel.Children.Add(container);
        ChatScrollViewer.ScrollToEnd();
    }
    
    /// <summary>
    /// 创建 AI 消息气泡（Markdown 支持）
    /// </summary>
    protected void CreateAiMessageBubble()
    {
        System.Diagnostics.Debug.WriteLine($"[CreateAiMessageBubble] 开始创建，ChatPanel 当前有 {ChatPanel.Children.Count} 个元素");
        
        var container = CreateMessageContainer();
        
        // AI 头像
        var avatarBorder = CreateAvatarBorder("🤖", Color.FromRgb(156, 39, 176));
        
        // 消息内容面板
        var mainPanel = new StackPanel();
        _currentMarkdownViewer = new FlowDocumentScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Document = new FlowDocument
            {
                FontSize = 14,
                FontFamily = new FontFamily("Segoe UI, Microsoft YaHei"),
                PagePadding = new Thickness(0),
                Background = Brushes.Transparent
            }
        };
        ScrollViewer.SetIsDeferredScrollingEnabled(_currentMarkdownViewer, false);
        
        mainPanel.Children.Add(_currentMarkdownViewer);
        
        _currentReferencesPanel = new StackPanel
        {
            Margin = new Thickness(0, 10, 0, 0),
            Visibility = Visibility.Collapsed
        };
        _currentReferencesPanel.Children.Add(new TextBlock
        {
            Text = "📚 参考来源",
            FontWeight = FontWeights.Bold,
            FontSize = 12,
            Foreground = Brushes.Gray,
            Margin = new Thickness(0, 0, 0, 5)
        });
        mainPanel.Children.Add(_currentReferencesPanel);
        
        // 时间戳
        var timeText = new TextBlock
        {
            Text = DateTime.Now.ToString("HH:mm"),
            FontSize = 10,
            Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 4, 0, 0)
        };
        mainPanel.Children.Add(timeText);
        
        // 消息气泡
        _currentAiBubble = new Border
        {
            Background = Brushes.White,
            CornerRadius = new CornerRadius(12, 12, 12, 2),
            Padding = new Thickness(12, 10, 12, 10),
            MaxWidth = 500,
            BorderBrush = new SolidColorBrush(Color.FromRgb(230, 230, 230)),
            BorderThickness = new Thickness(1),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                ShadowDepth = 1,
                BlurRadius = 4,
                Opacity = 0.1
            },
            Child = mainPanel
        };
        
        // 布局
        var placeholder = new Border { Width = 44 };
        Grid.SetColumn(avatarBorder, 0);
        Grid.SetColumn(_currentAiBubble, 1);
        Grid.SetColumn(placeholder, 2);
        
        container.Children.Add(avatarBorder);
        container.Children.Add(_currentAiBubble);
        container.Children.Add(placeholder);
        
        ChatPanel.Children.Add(container);
        ChatScrollViewer.ScrollToEnd();
    }
    
    #endregion

    #region Markdown 渲染
    
    /// <summary>
    /// 更新 Markdown 内容
    /// </summary>
    protected void UpdateMarkdownContent(string markdownText)
    {
        System.Diagnostics.Debug.WriteLine($"[UpdateMarkdownContent] 开始更新，文本长度：{markdownText?.Length ?? 0}，_isAIProcessing: {_isAIProcessing}");
        
        if (string.IsNullOrEmpty(markdownText) || _currentMarkdownViewer == null)
        {
            System.Diagnostics.Debug.WriteLine($"[UpdateMarkdownContent] 跳过：markdownText 为空或 MarkdownViewer 为 null");
            return;
        }
    
        try
        {
            var isStreaming = _isAIProcessing;
            System.Diagnostics.Debug.WriteLine($"[UpdateMarkdownContent] isStreaming: {isStreaming}");
            
            if (isStreaming)
            {
                System.Diagnostics.Debug.WriteLine($"[UpdateMarkdownContent] 流式传输中，显示纯文本");
                // 流式期间：显示纯文本
                var doc = _currentMarkdownViewer.Document;
                if (doc == null)
                {
                    doc = new FlowDocument();
                    doc.Background = Brushes.Transparent;
                    doc.PagePadding = new Thickness(0);
                    _currentMarkdownViewer.Document = doc;
                }
                
                var paragraph = doc.Blocks.FirstBlock as Paragraph;
                if (paragraph == null)
                {
                    paragraph = new Paragraph();
                    doc.Blocks.Add(paragraph);
                }
                
                var run = new Run(markdownText);
                paragraph.Inlines.Clear();
                paragraph.Inlines.Add(run);
                
                _currentMarkdownViewer.UpdateLayout();
                _currentMarkdownViewer.Dispatcher.Invoke(new Action(() => { }), 
                    System.Windows.Threading.DispatcherPriority.Render);
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"[UpdateMarkdownContent] 流式完成，渲染完整 Markdown");
                // 流式完成后：渲染完整 Markdown
                var flowDocument = Mdw.Markdown.ToFlowDocument(markdownText, _markdownPipeline);
                System.Diagnostics.Debug.WriteLine($"[UpdateMarkdownContent] Markdown 解析完成，共 {flowDocument.Blocks.Count} 个块");
                flowDocument.Background = Brushes.Transparent;
                flowDocument.PagePadding = new Thickness(0);
                ApplyCodeBlockStyling(flowDocument);
                System.Diagnostics.Debug.WriteLine($"[UpdateMarkdownContent] 代码块样式应用完成");
                ConvertUrlsToLinks(flowDocument);
                System.Diagnostics.Debug.WriteLine($"[UpdateMarkdownContent] URL 转换完成");
                _currentMarkdownViewer.Document = flowDocument;
            }
            
            _currentMarkdownViewer.UpdateLayout();
            _currentMarkdownViewer.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
            _currentMarkdownViewer.Arrange(new Rect(_currentMarkdownViewer.DesiredSize));
            
            ScrollToBottom();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Markdown 渲染错误：{ex.Message}");
            _currentMarkdownViewer.Document.Blocks.Clear();
            _currentMarkdownViewer.Document.Blocks.Add(new Paragraph(new Run(markdownText)));
        }
    }
    
    #endregion

    #region 参考文献显示
    
    /// <summary>
    /// 显示参考文献
    /// </summary>
    protected void ShowReferences(List<ReferenceInfo> references)
    {
        if (references == null || _currentReferencesPanel == null) return;
        
        _currentReferencesPanel.Children.Clear();
        _currentReferencesPanel.Children.Add(new TextBlock
        {
            Text = $"📚 参考来源 ({references.Count})",
            FontWeight = FontWeights.Bold,
            FontSize = 12,
            Foreground = Brushes.Gray,
            Margin = new Thickness(0, 0, 0, 5)
        });
        
        foreach (var refer in references)
        {
            var refItem = CreateReferenceItem(refer);
            _currentReferencesPanel.Children.Add(refItem);
        }
        _currentReferencesPanel.Visibility = Visibility.Visible;
    }
    
    private Border CreateReferenceItem(ReferenceInfo refer)
    {
        var refItem = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(245, 245, 245)),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(0, 0, 0, 5),
            Cursor = Cursors.Hand
        };
        
        var refPanel = new StackPanel();
        var nameTextBlock = new TextBlock
        {
            FontWeight = FontWeights.Bold,
            FontSize = 11,
            Foreground = Brushes.DarkBlue,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        
        if (!string.IsNullOrEmpty(refer.Url))
        {
            var hyperlink = new Hyperlink
            {
                NavigateUri = new Uri(refer.Url),
                TextDecorations = null
            };
            hyperlink.Inlines.Add($"[{GetReferenceTypeName(refer.Type)}] {refer.Name}");
            hyperlink.RequestNavigate += Hyperlink_RequestNavigate;
            hyperlink.MouseEnter += (s, e) => hyperlink.TextDecorations = TextDecorations.Underline;
            hyperlink.MouseLeave += (s, e) => hyperlink.TextDecorations = null;
            nameTextBlock.Inlines.Add(hyperlink);
        }
        else
        {
            nameTextBlock.Text = $"[{GetReferenceTypeName(refer.Type)}] {refer.Name}";
        }
        refPanel.Children.Add(nameTextBlock);
        
        if (!string.IsNullOrEmpty(refer.Url))
        {
            var urlTextBlock = CreateUrlTextBlock(refer.Url);
            refPanel.Children.Add(urlTextBlock);
        }
        
        refItem.Child = refPanel;
        if (!string.IsNullOrEmpty(refer.Url))
        {
            refItem.MouseLeftButtonUp += (s, e) => OpenUrl(refer.Url);
        }
        
        return refItem;
    }
    
    private TextBlock CreateUrlTextBlock(string url)
    {
        var urlTextBlock = new TextBlock
        {
            FontSize = 10,
            Foreground = Brushes.Gray,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 0)
        };
        var urlHyperlink = new Hyperlink
        {
            NavigateUri = new Uri(url),
            Foreground = Brushes.Gray
        };
        urlHyperlink.Inlines.Add(url);
        urlHyperlink.RequestNavigate += Hyperlink_RequestNavigate;
        urlTextBlock.Inlines.Add(urlHyperlink);
        return urlTextBlock;
    }
    
    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        OpenUrl(e.Uri.AbsoluteUri);
        e.Handled = true;
    }
    
    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
            System.Diagnostics.Debug.WriteLine($"打开链接：{url}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"打开链接失败：{ex.Message}");
            MessageBox.Show($"无法打开链接：{url}\n错误：{ex.Message}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
    
    private string GetReferenceTypeName(int type)
    {
        return type switch
        {
            1 => "问答",
            2 => "文档片段",
            4 => "联网检索",
            _ => "其他"
        };
    }
    
    #endregion

    #region 会话管理
    
    /// <summary>
    /// 创建新会话
    /// </summary>
    protected void CreateNewSession()
    {
        var session = new ChatSession
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            Title = $"会话 {_sessionCounter++}",
            CreateTime = DateTime.Now,
            Messages = new ObservableCollection<ChatMessage>()
        };
        Sessions.Add(session);
        SwitchToSession(session);
    }
    
    /// <summary>
    /// 切换到指定会话
    /// </summary>
    protected void SwitchToSession(ChatSession session)
    {
        _currentSession = session;
        if (SessionListBox != null)
        {
            SessionListBox.SelectedItem = session;
        }
        RefreshChatDisplay();
    }
    
    /// <summary>
    /// 刷新聊天显示
    /// </summary>
    protected void RefreshChatDisplay()
    {
        ChatPanel.Children.Clear();
        if (_currentSession == null) return;

        if (_currentSession.Messages.Count == 0)
        {
            ShowWelcomeMessage();
            return;
        }

        foreach (var message in _currentSession.Messages)
        {
            if (message.Role == "user")
            {
                CreateUserMessageBubble(message.Content, message.Timestamp);
            }
            else if (message.Role == "assistant")
            {
                CreateAiMessageBubble();
                if (_currentMarkdownViewer != null && !string.IsNullOrEmpty(message.Content))
                {
                    UpdateMarkdownContent(message.Content);
                }
            }
        }
    }
    
    /// <summary>
    /// 清空当前会话
    /// </summary>
    protected void ClearCurrentSession()
    {
        if (_currentSession != null)
        {
            _currentSession.Messages.Clear();
            ChatPanel.Children.Clear();
            ShowWelcomeMessage();
        }
    }
    
    /// <summary>
    /// 删除会话
    /// </summary>
    protected void DeleteSession(ChatSession session)
    {
        if (Sessions.Remove(session))
        {
            if (_currentSession == session)
            {
                _currentSession = Sessions.FirstOrDefault();
                if (_currentSession != null)
                {
                    RefreshChatDisplay();
                }
                else
                {
                    CreateNewSession();
                }
            }
        }
    }
    
    /// <summary>
    /// 重命名会话
    /// </summary>
    protected void RenameSession(ChatSession session, string newName)
    {
        session.Title = newName;
        if (SessionListBox != null)
        {
            SessionListBox.Items.Refresh();
        }
    }
    
    /// <summary>
    /// 保存会话记录到文件
    /// </summary>
    protected void SaveSessionToFile(string filePath)
    {
        if (_currentSession == null) return;
        
        var sb = new StringBuilder();
        sb.AppendLine($"会话：{_currentSession.Title}");
        sb.AppendLine($"时间：{_currentSession.CreateTime:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine(new string('-', 50));
        
        foreach (var message in _currentSession.Messages)
        {
            sb.AppendLine($"[{message.Timestamp:HH:mm:ss}] {message.Role}:");
            sb.AppendLine(message.Content);
            sb.AppendLine();
        }
        
        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
    }
    
    #endregion

    #region 辅助方法
    
    private Grid CreateMessageContainer()
    {
        return new Grid { Margin = new Thickness(10, 8, 10, 8) };
    }
    
    private Border CreateAvatarBorder(string emoji, Color color)
    {
        var avatarBorder = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(color),
            VerticalAlignment = VerticalAlignment.Top
        };
        avatarBorder.Child = new TextBlock
        {
            Text = emoji,
            FontSize = 18,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        return avatarBorder;
    }
    
    private Border CreateMessageBorder(Brush background, CornerRadius cornerRadius, double maxWidth)
    {
        return new Border
        {
            Background = background,
            CornerRadius = cornerRadius,
            Padding = new Thickness(12, 10, 12, 10),
            MaxWidth = maxWidth,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                ShadowDepth = 1,
                BlurRadius = 4,
                Opacity = 0.1
            }
        };
    }
    
    /// <summary>
    /// 显示欢迎消息（可由子类重写）
    /// </summary>
    protected virtual void ShowWelcomeMessage()
    {
        // 默认不显示任何内容，由子类决定如何实现
    }
    
    /// <summary>
    /// 更新 UI 状态（可由子类重写）
    /// </summary>
    protected virtual void UpdateUIState(string status)
    {
        // 默认不做任何操作，由子类决定如何实现
    }
    
    private void ScrollToBottom()
    {
        var scrollAmount = ChatScrollViewer.ExtentHeight - ChatScrollViewer.ViewportHeight;
        if (scrollAmount > 0)
        {
            ChatScrollViewer.ScrollToVerticalOffset(scrollAmount);
        }
        
        Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
        {
            var finalScrollAmount = ChatScrollViewer.ExtentHeight - ChatScrollViewer.ViewportHeight;
            if (finalScrollAmount > 0 && finalScrollAmount != ChatScrollViewer.VerticalOffset)
            {
                ChatScrollViewer.ScrollToVerticalOffset(finalScrollAmount);
            }
        }), System.Windows.Threading.DispatcherPriority.Background);
    }
    
    private void UpdateLastAiMessage(string content)
    {
        if (_currentSession?.Messages.LastOrDefault(m => m.Role == "assistant") is ChatMessage lastMessage)
        {
            lastMessage.Content = content;
            if (_currentMarkdownViewer != null)
            {
                UpdateMarkdownContent(content);
            }
            else
            {
                RefreshChatDisplay();
            }
        }
    }
    
    #endregion

    #region 代码块样式和语法高亮
    
    private void ApplyCodeBlockStyling(FlowDocument document)
    {
        foreach (var block in document.Blocks)
        {
            if (block is Paragraph para && para.Tag?.ToString() == "CodeBlock")
            {
                para.Background = new SolidColorBrush(Color.FromRgb(246, 248, 250));
                para.BorderBrush = new SolidColorBrush(Color.FromRgb(225, 228, 232));
                para.BorderThickness = new Thickness(1);
                para.Padding = new Thickness(16);
                para.Margin = new Thickness(0, 8, 0, 8);
                para.FontFamily = new FontFamily("Consolas, Monaco, 'Courier New', monospace");
                para.FontSize = 13;
                ApplySyntaxHighlighting(para);
            }
        }
    }
    
    private void ApplySyntaxHighlighting(Paragraph para)
    {
        var textRange = new TextRange(para.ContentStart, para.ContentEnd);
        string code = textRange.Text;
        if (string.IsNullOrWhiteSpace(code)) return;

        para.Inlines.Clear();
        var lines = code.Split('\n');
        
        for (int i = 0; i < lines.Length; i++)
        {
            ProcessCodeLine(para, lines[i]);
            if (i < lines.Length - 1)
            {
                para.Inlines.Add(new LineBreak());
            }
        }
    }
    
    private void ProcessCodeLine(Paragraph para, string line)
    {
        string[] keywords = { "public", "private", "protected", "internal", "static", "void", "int", "string", "bool", "var", "class", "interface", "namespace", "using", "return", "if", "else", "for", "foreach", "while", "switch", "case", "break", "continue", "new", "true", "false", "null", "async", "await", "task", "function", "const", "let", "def", "import", "from", "as", "try", "catch", "finally", "throw", "this", "base" };
        string[] types = { "int", "string", "bool", "double", "float", "decimal", "char", "byte", "object", "dynamic", "void", "Task", "List", "Dictionary", "IEnumerable", "var" };

        int pos = 0;
        while (pos < line.Length)
        {
            while (pos < line.Length && char.IsWhiteSpace(line[pos]))
            {
                para.Inlines.Add(new Run(line[pos].ToString()));
                pos++;
            }
            if (pos >= line.Length) break;

            if (pos < line.Length - 1 && line[pos] == '/' && line[pos + 1] == '/')
            {
                var commentRun = new Run(line.Substring(pos));
                commentRun.Foreground = new SolidColorBrush(Color.FromRgb(106, 115, 125));
                para.Inlines.Add(commentRun);
                break;
            }

            if (line[pos] == '"' || line[pos] == '\'')
            {
                char quote = line[pos];
                int endPos = pos + 1;
                while (endPos < line.Length && line[endPos] != quote)
                {
                    if (line[endPos] == '\\' && endPos + 1 < line.Length)
                        endPos += 2;
                    else
                        endPos++;
                }
                if (endPos < line.Length) endPos++;

                var stringRun = new Run(line.Substring(pos, endPos - pos));
                stringRun.Foreground = new SolidColorBrush(Color.FromRgb(3, 47, 98));
                para.Inlines.Add(stringRun);
                pos = endPos;
                continue;
            }

            if (char.IsDigit(line[pos]))
            {
                int endPos = pos;
                while (endPos < line.Length && (char.IsDigit(line[endPos]) || line[endPos] == '.'))
                    endPos++;

                var numberRun = new Run(line.Substring(pos, endPos - pos));
                numberRun.Foreground = new SolidColorBrush(Color.FromRgb(0, 92, 197));
                para.Inlines.Add(numberRun);
                pos = endPos;
                continue;
            }

            if (char.IsLetter(line[pos]) || line[pos] == '_')
            {
                int endPos = pos;
                while (endPos < line.Length && (char.IsLetterOrDigit(line[endPos]) || line[endPos] == '_'))
                    endPos++;

                string word = line.Substring(pos, endPos - pos);
                var run = new Run(word);

                if (keywords.Contains(word))
                {
                    run.Foreground = new SolidColorBrush(Color.FromRgb(215, 58, 73));
                    run.FontWeight = FontWeights.Bold;
                }
                else if (types.Contains(word))
                {
                    run.Foreground = new SolidColorBrush(Color.FromRgb(0, 92, 197));
                }
                else
                {
                    run.Foreground = Brushes.Black;
                }
                para.Inlines.Add(run);
                pos = endPos;
                continue;
            }

            var defaultRun = new Run(line[pos].ToString());
            defaultRun.Foreground = Brushes.Black;
            para.Inlines.Add(defaultRun);
            pos++;
        }
    }
    
    private void ConvertUrlsToLinks(FlowDocument document)
    {
        FlowDocumentUrlHelper.ConvertUrlsToLinks(document);
    }
    
    #endregion
}
