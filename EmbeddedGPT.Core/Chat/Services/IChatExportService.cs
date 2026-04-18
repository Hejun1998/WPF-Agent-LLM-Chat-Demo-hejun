using EmbeddedGPT.Core.Chat.Models;

namespace EmbeddedGPT.Core.Chat.Services;

/// <summary>
/// 消息导出模型
/// </summary>
public class ExportMessage
{
    public string Role { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTime Timestamp { get; set; }
}

/// <summary>
/// 对话导出服务接口
/// </summary>
public interface IChatExportService
{
    /// <summary>
    /// 导出对话到文件
    /// </summary>
    /// <param name="session">会话</param>
    /// <param name="filePath">文件路径</param>
    void ExportSession(ChatSession session, string filePath);

    /// <summary>
    /// 导出对话到字符串
    /// </summary>
    /// <param name="session">会话</param>
    /// <returns>导出的内容</returns>
    string ExportSessionToString(ChatSession session);

    /// <summary>
    /// 导出消息列表到文件
    /// </summary>
    /// <param name="title">标题</param>
    /// <param name="messages">消息列表</param>
    /// <param name="filePath">文件路径</param>
    void ExportMessages(string title, IEnumerable<ExportMessage> messages, string filePath);

    /// <summary>
    /// 导出消息列表到字符串
    /// </summary>
    /// <param name="title">标题</param>
    /// <param name="messages">消息列表</param>
    /// <returns>导出的内容</returns>
    string ExportMessagesToString(string title, IEnumerable<ExportMessage> messages);
}
