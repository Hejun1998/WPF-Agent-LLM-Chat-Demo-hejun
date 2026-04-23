using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using EmbeddedGPT.Core.Helpers;

namespace EmbeddedGPT.Core.Chat;

/// <summary>
/// MaaS 智能体客户端 - 专门用于腾讯内网 MaaS 平台
/// 完全独立实现，不影响现有 ChatClient（腾讯云 LKE）
///
/// API 文档要求：
/// 1. 两步认证：先获取 Token，再调用智能体接口
/// 2. 请求格式：{ agentId, query, user }
/// 3. 响应格式：SSE 纯 data: 格式，无 event: 标签
/// </summary>
public class MaasAgentClient : IChatClient
{
    private readonly HttpClient _httpClient;
    private readonly HttpClient _authHttpClient;
    private CancellationTokenSource? _requestCts;
    private bool _disposed;
    private string? _cachedToken;
    private DateTime _tokenExpireTime;

    // 认证配置
    private string _authEndpoint = "";
    private string _username = "";
    private string _password = "";
    private string _domain = "LOCAL";
    private string _tenantId = "bco-ai";

    public event EventHandler<ChatMessageEventArgs>? MessageReceived;
    public event EventHandler<ReferencesEventArgs>? ReferencesReceived;
    public event EventHandler<ChatErrorEventArgs>? ErrorOccurred;
    public event EventHandler<ResponseCompletedEventArgs>? ResponseCompleted;

    public MaasAgentClient()
    {
        _httpClient = new HttpClient();
        _httpClient.Timeout = TimeSpan.FromMinutes(5);

        _authHttpClient = new HttpClient();
        _authHttpClient.Timeout = TimeSpan.FromSeconds(30);
    }

    /// <summary>
    /// 设置认证信息（在调用前配置）
    /// </summary>
    public void SetAuthInfo(string authEndpoint, string username, string password, string domain = "LOCAL", string tenantId = "bco-ai")
    {
        _authEndpoint = authEndpoint;
        _username = username;
        _password = password;
        _domain = domain;
        _tenantId = tenantId;

        FileLogger.Info($"设置认证信息：Endpoint={authEndpoint}, Username={username}, Domain={domain}, TenantId={tenantId}");
        FileLogger.Info($"  - Password 长度: {password?.Length ?? 0}");
        FileLogger.Info($"  - Password 是否为空: {string.IsNullOrEmpty(password)}");
    }

    /// <summary>
    /// 发送消息到 MaaS 智能体
    /// 注意：此客户端期望 apiUrl 已经是完整的智能体接口地址
    /// appKey 参数在这里实际是 agentId（由 UnifiedChatService 传递）
    /// </summary>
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
        var agentId = appKey;

        FileLogger.Info("========================================");
        FileLogger.Info("=== MaaS 对话开始 ===");
        FileLogger.Info($"时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        FileLogger.Info($"AgentId: {agentId}");
        FileLogger.Info($"API URL: {apiUrl}");
        FileLogger.Info($"消息内容: {message}");
        FileLogger.Info($"SessionId: {sessionId}");
        FileLogger.Info($"认证端点: {_authEndpoint}");
        FileLogger.Info($"用户名: {_username}");
        FileLogger.Info("========================================");

        _requestCts?.Cancel();
        _requestCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("Accept", "text/event-stream");

            // 第一步：获取 Token（如果需要）
            string token = "";
            if (!string.IsNullOrEmpty(_authEndpoint) && !string.IsNullOrEmpty(_username) && !string.IsNullOrEmpty(_password))
            {
                FileLogger.Info("[步骤1] 开始获取 Token...");
                token = await GetTokenAsync();
                FileLogger.Info($"[步骤1] 获取 Token 成功，Token 长度: {token.Length}");
            }
            else
            {
                FileLogger.Warn("[步骤1] 跳过认证（缺少认证信息）");
            }

            // 第二步:构建并发送请求(根据 URL 类型选择格式)
            FileLogger.Info("[步骤2] 构建请求体...");

            // 判断是 OpenAI 兼容接口还是智能体路由接口
            bool isOpenAIFormat = apiUrl.Contains("/v1/chat/completions") ||
                                  Regex.IsMatch(apiUrl, @"/gateway/\d+/[^/]+/v1/chat/completions");

            object requestBody;

            if (isOpenAIFormat)
            {
                // OpenAI 兼容格式
                FileLogger.Info("[步骤2] 使用 OpenAI 兼容格式");

                // 从 apiUrl 中提取 model 名称
                string modelName = ExtractModelName(apiUrl) ?? agentId;
                FileLogger.Info($"[步骤2] 提取的 Model 名称: {modelName}");

                requestBody = new
                {
                    model = modelName,
                    messages = new[]
                    {
                        new { role = "user", content = message }
                    },
                    stream = true
                };
            }
            else
            {
                // 智能体路由格式（原有格式）
                FileLogger.Info("[步骤2] 使用智能体路由格式");
                FileLogger.Info($"[步骤2] AgentId: {agentId}");

                requestBody = new
                {
                    agentId = agentId,
                    query = message,
                    user = new { username = "", mail = "" }
                };
            }

            var json = JsonSerializer.Serialize(requestBody, new JsonSerializerOptions { WriteIndented = false });
            FileLogger.Info($"[步骤2] 请求体 JSON: {json}");
            FileLogger.Info($"[步骤2] 请求体长度: {json.Length} 字符");

            var content = new StringContent(json, Encoding.UTF8, "application/json");

            // 如果有 Token，添加到请求头
            if (!string.IsNullOrEmpty(token))
            {
                _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
                FileLogger.Info("[步骤2] 已添加 Authorization 请求头");
            }

            FileLogger.Info($"[步骤2] 发送 POST 请求到: {apiUrl}");
            FileLogger.Info("[步骤2] 等待响应...");

            var response = await _httpClient.PostAsync(apiUrl, content, _requestCts.Token);

            FileLogger.Info($"[步骤2] 收到响应，HTTP 状态码: {(int)response.StatusCode} {response.StatusCode}");
            FileLogger.Info($"[步骤2] 响应内容类型: {response.Content.Headers.ContentType?.MediaType}");

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                FileLogger.Error($"[步骤2] HTTP 错误详情:");
                FileLogger.Error($"  - 状态码: {response.StatusCode}");
                FileLogger.Error($"  - 错误内容: {errorContent}");
                FileLogger.Error($"  - 请求 URL: {apiUrl}");
                FileLogger.Error($"  - 请求体: {json}");

                throw new Exception($"MaaS HTTP 错误：{response.StatusCode}\n{errorContent}");
            }

