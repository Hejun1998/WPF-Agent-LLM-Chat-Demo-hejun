namespace EmbeddedGPT.Core.Configuration;

/// <summary>
/// 智能体配置服务接口
/// </summary>
public interface IAgentConfigService
{
    /// <summary>
    /// 加载配置
    /// </summary>
    AgentsConfiguration LoadConfiguration();

    /// <summary>
    /// 保存配置
    /// </summary>
    void SaveConfiguration(AgentsConfiguration config);

    /// <summary>
    /// 添加平台
    /// </summary>
    void AddPlatform(string platformName, string baseEndpoint, PlatformEndpoints endpoints);

    /// <summary>
    /// 删除平台
    /// </summary>
    void RemovePlatform(string platformName);

    /// <summary>
    /// 添加智能体
    /// </summary>
    void AddAgent(string platformName, AgentConfig agent);

    /// <summary>
    /// 删除智能体
    /// </summary>
    void RemoveAgent(string platformName, string agentName);

    /// <summary>
    /// 设置当前智能体
    /// </summary>
    void SetCurrentAgent(string platformName, string agentName);

    /// <summary>
    /// 获取当前平台
    /// </summary>
    AgentPlatform? GetCurrentPlatform();

    /// <summary>
    /// 获取当前配置
    /// </summary>
    AgentsConfiguration GetConfiguration();

    /// <summary>
    /// 获取当前模型配置
    /// </summary>
    ModelsConfiguration GetModelsConfiguration();

    /// <summary>
    /// 获取当前智能体
    /// </summary>
    AgentConfig? GetCurrentAgent();

    /// <summary>
    /// 获取所有平台名称
    /// </summary>
    List<string> GetPlatformNames();

    /// <summary>
    /// 获取指定平台的所有智能体名称
    /// </summary>
    List<string> GetAgentNames(string platformName);

    /// <summary>
    /// 加载模型配置
    /// </summary>
    ModelsConfiguration LoadModelsConfiguration();

    /// <summary>
    /// 保存模型配置
    /// </summary>
    void SaveModelsConfiguration(ModelsConfiguration config);

    /// <summary>
    /// 添加模型厂商
    /// </summary>
    ModelsConfiguration AddModelProvider(string providerName, bool isCustom, string apiKey = "");

    /// <summary>
    /// 删除模型厂商
    /// </summary>
    ModelsConfiguration RemoveModelProvider(string providerName);

    /// <summary>
    /// 添加模型
    /// </summary>
    ModelsConfiguration AddModel(string providerName, ModelConfig model);

    /// <summary>
    /// 删除模型
    /// </summary>
    ModelsConfiguration RemoveModel(string providerName, string modelName);

    /// <summary>
    /// 设置当前模型
    /// </summary>
    void SetCurrentModel(string providerName, string modelName);

    /// <summary>
    /// 获取当前模型厂商
    /// </summary>
    ModelProvider? GetCurrentModelProvider();

    /// <summary>
    /// 获取当前模型
    /// </summary>
    ModelConfig? GetCurrentModel();

    /// <summary>
    /// 获取所有模型厂商名称
    /// </summary>
    List<string> GetModelProviderNames();

    /// <summary>
    /// 获取指定厂商的所有模型名称
    /// </summary>
    List<string> GetModelNames(string providerName);
}
