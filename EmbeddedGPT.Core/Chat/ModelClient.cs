using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using EmbeddedGPT.Core.Chat.Models;

namespace EmbeddedGPT.Core.Chat;

/// <summary>
/// 模型对话客户端实现 - 支持 OpenAI 兼容的 API 格式
/// </summary>
public class ModelClient : IModelClient
{
    private readonly HttpClient _httpClient;
    private CancellationTokenSource? _requestCts;
    private bool _disposed;

    public event EventHandler<ChatMessageEventArgs>? MessageReceived;
    public event EventHandler<ChatErrorEventArgs>? ErrorOccurred;
    public event EventHandler<ResponseCompletedEventArgs>? ResponseCompleted;

    public ModelClient()
    {
        _httpClient = new HttpClient();
        _httpClient.Timeout = TimeSpan.FromMinutes(5);
    }

    public async Task SendMessageAsync(
        string message,
        string apiUrl,
        string apiKey,
        string modelName,
        List<ChatMessage>? conversationHistory = null,
        CancellationToken cancellationToken = default)
    {
        _requestCts?.Cancel();
        _requestCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            _httpClient.DefaultRequestHeaders.Clear();
            
            // 只有在有 API Key 时才添加 Authorization 头
            if (!string.IsNullOrEmpty(apiKey))
            {
                _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");
            }
            
            _httpClient.DefaultRequestHeaders.Add("Accept", "text/event-stream");

            var messages = new List<object>();

            if (conversationHistory != null && conversationHistory.Count > 0)
            {
                foreach (var chatMessage in conversationHistory)
                {
                    messages.Add(new
                    {
                        role = chatMessage.Role,
                        content = chatMessage.Content
                    });
                }
            }

            messages.Add(new
            {
                role = "user",
                content = message
            });

            var requestBody = new
            {
                model = modelName,
                messages = messages,
                stream = true,
                temperature = 0.7,
                max_tokens = 4096
            };

            var json = JsonSerializer.Serialize(requestBody);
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

                if (line.StartsWith("data: "))
                {
                    var data = line.Substring(6).Trim();

                    if (data == "[DONE]")
                    {
                        ResponseCompleted?.Invoke(this, new ResponseCompletedEventArgs
                        {
                            RecordId = "",
                            SessionId = ""
                        });
                        break;
                    }

                    await ProcessStreamData(data);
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

    private async Task ProcessStreamData(string jsonData)
    {
        try
        {
            var response = JsonSerializer.Deserialize<StreamResponse>(jsonData);
            
            if (response?.Choices != null && response.Choices.Count > 0)
            {
                var choice = response.Choices[0];
                
                if (choice.Delta?.Content != null)
                {
                    // 发送增量内容（不是累加）
                    var deltaContent = choice.Delta.Content;
                    
                    System.Diagnostics.Debug.WriteLine($"[ModelClient] Chunk - 收到：{deltaContent.Length}字符");
                    
                    // 发送增量内容
                    MessageReceived?.Invoke(this, new ChatMessageEventArgs
                    {
                        Content = deltaContent,  // 发送增量，不是累加
                        IsFinal = choice.FinishReason == "stop",
                        RecordId = "",
                        SessionId = ""
                    });

                    if (choice.FinishReason == "stop")
                    {
                        ResponseCompleted?.Invoke(this, new ResponseCompletedEventArgs
                        {
                            RecordId = "",
                            SessionId = ""
                        });
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(this, new ChatErrorEventArgs
            {
                Code = -1,
                Message = $"流式数据处理异常：{ex.Message}"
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
    private class StreamResponse
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;
        
        [JsonPropertyName("object")]
        public string Object { get; set; } = string.Empty;
        
        [JsonPropertyName("created")]
        public long Created { get; set; }
        
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;
        
        [JsonPropertyName("choices")]
        public List<StreamChoice> Choices { get; set; } = new();
    }

    private class StreamChoice
    {
        [JsonPropertyName("index")]
        public int Index { get; set; }
        
        [JsonPropertyName("delta")]
        public StreamDelta? Delta { get; set; }
        
        [JsonPropertyName("finish_reason")]
        public string FinishReason { get; set; } = string.Empty;
    }

    private class StreamDelta
    {
        [JsonPropertyName("role")]
        public string? Role { get; set; }
        
        [JsonPropertyName("content")]
        public string? Content { get; set; }
    }
    #endregion
}