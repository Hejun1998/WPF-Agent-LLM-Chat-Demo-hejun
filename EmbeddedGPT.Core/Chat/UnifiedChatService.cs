using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using EmbeddedGPT.Core.Chat.Models;
using EmbeddedGPT.Core.Configuration;

namespace EmbeddedGPT.Core.Chat;

/// <summary>
/// 统一的聊天服务 - 自动路由到智能体或模型
/// </summary>
public class UnifiedChatService : IDisposable
{
    private readonly IAgentConfigService _configService;
    private readonly IChatClient _agentClient;
    private readonly IChatClient _maasAgentClient;
    private readonly IModelClient _modelClient;
    private bool _disposed;

    // 【新增】模型对话内容累加器 - 在 Service 层统一处理流式
    private StringBuilder _modelContentBuilder = new();

    /// <summary>
    /// 收到 AI 回复消息事件
    /// </summary>
    public event EventHandler<ChatMessageEventArgs>? MessageReceived;
    
    /// <summary>
    /// 收到引用资料事件（仅智能体支持）
    /// </summary>
    public event EventHandler<ReferencesEventArgs>? ReferencesReceived;
    
    /// <summary>
    /// 发生错误事件
    /// </summary>
    public event EventHandler<ChatErrorEventArgs>? ErrorOccurred;
    
    /// <summary>
    /// 响应完成事件
    /// </summary>
    public event EventHandler<ResponseCompletedEventArgs>? ResponseCompleted;

    public UnifiedChatService(IAgentConfigService configService)
    {
        _configService = configService;
        _agentClient = new ChatClient();
        _maasAgentClient = new MaasAgentClient();
        _modelClient = new ModelClient();

        SubscribeToAgentEvents();
        SubscribeToModelEvents();
        SubscribeToMaasAgentEvents();
    }

    private void SubscribeToAgentEvents()
    {
        _agentClient.MessageReceived += (s, e) =>
        {
            // 智能体：直接转发完整内容（已经是累加的）
            MessageReceived?.Invoke(s, e);
        };
        _agentClient.ReferencesReceived += (s, e) => ReferencesReceived?.Invoke(s, e);
        _agentClient.ErrorOccurred += (s, e) => ErrorOccurred?.Invoke(s, e);
        _agentClient.ResponseCompleted += (s, e) => ResponseCompleted?.Invoke(s, e);
    }