            // 第三步：处理 SSE 响应
            FileLogger.Info("[步骤3] 开始读取 SSE 流式响应...");

            using var stream = await response.Content.ReadAsStreamAsync(_requestCts.Token);
            using var reader = new StreamReader(stream, Encoding.UTF8);

            string? conversationId = null;
            int messageCount = 0;
            int totalChars = 0;
            int lineNumber = 0;

            FileLogger.Info("[步骤3] 进入流式读取循环...");

            while (!reader.EndOfStream && !_requestCts.Token.IsCancellationRequested)
            {
                lineNumber++;
                var line = await reader.ReadLineAsync();

                if (lineNumber <= 5 || lineNumber % 10 == 0)
                {
                    FileLogger.Debug($"[步骤3] 行 {lineNumber}: {(line?.Length > 100 ? line.Substring(0, 100) + "..." : line)}");
                }

                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                if (line.StartsWith("data:"))
                {
                    var data = line.Substring(5).Trim();

                    if (string.IsNullOrEmpty(data))
                    {
                        continue;
                    }

                    if (data == "[DONE]")
                    {
                        FileLogger.Info("[步骤3] 收到 [DONE] 标记，对话正常结束");
                        break;
                    }

                    var preview = data.Length > 100 ? data.Substring(0, 100) + "..." : data;
                    FileLogger.Debug($"[步骤3] 解析数据: {preview}");

                    var maasData = ProcessMaaSStreamDataSync(data, ref conversationId);
                    messageCount++;

                    if (maasData != null && !string.IsNullOrEmpty(maasData.Message))
                    {
                        totalChars += maasData.Message.Length;
                    }

                    if (maasData?.Finished == true)
                    {
                        FileLogger.Info($"[步骤3] 对话完成标志");
                        break;
                    }
                }
                else
                {
                    FileLogger.Debug($"[步骤3] 非 data: 行: {line}");
                }
            }

