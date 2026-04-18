using System.Collections.ObjectModel;

namespace EmbeddedGPT.Core.Chat.Models;

/// <summary>
/// 聊天会话
/// </summary>
public class ChatSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = "新会话";
    public DateTime CreateTime { get; set; } = DateTime.Now;
    public ObservableCollection<ChatMessage> Messages { get; set; } = new ObservableCollection<ChatMessage>();

    /// <summary>
    /// 获取会话的显示标题（如果标题为空则返回默认标题）
    /// </summary>
    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? "新会话" : Title;
}

/// <summary>
/// 聊天消息
/// </summary>
public class ChatMessage
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Role { get; set; } = "user"; // user 或 assistant
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public bool IsComplete { get; set; } = true; // 消息是否完整接收
}