    private void SubscribeToModelEvents()
    {
        _modelClient.MessageReceived += (s, e) =>
        {
            // 【关键】模型：在 Service 层累加增量内容，对外发送完整内容
            _modelContentBuilder.Append(e.Content);

            System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] Model 增量：{e.Content.Length}字符，累计：{_modelContentBuilder.Length}字符");

            // 发送累加后的完整内容（和智能体保持一致的行为）
            MessageReceived?.Invoke(this, new ChatMessageEventArgs
            {
                Content = _modelContentBuilder.ToString(),
                IsFinal = e.IsFinal,
                RecordId = e.RecordId,
                SessionId = e.SessionId
            });

            System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] 已转发完整内容：{_modelContentBuilder.Length}字符");
        };
        _modelClient.ErrorOccurred += (s, e) =>
        {
            System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] 收到 Model 的 ErrorOccurred 事件");
            ErrorOccurred?.Invoke(s, e);
        };
        _modelClient.ResponseCompleted += (s, e) =>
        {
            System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] 收到 Model 的 ResponseCompleted 事件");

            // 【重要】完成后清空累加器，为下次对话做准备
            _modelContentBuilder.Clear();

            ResponseCompleted?.Invoke(s, e);
        };
    }

    /// <summary>
    /// 订阅 MaaS 客户端事件
    /// </summary>
    private void SubscribeToMaasAgentEvents()
    {
        _maasAgentClient.MessageReceived += (s, e) => 
        {
            // MaaS 平台：在 Service 层累加增量内容，对外发送完整内容
            _modelContentBuilder.Append(e.Content);
            
            System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] MaaS 增量：{e.Content.Length}字符，累计：{_modelContentBuilder.Length}字符");
            
            // 发送累加后的完整内容（和智能体保持一致的行为）
            MessageReceived?.Invoke(this, new ChatMessageEventArgs
            {
                Content = _modelContentBuilder.ToString(),
                IsFinal = e.IsFinal,
                RecordId = e.RecordId,
                SessionId = e.SessionId
            });
            
            System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] 已转发 MaaS 完整内容：{_modelContentBuilder.Length}字符");
        };
        _maasAgentClient.ErrorOccurred += (s, e) => 
        {
            System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] 收到 MaaS 的 ErrorOccurred 事件");
            ErrorOccurred?.Invoke(s, e);
        };
        _maasAgentClient.ResponseCompleted += (s, e) => 
        {
            System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] 收到 MaaS 的 ResponseCompleted 事件");
            
            // 完成后清空累加器
            _modelContentBuilder.Clear();
            
            ResponseCompleted?.Invoke(s, e);
        };
    }

    /// <summary>
    /// 发送消息 - 自动路由到智能体或模型
    /// </summary>
    public async Task SendMessageAsync(
        string message,
        string sessionId,
        string visitorBizId,
        string requestId,
        List<ChatMessage>? conversationHistory = null,
        string? docId = null,
        DocFileInfo? docFileInfo = null,
        CancellationToken cancellationToken = default)
    {
        var config = _configService.GetConfiguration();
        var modelsConfig = _configService.GetModelsConfiguration();

        if (!string.IsNullOrEmpty(config.CurrentPlatform) && !string.IsNullOrEmpty(config.CurrentAgent))
        {
            await SendToAgentAsync(message, sessionId, visitorBizId, requestId, docId, docFileInfo, cancellationToken);
        }
        else if (!string.IsNullOrEmpty(modelsConfig.CurrentProvider) && !string.IsNullOrEmpty(modelsConfig.CurrentModel))
        {
            await SendToModelAsync(message, conversationHistory, cancellationToken);
        }
        else
        {
            throw new Exception("请先选择智能体或模型");
        }
    }

    /// <summary>
    /// 发送消息到智能体
    /// </summary>
    private async Task SendToAgentAsync(
        string message,
        string sessionId,
        string visitorBizId,
        string requestId,
        string? docId,
        DocFileInfo? docFileInfo,
        CancellationToken cancellationToken)
    {
        var platform = _configService.GetCurrentPlatform();
        var agent = _configService.GetCurrentAgent();

        if (platform == null || agent == null)
        {
            throw new Exception("当前智能体配置无效");
        }

        string baseUrl = platform.BaseEndpoint?.TrimEnd('/') ?? "https://wss.lke.cloud.tencent.com";
        string chatEndpoint = !string.IsNullOrEmpty(platform.Endpoints?.ChatEndpoint)
            ? platform.Endpoints.ChatEndpoint
            : "/v1/qbot/chat/sse";
        string apiUrl = baseUrl + chatEndpoint;

        // AuthType == "Token" 使用 MaaS 客户端，否则使用 LKE 客户端
        IChatClient selectedClient = platform.AuthType == "Token"
            ? _maasAgentClient
            : _agentClient;

        System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] 选择客户端：{selectedClient.GetType().Name}");

        // 如果是 MaaS 客户端，需要设置认证信息
        if (selectedClient == _maasAgentClient && _maasAgentClient is MaasAgentClient maasClient)
        {
            System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] 设置 MaaS 认证信息");
            System.Diagnostics.Debug.WriteLine($"  - AuthEndpoint: {platform.AuthEndpoint}");
            System.Diagnostics.Debug.WriteLine($"  - Username: {platform.Username}");
            System.Diagnostics.Debug.WriteLine($"  - Domain: {platform.Domain}");
            System.Diagnostics.Debug.WriteLine($"  - TenantId: {platform.TenantId}");

            maasClient.SetAuthInfo(
                platform.AuthEndpoint ?? "",
                platform.Username ?? "",
                platform.Password ?? "",
                platform.Domain ?? "LOCAL",
                platform.TenantId ?? "bco-ai");
        }

        // 传递 agentId 或 appKey（MaaS 平台使用 agentId，LKE 平台使用 appKey）
        var credential = selectedClient == _maasAgentClient
            ? (agent.AgentId ?? agent.AppKey)  // MaaS 优先使用 AgentId
            : agent.AppKey;                     // LKE 使用 AppKey

        await selectedClient.SendMessageAsync(
            message,
            apiUrl,
            credential,
            sessionId,
            visitorBizId,
            requestId,
            docId,
            docFileInfo,
            cancellationToken);
    }

    /// <summary>
    /// 发送消息到模型
    /// </summary>
    private async Task SendToModelAsync(
        string message,
        List<ChatMessage>? conversationHistory,
        CancellationToken cancellationToken)
    {
        var provider = _configService.GetCurrentModelProvider();
        var model = _configService.GetCurrentModel();

        if (provider == null || model == null)
        {
            throw new Exception("当前模型配置无效");
        }

        string apiUrl = GetModelApiUrl(provider, model);
        string modelName = model.ModelName;

        await _modelClient.SendMessageAsync(
            message,
            apiUrl,
            provider.ApiKey,
            modelName,
            conversationHistory,
            cancellationToken);
    }

    /// <summary>
    /// 获取模型的 API URL
    /// </summary>
    private string GetModelApiUrl(ModelProvider provider, ModelConfig model)
    {
        // 直接使用模型的 URL（支持 Local Config 等自定义配置）
        if (!string.IsNullOrEmpty(model.Url))
        {
            var url = model.Url.TrimEnd('/');
            System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] 使用自定义模型 URL: {url}");
            return url;
        }

        // 预定义厂商使用固定的 URL
        var defaultUrl = provider.ProviderName switch
        {
            PredefinedProviders.KIMI => "https://api.moonshot.cn/v1/chat/completions",
            PredefinedProviders.DEEPSEEK => "https://api.deepseek.com/v1/chat/completions",
            PredefinedProviders.QIANWEN => "https://dashscope.aliyuncs.com/compatible-mode/v1/chat/completions",
            PredefinedProviders.ZHIPU => "https://open.bigmodel.cn/api/paas/v4/chat/completions",
            PredefinedProviders.BAICHUAN => "https://api.baichuan-ai.com/v1/chat/completions",
            PredefinedProviders.TONGYI => "https://dashscope.aliyuncs.com/compatible-mode/v1/chat/completions",
            PredefinedProviders.MINIMAX => "https://api.minimax.chat/v1/chat/completions",
            PredefinedProviders.STEPFUN => "https://api.stepfun.com/v1/chat/completions",
            PredefinedProviders.YIYUAN => "https://api.lingyiwanwu.com/v1/chat/completions",
            PredefinedProviders.OPENAI => "https://api.openai.com/v1/chat/completions",
            PredefinedProviders.ANTHROPIC => "https://api.anthropic.com/v1/messages",
            PredefinedProviders.AZURE => "https://your-resource.openai.azure.com/openai/deployments/your-deployment/chat/completions?api-version=2024-02-15-preview",
            PredefinedProviders.GOOGLE => "https://generativelanguage.googleapis.com/v1beta/models/gemini-pro:generateContent",
            PredefinedProviders.META => "https://api.meta.com/v1/chat/completions",
            PredefinedProviders.COHERE => "https://api.cohere.ai/v1/chat",
            PredefinedProviders.MISTRAL => "https://api.mistral.ai/v1/chat/completions",
            PredefinedProviders.PERPLEXITY => "https://api.perplexity.ai/chat/completions",
            _ => "https://api.openai.com/v1/chat/completions"
        };

        System.Diagnostics.Debug.WriteLine($"[UnifiedChatService] 使用预定义厂商 URL: {provider.ProviderName} -> {defaultUrl}");
        return defaultUrl;
    }

    /// <summary>
    /// 停止当前请求
    /// </summary>
    public Task StopAsync()
    {
        _agentClient.StopAsync();
        _maasAgentClient.StopAsync();
        _modelClient.StopAsync();
        return Task.CompletedTask;
    }

    /// <summary>
    /// 获取当前对话类型
    /// </summary>
    public string GetCurrentChatType()
    {
        var config = _configService.GetConfiguration();
        var modelsConfig = _configService.GetModelsConfiguration();

        if (!string.IsNullOrEmpty(config.CurrentPlatform) && !string.IsNullOrEmpty(config.CurrentAgent))
        {
            return "agent";
        }
        else if (!string.IsNullOrEmpty(modelsConfig.CurrentProvider) && !string.IsNullOrEmpty(modelsConfig.CurrentModel))
        {
            return "model";
        }
        else
        {
            return "none";
        }
    }

    /// <summary>
    /// 获取当前对话名称
    /// </summary>
    public string GetCurrentChatName()
    {
        var chatType = GetCurrentChatType();

        if (chatType == "agent")
        {
            var platform = _configService.GetCurrentPlatform();
            var agent = _configService.GetCurrentAgent();
            return $"{platform?.PlatformName} - {agent?.AgentName}";
        }
        else if (chatType == "model")
        {
            var provider = _configService.GetCurrentModelProvider();
            var model = _configService.GetCurrentModel();
            return $"{provider?.ProviderName} - {model?.ModelName}";
        }
        else
        {
            return "未选择";
        }
    }

    public void Dispose()
    {
        if (_disposed) return;

        _agentClient.Dispose();
        _maasAgentClient.Dispose();  // 释放 MaaS 客户端
        _modelClient.Dispose();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}