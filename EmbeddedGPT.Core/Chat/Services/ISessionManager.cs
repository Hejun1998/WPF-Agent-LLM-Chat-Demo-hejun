using EmbeddedGPT.Core.Chat.Models;

namespace EmbeddedGPT.Core.Chat.Services;

/// <summary>
/// 会话管理服务接口
/// </summary>
public interface ISessionManager
{
    /// <summary>
    /// 所有会话
    /// </summary>
    IEnumerable<ChatSession> Sessions { get; }

    /// <summary>
    /// 当前会话
    /// </summary>
    ChatSession? CurrentSession { get; }

    /// <summary>
    /// 当前会话变更事件
    /// </summary>
    event EventHandler<ChatSession?>? CurrentSessionChanged;

    /// <summary>
    /// 会话列表变更事件
    /// </summary>
    event EventHandler? SessionsChanged;

    /// <summary>
    /// 创建新会话
    /// </summary>
    ChatSession CreateSession(string? title = null);

    /// <summary>
    /// 切换到指定会话
    /// </summary>
    void SwitchToSession(ChatSession session);

    /// <summary>
    /// 删除会话
    /// </summary>
    bool DeleteSession(ChatSession session);

    /// <summary>
    /// 重命名会话
    /// </summary>
    void RenameSession(ChatSession session, string newTitle);

    /// <summary>
    /// 导出会话
    /// </summary>
    void ExportSession(ChatSession session, string filePath);

    /// <summary>
    /// 清空会话消息
    /// </summary>
    void ClearSession(ChatSession session);

    /// <summary>
    /// 添加消息到当前会话
    /// </summary>
    ChatMessage AddMessage(string role, string content);

    /// <summary>
    /// 更新消息内容（用于流式更新）
    /// </summary>
    void UpdateMessageContent(string messageId, string content);
}
