namespace EmbeddedGPT.Core.Chat;

/// <summary>
/// 聊天客户端接口
/// </summary>
public interface IChatClient : IDisposable
{
    /// <summary>
    /// 收到 AI 回复消息事件
    /// </summary>
    event EventHandler<ChatMessageEventArgs> MessageReceived;
    
    /// <summary>
    /// 收到引用资料事件
    /// </summary>
    event EventHandler<ReferencesEventArgs> ReferencesReceived;
    
    /// <summary>
    /// 发生错误事件
    /// </summary>
    event EventHandler<ChatErrorEventArgs> ErrorOccurred;
    
    /// <summary>
    /// 响应完成事件
    /// </summary>
    event EventHandler<ResponseCompletedEventArgs> ResponseCompleted;
    
    /// <summary>
    /// 发送聊天消息
    /// </summary>
    Task SendMessageAsync(
        string message,
        string apiUrl,
        string appKey,
        string sessionId,
        string visitorBizId,
        string requestId,
        string? docId = null,
        DocFileInfo? docFileInfo = null,
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 停止当前请求
    /// </summary>
    Task StopAsync();
}
