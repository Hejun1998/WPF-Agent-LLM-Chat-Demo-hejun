namespace EmbeddedGPT.Core.Configuration;

/// <summary>
/// 智能体应用配置
/// </summary>
public class AgentConfig
{
    public string AgentName { get; set; } = "";
    public string AppKey { get; set; } = "";
    public string Description { get; set; } = "";

    /// <summary>
    /// 智能体 ID（可选，用于 MaaS 平台）
    /// </summary>
    public string AgentId { get; set; } = "";
}

/// <summary>
/// 平台API端点配置
/// </summary>
public class PlatformEndpoints
{
    /// <summary>
    /// 对话API端点
    /// </summary>
    public string ChatEndpoint { get; set; } = "";

    /// <summary>
    /// 文档解析API端点
    /// </summary>
    public string DocParseEndpoint { get; set; } = "";

    /// <summary>
    /// 获取COS凭证API端点（腾讯云专用）
    /// </summary>
    public string CosCredentialEndpoint { get; set; } = "";

    /// <summary>
    /// 固定COS Bucket（腾讯云专用）
    /// </summary>
    public string CosBucket { get; set; } = "";

    /// <summary>
    /// 地域（腾讯云专用）
    /// </summary>
    public string Region { get; set; } = "";
}

/// <summary>
/// 智能体平台配置
/// </summary>
public class AgentPlatform
{
    public string PlatformName { get; set; } = "";

    /// <summary>
    /// 平台基础端点
    /// </summary>
    public string BaseEndpoint { get; set; } = "";

    /// <summary>
    /// 详细端点配置
    /// </summary>
    public PlatformEndpoints Endpoints { get; set; } = new();

    /// <summary>
    /// 腾讯云SecretId（可选，平台级别配置）
    /// </summary>
    public string SecretId { get; set; } = "";

    /// <summary>
    /// 腾讯云SecretKey（可选，平台级别配置）
    /// </summary>
    public string SecretKey { get; set; } = "";

    /// <summary>
    /// BotBizId（可选，平台级别配置）
    /// </summary>
    public string BotBizId { get; set; } = "";

    /// <summary>
    /// 认证方式类型（可选，用于区分不同平台的认证方式）
    /// "AppKey": 直接使用 AppKey 认证（如腾讯云 LKE）
    /// "Token": 需要先获取 Token（如 MaaS 平台）
    /// </summary>
    public string AuthType { get; set; } = "AppKey";

    /// <summary>
    /// 认证接口地址（可选，用于 Token 认证方式）
    /// </summary>
    public string AuthEndpoint { get; set; } = "";

    /// <summary>
    /// 用户名（可选，用于 Token 认证）
    /// </summary>
    public string Username { get; set; } = "";

    /// <summary>
    /// 密码（可选，用于 Token 认证）
    /// </summary>
    public string Password { get; set; } = "";

    /// <summary>
    /// 认证域（可选，默认 LOCAL）
    /// </summary>
    public string Domain { get; set; } = "LOCAL";

    /// <summary>
    /// 租户 ID（可选，默认 bco-ai）
    /// </summary>
    public string TenantId { get; set; } = "bco-ai";

    public List<AgentConfig> Agents { get; set; } = new();
}

/// <summary>
/// 完整配置
/// </summary>
public class AgentsConfiguration
{
    public List<AgentPlatform> Platforms { get; set; } = new();
    public string CurrentPlatform { get; set; } = "";
    public string CurrentAgent { get; set; } = "";
}

/// <summary>
/// 模型配置
/// </summary>
public class ModelConfig
{
    /// <summary>
    /// 模型名称
    /// </summary>
    public string ModelName { get; set; } = "";

    /// <summary>
    /// 模型描述
    /// </summary>
    public string Description { get; set; } = "";

    /// <summary>
    /// 模型 URL（必填）
    /// </summary>
    public string Url { get; set; } = "";
}

/// <summary>
/// 模型厂商配置
/// </summary>
public class ModelProvider
{
    /// <summary>
    /// 厂商名称
    /// </summary>
    public string ProviderName { get; set; } = "";

    /// <summary>
    /// 是否为自定义厂商
    /// </summary>
    public bool IsCustom { get; set; } = false;

    /// <summary>
    /// 厂商 API Key（预置厂商使用）
    /// </summary>
    public string ApiKey { get; set; } = "";

    /// <summary>
    /// 是否已配置（至少有一个模型配置了 API Key）
    /// </summary>
    public bool IsConfigured { get; set; } = false;