            FileLogger.Info("========================================");
            FileLogger.Info("=== MaaS 对话结束 ===");
            FileLogger.Info($"总行数: {lineNumber}");
            FileLogger.Info($"消息条数: {messageCount}");
            FileLogger.Info($"总字符数: {totalChars}");
            FileLogger.Info($"ConversationId: {conversationId}");
            FileLogger.Info("========================================");
        }
        catch (OperationCanceledException)
        {
            FileLogger.Info("[取消] 请求被用户取消");
            throw;
        }
        catch (HttpRequestException ex)
        {
            FileLogger.Error("[异常] 网络请求异常");
            FileLogger.Error($"  - 异常类型: {ex.GetType().Name}");
            FileLogger.Error($"  - 消息: {ex.Message}");
            FileLogger.Error($"  - 内部异常: {ex.InnerException?.Message}");
            FileLogger.Error($"  - 堆栈: {ex.StackTrace}");

            ErrorOccurred?.Invoke(this, new ChatErrorEventArgs
            {
                Code = -1,
                Message = $"MaaS 网络异常：{ex.Message}"
            });
            throw;
        }
        catch (Exception ex)
        {
            FileLogger.Error("[异常] 未知异常");
            FileLogger.Error($"  - 异常类型: {ex.GetType().Name}");
            FileLogger.Error($"  - 消息: {ex.Message}");
            FileLogger.Error($"  - 堆栈: {ex.StackTrace}");

            ErrorOccurred?.Invoke(this, new ChatErrorEventArgs
            {
                Code = -1,
                Message = $"MaaS 客户端异常：{ex.Message}"
            });
            throw;
        }
    }

    /// <summary>
    /// 第一步认证：获取 Token
    /// </summary>
    private async Task<string> GetTokenAsync()
    {
        // 检查缓存的 Token 是否还有效
        if (!string.IsNullOrEmpty(_cachedToken) && DateTime.Now < _tokenExpireTime)
        {
            FileLogger.Debug("使用缓存的 Token");
            return _cachedToken;
        }

        FileLogger.Info($"认证端点: {_authEndpoint}");
        FileLogger.Info($"用户名: {_username}");
        FileLogger.Info($"域: {_domain}");
        FileLogger.Info($"租户: {_tenantId}");

        var formData = new Dictionary<string, string>
        {
            ["username"] = _username,
            ["password"] = _password,
            ["domain"] = _domain,
            ["tenantId"] = _tenantId
        };

        var encodedData = string.Join("&", formData.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        FileLogger.Debug($"表单数据: username={_username}, password=***, domain={_domain}, tenantId={_tenantId}");

        var content = new StringContent(encodedData, Encoding.UTF8, "application/x-www-form-urlencoded");

        FileLogger.Info($"发送认证请求到: {_authEndpoint}");
        var response = await _authHttpClient.PostAsync(_authEndpoint, content);

        var responseJson = await response.Content.ReadAsStringAsync();
        FileLogger.Info($"认证响应状态: {(int)response.StatusCode} {response.StatusCode}");
        FileLogger.Debug($"认证响应内容: {responseJson}");

        if (!response.IsSuccessStatusCode)
        {
            FileLogger.Error($"认证失败: {responseJson}");
            throw new Exception($"认证失败：{response.StatusCode}\n{responseJson}");
        }

        // 【修复】解析响应，先检查是否有错误
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;

        // 检查是否有错误码（如 code: 999）
        if (root.TryGetProperty("code", out var codeProp))
        {
            int code = codeProp.GetInt32();
            if (code != 0 && code != 200)  // 非成功状态码
            {
                string msg = "";
                if (root.TryGetProperty("msg", out var msgProp))
                {
                    msg = msgProp.GetString() ?? "未知错误";
                }
                
                FileLogger.Error($"认证失败 - Code: {code}, Message: {msg}");
                throw new Exception($"认证失败：{msg} (Code: {code})");
            }
        }

        string token = "";

        // 尝试多种可能的路径
        if (root.TryGetProperty("token", out var tokenProp))
        {
            token = tokenProp.GetString() ?? "";
        }
        else if (root.TryGetProperty("data", out var dataProp))
        {
            // 【修复】检查 data 是否为 null
            if (dataProp.ValueKind == JsonValueKind.Null)
            {
                FileLogger.Error("认证失败：返回的 data 为 null");
                throw new Exception("认证失败：服务器返回空数据，请检查用户名和密码是否正确");
            }
            
            // 尝试 data.token
            if (dataProp.TryGetProperty("token", out var dataToken))
            {
                token = dataToken.GetString() ?? "";
            }
            // 尝试 data.access_token
            else if (dataProp.TryGetProperty("access_token", out var dataAccessToken))
            {
                token = dataAccessToken.GetString() ?? "";
            }
            // 尝试 data["access token"]（带空格的情况）
            else if (dataProp.TryGetProperty("access token", out var dataAccessTokenWithSpace))
            {
                token = dataAccessTokenWithSpace.GetString() ?? "";
            }
        }
        else if (root.TryGetProperty("access_token", out var accessTokenProp))
        {
            token = accessTokenProp.GetString() ?? "";
        }
        // 尝试根级别的 "access token"（带空格）
        else if (root.TryGetProperty("access token", out var accessTokenWithSpaceProp))
        {
            token = accessTokenWithSpaceProp.GetString() ?? "";
        }
        else
        {
            FileLogger.Error($"无法从响应中提取 Token，响应内容: {responseJson}");
            throw new Exception($"无法解析 Token，响应: {responseJson}");
        }

        if (string.IsNullOrEmpty(token))
        {
            FileLogger.Error($"Token 为空，响应内容: {responseJson}");
            throw new Exception("获取的 Token 为空");
        }

        // 缓存 Token（假设有效期 1 小时）
        _cachedToken = token;
        _tokenExpireTime = DateTime.Now.AddHours(1);

        FileLogger.Info($"Token 获取成功，长度: {token.Length}，缓存至: {_tokenExpireTime}");
        return token;
    }

    /// <summary>
    /// 从 API URL 中提取模型名称
    /// 例如:http://maas.teg.cn/gateway/1/ms-qwen3-30b-a3b-instruct-2507/v1/chat/completions
    /// 提取出:ms-qwen3-30b-a3b-instruct-2507
    /// </summary>
    private string? ExtractModelName(string apiUrl)
    {
        try
        {
            // 尝试匹配 /gateway/{version}/{model-name}/v1/chat/completions 格式
            var match = Regex.Match(apiUrl, @"/gateway/\d+/([^/]+)/v1/chat/completions");
            if (match.Success && match.Groups.Count > 1)
            {
                return match.Groups[1].Value;
            }

            // 如果无法提取,返回 null
            return null;
        }
        catch (Exception ex)
        {
            FileLogger.Warn($"提取 Model 名称失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 处理 MaaS 流式数据（同步方法，避免 async+ref 编译错误）
    /// 格式：{"conversation_id":"...","finished":false,"message":"...","type":"text"}
    /// </summary>
    private MaasStreamData? ProcessMaaSStreamDataSync(string jsonData, ref string? conversationId)
    {
        try
        {
            var maasData = JsonSerializer.Deserialize<MaasStreamData>(jsonData);

            if (maasData == null)
            {
                FileLogger.Debug($"JSON 解析结果为 null，原始数据: {jsonData}");
                return null;
            }

            // 保存 conversation_id
            if (!string.IsNullOrEmpty(maasData.ConversationId))
            {
                conversationId = maasData.ConversationId;
                FileLogger.Debug($"ConversationId: {conversationId}");
            }

            // 只处理 text 类型的消息
            if (maasData.Type != "text")
            {
                FileLogger.Debug($"跳过非 text 类型: {maasData.Type}");
                return maasData;
            }

            // 如果有消息内容，触发 MessageReceived 事件
            if (!string.IsNullOrEmpty(maasData.Message))
            {
                var preview = maasData.Message.Length > 50 ? maasData.Message.Substring(0, 50) + "..." : maasData.Message;
                FileLogger.Debug($"消息片段: {preview} (长度: {maasData.Message.Length}, Finished: {maasData.Finished})");

                MessageReceived?.Invoke(this, new ChatMessageEventArgs
                {
                    Content = maasData.Message,
                    IsFinal = maasData.Finished,
                    SessionId = conversationId ?? "",
                    RecordId = conversationId ?? ""
                });
            }

            // 如果是最后一条消息，触发 ResponseCompleted 事件
            if (maasData.Finished)
            {
                FileLogger.Info($"对话完成，ConversationId: {conversationId}");

                ResponseCompleted?.Invoke(this, new ResponseCompletedEventArgs
                {
                    SessionId = conversationId ?? "",
                    RecordId = conversationId ?? ""
                });
            }

            return maasData;
        }
        catch (Exception ex)
        {
            FileLogger.Error($"流式数据处理异常: {ex.Message}");
            FileLogger.Error($"原始数据: {jsonData}");
            FileLogger.Error($"堆栈: {ex.StackTrace}");

            ErrorOccurred?.Invoke(this, new ChatErrorEventArgs
            {
                Code = -1,
                Message = $"MaaS 流式数据处理异常：{ex.Message}"
            });
            return null;
        }
    }

    /// <summary>
    /// 停止当前请求
    /// </summary>
    public Task StopAsync()
    {
        _requestCts?.Cancel();
        return Task.CompletedTask;
    }

    /// <summary>
    /// 释放资源
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;

        _requestCts?.Cancel();
        _requestCts?.Dispose();
        _httpClient.Dispose();
        _authHttpClient.Dispose();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    #region MaaS 数据模型

    /// <summary>
    /// MaaS 流式响应数据模型
    /// 对应格式：{"conversation_id":"...","finished":false,"message":"...","type":"text"}
    /// </summary>
    private class MaasStreamData
    {
        [JsonPropertyName("conversation_id")]
        public string ConversationId { get; set; } = "";

        [JsonPropertyName("message")]
        public string Message { get; set; } = "";

        [JsonPropertyName("finished")]
        public bool Finished { get; set; }

        [JsonPropertyName("type")]
        public string Type { get; set; } = "text";
    }

    #endregion
}