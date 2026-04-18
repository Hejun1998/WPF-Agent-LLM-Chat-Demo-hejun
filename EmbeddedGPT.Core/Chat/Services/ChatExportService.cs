using EmbeddedGPT.Core.Chat.Models;
using System.IO;
using System.Text;

namespace EmbeddedGPT.Core.Chat.Services;

/// <summary>
/// 对话导出服务实现
/// </summary>
public class ChatExportService : IChatExportService
{
    /// <summary>
    /// 导出对话到文件
    /// </summary>
    public void ExportSession(ChatSession session, string filePath)
    {
        var exportMessages = session.Messages.Select(m => new ExportMessage
        {
            Role = m.Role,
            Content = m.Content,
            Timestamp = m.Timestamp
        });
        var content = ExportMessagesToString(session.DisplayTitle, exportMessages);
        File.WriteAllText(filePath, content, Encoding.UTF8);
    }

    /// <summary>
    /// 导出对话到字符串
    /// </summary>
    public string ExportSessionToString(ChatSession session)
    {
        var exportMessages = session.Messages.Select(m => new ExportMessage
        {
            Role = m.Role,
            Content = m.Content,
            Timestamp = m.Timestamp
        });
        return ExportMessagesToString(session.DisplayTitle, exportMessages);
    }

    /// <summary>
    /// 导出消息列表到文件
    /// </summary>
    public void ExportMessages(string title, IEnumerable<ExportMessage> messages, string filePath)
    {
        var content = ExportMessagesToString(title, messages);
        File.WriteAllText(filePath, content, Encoding.UTF8);
    }

    /// <summary>
    /// 导出消息列表到字符串（Markdown格式）
    /// </summary>
    public string ExportMessagesToString(string title, IEnumerable<ExportMessage> messages)
    {
        var sb = new StringBuilder();

        // 标题
        sb.AppendLine($"# {title}");
        sb.AppendLine();

        // 导出信息
        sb.AppendLine($"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();

        // 消息内容
        foreach (var message in messages)
        {
            var role = message.Role?.ToLower() switch
            {
                "user" => "用户",
                "assistant" => "AI",
                "system" => "系统",
                _ => message.Role ?? "未知"
            };

            sb.AppendLine($"## {role} ({message.Timestamp:HH:mm:ss})");
            sb.AppendLine();
            sb.AppendLine(message.Content);
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
        }

        return sb.ToString();
    }
}
