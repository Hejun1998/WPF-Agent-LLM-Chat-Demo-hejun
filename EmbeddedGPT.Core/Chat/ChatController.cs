using EmbeddedGPT.Core.Chat.Models;
using EmbeddedGPT.Core.Chat.Services;
using EmbeddedGPT.Core.Chat.UI;
using EmbeddedGPT.Core.Configuration;
using System.Windows;
using System.Windows.Controls;

namespace EmbeddedGPT.Core.Chat;

/// <summary>
/// AI对话控制器 - 整合会话管理、消息渲染和AI通信
/// </summary>
public class ChatController
{
    private readonly ISessionManager _sessionManager;
    private readonly IMessageBubbleRenderer _bubbleRenderer;
    private readonly IChatClient _chatClient;
    private readonly IAgentConfigService _configService;
    private readonly StackPanel _chatPanel;
    private readonly ScrollViewer _scrollViewer;
    private TextBox? _currentAiTextBox;
    private bool _isProcessing;

    public ChatController(
        ISessionManager sessionManager,
        IMessageBubbleRenderer bubbleRenderer,
        IChatClient chatClient,
        IAgentConfigService configService,
        StackPanel chatPanel,
        ScrollViewer scrollViewer)
    {
        _sessionManager = sessionManager;
        _bubbleRenderer = bubbleRenderer;
        _chatClient = chatClient;
        _configService = configService;
        _chatPanel = chatPanel;
        _scrollViewer = scrollViewer;

        // 订阅AI客户端事件
        _chatClient.MessageReceived += OnMessageReceived;
        _chatClient.ResponseCompleted += OnResponseCompleted;

        // 订阅会话变更事件
        _sessionManager.CurrentSessionChanged += OnCurrentSessionChanged;
    }

    /// <summary>
    /// 发送消息
    /// </summary>
    public async Task SendMessageAsync(string message, string? visitorBizId = null)
    {
        if (_isProcessing || string.IsNullOrWhiteSpace(message))
            return;

        // 确保有当前会话
        if (_sessionManager.CurrentSession == null)
        {
            _sessionManager.CreateSession();
        }

        // 添加用户消息到会话
        _sessionManager.AddMessage("user", message);

        // 显示用户消息气泡
        var userBubble = _bubbleRenderer.CreateUserBubble(
            message, DateTime.Now, _scrollViewer.ActualWidth - 100);
        _chatPanel.Children.Add(userBubble);
        ScrollToEnd();

        // 创建AI消息气泡
        var (aiBubble, textBox) = _bubbleRenderer.CreateAiBubble(_scrollViewer.ActualWidth - 100);
        _currentAiTextBox = textBox;
        _chatPanel.Children.Add(aiBubble);
        ScrollToEnd();

        // 添加AI消息到会话
        var aiMessage = _sessionManager.AddMessage("assistant", "");
        aiMessage.IsComplete = false;

        // 发送请求
        _isProcessing = true;
        try
        {
            var agent = _configService.GetCurrentAgent();
            var platform = _configService.GetCurrentPlatform();
            if (platform != null && agent != null)
            {
                await _chatClient.SendMessageAsync(
                    message,
                    platform.Endpoints.ChatEndpoint,
                    agent.AppKey,
                    _sessionManager.CurrentSession!.Id,
                    visitorBizId ?? Guid.NewGuid().ToString("N")[..16],
                    Guid.NewGuid().ToString("N"));
            }
        }
        catch (Exception ex)
        {
            _bubbleRenderer.UpdateAiContent(textBox, $"❌ 请求失败: {ex.Message}");
            aiMessage.IsComplete = true;
        }
        finally
        {
            _isProcessing = false;
        }
    }

    /// <summary>
    /// 刷新聊天显示
    /// </summary>
    public void RefreshChatDisplay()
    {
        _chatPanel.Children.Clear();

        if (_sessionManager.CurrentSession == null)
            return;

        foreach (var message in _sessionManager.CurrentSession.Messages)
        {
            if (message.Role == "user")
            {
                var bubble = _bubbleRenderer.CreateUserBubble(
                    message.Content, message.Timestamp, _scrollViewer.ActualWidth - 100);
                _chatPanel.Children.Add(bubble);
            }
            else
            {
                var (bubble, textBox) = _bubbleRenderer.CreateAiBubble(_scrollViewer.ActualWidth - 100);
                _bubbleRenderer.UpdateAiContent(textBox, message.Content);
                _chatPanel.Children.Add(bubble);
            }
        }

        ScrollToEnd();
    }

    /// <summary>
    /// 清空当前会话
    /// </summary>
    public void ClearCurrentSession()
    {
        if (_sessionManager.CurrentSession != null)
        {
            _sessionManager.ClearSession(_sessionManager.CurrentSession);
            _chatPanel.Children.Clear();
        }
    }

    /// <summary>
    /// 是否正在处理中
    /// </summary>
    public bool IsProcessing => _isProcessing;

    private void OnMessageReceived(object? sender, ChatMessageEventArgs e)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            if (_currentAiTextBox != null)
            {
                _bubbleRenderer.UpdateAiContent(_currentAiTextBox, e.Content);
                ScrollToEnd();
            }

            // 更新会话中的消息内容
            var lastAiMessage = _sessionManager.CurrentSession?.Messages
                .LastOrDefault(m => m.Role == "assistant" && !m.IsComplete);
            if (lastAiMessage != null)
            {
                lastAiMessage.Content = e.Content;
            }
        });
    }

    private void OnResponseCompleted(object? sender, ResponseCompletedEventArgs e)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            _isProcessing = false;
            _currentAiTextBox = null;

            // 标记消息为完成
            var lastAiMessage = _sessionManager.CurrentSession?.Messages
                .LastOrDefault(m => m.Role == "assistant" && !m.IsComplete);
            if (lastAiMessage != null)
            {
                lastAiMessage.IsComplete = true;
            }
        });
    }

    private void OnCurrentSessionChanged(object? sender, ChatSession? session)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            RefreshChatDisplay();
        });
    }

    private void ScrollToEnd()
    {
        _scrollViewer.ScrollToEnd();
    }
}
