using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

namespace EmbeddedGPT.Core.Chat;

/// <summary>
/// 聊天客户端实现 - 基于 SSE 协议
/// </summary>
public class ChatClient : IChatClient
{
    private readonly HttpClient _httpClient;
    private CancellationTokenSource? _requestCts;
    private bool _disposed;

    public event EventHandler<ChatMessageEventArgs>? MessageReceived;
    public event EventHandler<ReferencesEventArgs>? ReferencesReceived;
    public event EventHandler<ChatErrorEventArgs>? ErrorOccurred;
    public event EventHandler<ResponseCompletedEventArgs>? ResponseCompleted;

    public ChatClient()
    {
        _httpClient = new HttpClient();
        _httpClient.Timeout = TimeSpan.FromMinutes(5);
    }

    public async Task SendMessageAsync(
        string message,
        string apiUrl,
        string appKey,
        string sessionId,
        string visitorBizId,
        string requestId,
        string? docId = null,
        DocFileInfo? docFileInfo = null,
        CancellationToken cancellationToken = default)
    {
        _requestCts?.Cancel();
        _requestCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("Accept", "text/event-stream");

            var requestDict = new Dictionary<string, object>
            {
                ["bot_app_key"] = appKey,
                ["session_id"] = sessionId,
                ["visitor_biz_id"] = visitorBizId,
                ["request_id"] = requestId,
                ["content"] = message,
                ["stream"] = "enable",
                ["streaming_throttle"] = 1,
                ["is_debug"] = true,
                ["reply_method"] = 0
            };

            if (!string.IsNullOrEmpty(docId) && docFileInfo != null)
            {
                requestDict["file_infos"] = new List<DocFileInfo> { docFileInfo };
            }

            var json = JsonSerializer.Serialize(requestDict);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(apiUrl, content, _requestCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                throw new Exception($"HTTP 错误：{response.StatusCode}\n{errorContent}");
            }

            using var stream = await response.Content.ReadAsStreamAsync(_requestCts.Token);
            using var reader = new StreamReader(stream, Encoding.UTF8);

            while (!reader.EndOfStream && !_requestCts.Token.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync();
                if (string.IsNullOrWhiteSpace(line)) continue;

                if (line.StartsWith("event:"))
                {
                    var eventType = line.Substring(6).Trim();
                    var dataLine = await reader.ReadLineAsync();

                    if (dataLine?.StartsWith("data:") == true)
                    {
                        var jsonData = dataLine.Substring(5).Trim();
                        await ProcessStreamEvent(eventType, jsonData);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(this, new ChatErrorEventArgs
            {
                Code = -1,
                Message = ex.Message
            });
            throw;
        }
    }

    public Task StopAsync()
    {
        _requestCts?.Cancel();
        return Task.CompletedTask;
    }

    private async Task ProcessStreamEvent(string eventType, string jsonData)
    {
        try
        {
            switch (eventType)
            {
                case "reply":
                    var reply = JsonSerializer.Deserialize<ReplyEvent>(jsonData);
                    if (reply?.Payload != null && !string.IsNullOrEmpty(reply.Payload.Content))
                    {
                        System.Diagnostics.Debug.WriteLine($"[ChatClient] Reply 事件 - Content 长度：{reply.Payload.Content.Length}, IsFinal: {reply.Payload.IsFinal}");
                        
                        // 跳过用户自己发送的消息（echo）
                        if (reply.Payload.IsFromSelf)
                        {
                            System.Diagnostics.Debug.WriteLine("[ChatClient] 跳过 echo 消息");
                            break;
                        }

                        MessageReceived?.Invoke(this, new ChatMessageEventArgs
                        {
                            Content = reply.Payload.Content,
                            IsFinal = reply.Payload.IsFinal,
                            RecordId = reply.Payload.RecordId,
                            SessionId = reply.Payload.SessionId
                        });

                        // 如果是最终消息，触发完成事件
                        if (reply.Payload.IsFinal)
                        {
                            ResponseCompleted?.Invoke(this, new ResponseCompletedEventArgs
                            {
                                RecordId = reply.Payload.RecordId,
                                SessionId = reply.Payload.SessionId
                            });
                        }
                    }
                    break;

                case "error":
                    var error = JsonSerializer.Deserialize<ErrorEvent>(jsonData);
                    ErrorOccurred?.Invoke(this, new ChatErrorEventArgs
                    {
                        Code = error?.Error?.Code ?? -1,
                        Message = error?.Error?.Message ?? "未知错误"
                    });
                    break;

                case "reference":
                    var reference = JsonSerializer.Deserialize<ReferenceEvent>(jsonData);
                    if (reference?.Payload?.References != null && reference.Payload.References.Count > 0)
                    {
                        ReferencesReceived?.Invoke(this, new ReferencesEventArgs
                        {
                            References = reference.Payload.References,
                            RecordId = reference.Payload.RecordId
                        });
                    }
                    break;

                case "token_stat":
                    // 忽略 token 统计事件
                    break;

                default:
                    // 忽略未知事件
                    break;
            }
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(this, new ChatErrorEventArgs
            {
                Code = -1,
                Message = $"流式事件处理异常：{ex.Message}"
            });
        }

        await Task.CompletedTask;
    }

    public void Dispose()
    {
        if (_disposed) return;

        _requestCts?.Cancel();
        _requestCts?.Dispose();
        _httpClient.Dispose();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    #region 内部数据模型
    private class ReplyEvent
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;
        
        [JsonPropertyName("payload")]
        public ReplyPayload Payload { get; set; } = new();
    }

    private class ReplyPayload
    {
        [JsonPropertyName("record_id")]
        public string RecordId { get; set; } = string.Empty;
        
        [JsonPropertyName("session_id")]
        public string SessionId { get; set; } = string.Empty;
        
        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
        
        [JsonPropertyName("is_final")]
        public bool IsFinal { get; set; }
        
        [JsonPropertyName("is_evil")]
        public bool IsEvil { get; set; }
        
        [JsonPropertyName("is_from_self")]
        public bool IsFromSelf { get; set; }
        
        [JsonPropertyName("timestamp")]
        public long Timestamp { get; set; }
        
        [JsonPropertyName("reply_method")]
        public int ReplyMethod { get; set; }
    }

    private class ReferenceEvent
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;
        
        [JsonPropertyName("payload")]
        public ReferencePayload Payload { get; set; } = new();
    }

    private class ReferencePayload
    {
        [JsonPropertyName("record_id")]
        public string RecordId { get; set; } = string.Empty;
        
        [JsonPropertyName("references")]
        public List<ReferenceInfo> References { get; set; } = new();
    }

    private class ErrorEvent
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;
        
        [JsonPropertyName("error")]
        public ErrorDetail Error { get; set; } = new();
    }

    private class ErrorDetail
    {
        [JsonPropertyName("code")]
        public int Code { get; set; }
        
        [JsonPropertyName("message")]
        public string Message { get; set; } = string.Empty;
    }
    #endregion
}
