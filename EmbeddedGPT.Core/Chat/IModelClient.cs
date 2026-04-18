using System.Threading;
using System.Threading.Tasks;
using EmbeddedGPT.Core.Chat.Models;

namespace EmbeddedGPT.Core.Chat;

/// <summary>
/// 模型对话客户端接口
/// </summary>
public interface IModelClient : IDisposable
{
    /// <summary>
    /// 收到 AI 回复消息事件
    /// </summary>
    event EventHandler<ChatMessageEventArgs> MessageReceived;
    
    /// <summary>
    /// 发生错误事件
    /// </summary>
    event EventHandler<ChatErrorEventArgs> ErrorOccurred;
    
    /// <summary>
    /// 响应完成事件
    /// </summary>
    event EventHandler<ResponseCompletedEventArgs> ResponseCompleted;
    
    /// <summary>
    /// 发送聊天消息到模型
    /// </summary>
    Task SendMessageAsync(
        string message,
        string apiUrl,
        string apiKey,
        string modelName,
        List<ChatMessage>? conversationHistory = null,
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 停止当前请求
    /// </summary>
    Task StopAsync();
}