using EmbeddedGPT.Core.Chat.Models;
using System.Collections.ObjectModel;
using System.IO;

namespace EmbeddedGPT.Core.Chat.Services;

/// <summary>
/// 会话管理服务实现
/// </summary>
public class SessionManager : ISessionManager
{
    private readonly ObservableCollection<ChatSession> _sessions = new();
    private ChatSession? _currentSession;
    private int _sessionCounter = 1;

    public IEnumerable<ChatSession> Sessions => _sessions;
    public ChatSession? CurrentSession => _currentSession;

    public event EventHandler<ChatSession?>? CurrentSessionChanged;
    public event EventHandler? SessionsChanged;

    public ChatSession CreateSession(string? title = null)
    {
        var session = new ChatSession
        {
            Title = title ?? $"会话 {_sessionCounter++}"
        };
        _sessions.Add(session);
        SessionsChanged?.Invoke(this, EventArgs.Empty);
        return session;
    }

    public void SwitchToSession(ChatSession session)
    {
        if (_sessions.Contains(session))
        {
            _currentSession = session;
            CurrentSessionChanged?.Invoke(this, session);
        }
    }

    public bool DeleteSession(ChatSession session)
    {
        if (_sessions.Count <= 1)
        {
            return false; // 至少保留一个会话
        }

        _sessions.Remove(session);

        if (_currentSession == session)
        {
            _currentSession = _sessions.FirstOrDefault();
            CurrentSessionChanged?.Invoke(this, _currentSession);
        }

        SessionsChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void RenameSession(ChatSession session, string newTitle)
    {
        if (_sessions.Contains(session))
        {
            session.Title = newTitle;
            SessionsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ExportSession(ChatSession session, string filePath)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"# {session.DisplayTitle}");
        sb.AppendLine($"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();

        foreach (var message in session.Messages)
        {
            var role = message.Role == "user" ? "用户" : "AI";
            sb.AppendLine($"## {role} ({message.Timestamp:HH:mm:ss})");
            sb.AppendLine(message.Content);
            sb.AppendLine();
        }

        File.WriteAllText(filePath, sb.ToString());
    }

    public void ClearSession(ChatSession session)
    {
        session.Messages.Clear();
        SessionsChanged?.Invoke(this, EventArgs.Empty);
    }

    public ChatMessage AddMessage(string role, string content)
    {
        if (_currentSession == null)
        {
            throw new InvalidOperationException("没有活动的会话");
        }

        var message = new ChatMessage
        {
            Role = role,
            Content = content
        };

        _currentSession.Messages.Add(message);
        return message;
    }

    public void UpdateMessageContent(string messageId, string content)
    {
        var message = _currentSession?.Messages.FirstOrDefault(m => m.Id == messageId);
        if (message != null)
        {
            message.Content = content;
        }
    }
}