    /// <summary>
    /// 模型列表
    /// </summary>
    public List<ModelConfig> Models { get; set; } = new();
}

/// <summary>
/// 完整的模型配置
/// </summary>
public class ModelsConfiguration
{
    /// <summary>
    /// 所有模型厂商
    /// </summary>
    public List<ModelProvider> Providers { get; set; } = new();

    /// <summary>
    /// 当前选中的厂商
    /// </summary>
    public string CurrentProvider { get; set; } = "";

    /// <summary>
    /// 当前选中的模型
    /// </summary>
    public string CurrentModel { get; set; } = "";
}

/// <summary>
/// 预置的模型厂商
/// </summary>
public static class PredefinedProviders
{
    #region 国产模型厂商
    public const string DEEPSEEK = "DeepSeek";
    public const string KIMI = "Kimi";
    public const string QIANWEN = "千问";
    public const string ZHIPU = "智谱AI";
    public const string BAICHUAN = "百川智能";
    public const string TONGYI = "通义千问";
    public const string DASHSCOPE = "月之暗面";
    public const string MINIMAX = "MiniMax";
    public const string STEPFUN = "阶跃星辰";
    public const string YIYUAN = "零一万物";

    #endregion

    #region 国外模型厂商
    public const string OPENAI = "OpenAI";
    public const string ANTHROPIC = "Anthropic";
    public const string AZURE = "Azure OpenAI";
    public const string GOOGLE = "Google";
    public const string META = "Meta";
    public const string COHERE = "Cohere";
    public const string MISTRAL = "Mistral AI";
    public const string PERPLEXITY = "Perplexity";

    #endregion

    public const string CUSTOM = "自定义";

    public static readonly string[] AllProviders = new[]
    {
        DEEPSEEK,
        KIMI,
        QIANWEN,
        ZHIPU,
        BAICHUAN,
        TONGYI,
        DASHSCOPE,
        MINIMAX,
        STEPFUN,
        YIYUAN,
        OPENAI,
        ANTHROPIC,
        AZURE,
        GOOGLE,
        META,
        COHERE,
        MISTRAL,
        PERPLEXITY,
        CUSTOM
    };

    public static readonly Dictionary<string, string[]> ProviderModels = new()
    {
        #region 国产模型
        { DEEPSEEK, new[] { "DeepSeek-V3", "DeepSeek-Coder", "DeepSeek-Chat" } },
        { KIMI, new[] { "moonshot-v1-8k", "moonshot-v1-32k", "moonshot-v1-128k" } },
        { QIANWEN, new[] { "qwen-turbo", "qwen-plus", "qwen-max", "qwen-long" } },
        { ZHIPU, new[] { "glm-4", "glm-3-turbo", "glm-4v", "glm-4-alltools" } },
        { BAICHUAN, new[] { "Baichuan2-Turbo", "Baichuan2-53B", "Baichuan2-192B" } },
        { TONGYI, new[] { "qwen-turbo", "qwen-plus", "qwen-max" } },
        { DASHSCOPE, new[] { "moonshot-v1-8k", "moonshot-v1-32k" } },
        { MINIMAX, new[] { "abab5.5-chat", "abab6-chat", "abab6.5s-chat" } },
        { STEPFUN, new[] { "step-1v-32k", "step-2-16k" } },
        { YIYUAN, new[] { "yi-large", "yi-medium", "yi-spark", "yi-vision" } },

        #endregion

        #region 国外模型
        { OPENAI, new[] { "GPT-4", "GPT-4 Turbo", "GPT-3.5 Turbo", "GPT-3.5 Turbo 16K", "GPT-4o", "GPT-4o-mini" } },
        { ANTHROPIC, new[] { "Claude 3 Opus", "Claude 3 Sonnet", "Claude 3 Haiku", "Claude 2.1" } },
        { AZURE, new[] { "GPT-4", "GPT-35-Turbo", "DALL-E 3", "Embeddings" } },
        { GOOGLE, new[] { "Gemini Pro", "Gemini Ultra", "Gemini 1.5 Pro", "Gemini 1.5 Flash" } },
        { META, new[] { "Llama 3 70B", "Llama 3 8B", "Llama 2 70B" } },
        { COHERE, new[] { "Command R+", "Command R", "Command Light" } },
        { MISTRAL, new[] { "Mistral Large", "Mistral Medium", "Mistral Small", "Mixtral 8x7B" } },
        { PERPLEXITY, new[] { "pplx-7b-online", "pplx-70b-online", "pplx-7b-chat", "sonar-medium-online" } }

        #endregion
    };
}
