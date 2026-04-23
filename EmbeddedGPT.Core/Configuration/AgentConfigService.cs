using System.Text.Json;
using System.IO;

namespace EmbeddedGPT.Core.Configuration;

/// <summary>
/// 智能体配置管理服务
/// </summary>
public class AgentConfigService : IAgentConfigService
{
    private readonly string _configFilePath;
    private readonly string _modelsConfigFilePath;
    private AgentsConfiguration _config;
    private ModelsConfiguration _modelsConfig;

    public AgentConfigService(string? configFilePath = null)
    {
        _configFilePath = configFilePath ?? Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "agents.json");
        _modelsConfigFilePath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "models.json");
        _config = new AgentsConfiguration();
        _modelsConfig = new ModelsConfiguration();
    }

    /// <summary>
    /// 加载配置
    /// </summary>
    public AgentsConfiguration LoadConfiguration()
    {
        try
        {
            if (File.Exists(_configFilePath))
            {
                var json = File.ReadAllText(_configFilePath);
                _config = JsonSerializer.Deserialize<AgentsConfiguration>(json) ?? new AgentsConfiguration();
            }
            else
            {
                CreateDefaultConfiguration();
            }
            return _config;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"加载配置失败: {ex.Message}");
            CreateDefaultConfiguration();
            return _config;
        }
    }

    /// <summary>
    /// 保存配置
    /// </summary>
    public void SaveConfiguration(AgentsConfiguration config)
    {
        try
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            var json = JsonSerializer.Serialize(config, options);
            File.WriteAllText(_configFilePath, json);
            _config = config;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"保存配置失败: {ex.Message}");
            throw;
        }
    }

    private void CreateDefaultConfiguration()
    {
        _config = new AgentsConfiguration
        {
            Platforms = new List<AgentPlatform>
            {
                new()
                {
                    PlatformName = "腾讯云LKE",
                    BaseEndpoint = "https://wss.lke.cloud.tencent.com",
                    Endpoints = new PlatformEndpoints
                    {
                        ChatEndpoint = "/v1/qbot/chat/sse",
                        DocParseEndpoint = "/v1/qbot/chat/docParse",
                        CosCredentialEndpoint = "lke.tencentcloudapi.com",
                        CosBucket = "lke-realtime-1251316161",
                        Region = "ap-guangzhou"
                    },
                    AuthType = "AppKey",
                    Agents = new List<AgentConfig>
                    {
                        new()
                        {
                            AgentName = "默认智能体",
                            AppKey = "",
                            Description = "腾讯云LKE默认智能体应用"
                        }
                    }
                },
                new()
                {
                    PlatformName = "内部 MaaS",
                    BaseEndpoint = "http://maas.teg.cn",
                    AuthType = "Token",
                    AuthEndpoint = "http://maas.teg.cn/gateway/1/auth/login",
                    Domain = "LOCAL",
                    TenantId = "bco-ai",
                    Agents = new List<AgentConfig>
                    {
                        new()
                        {
                            AgentName = "默认 MaaS 智能体",
                            AppKey = "",
                            AgentId = "",
                            Description = "内部 MaaS 平台默认智能体"
                        }
                    }
                }
            },
            CurrentPlatform = "腾讯云LKE",
            CurrentAgent = "默认智能体"
        };
        SaveConfiguration(_config);
        Console.WriteLine("已创建默认配置");
    }

    /// <summary>
    /// 添加平台
    /// </summary>
    public void AddPlatform(string platformName, string baseEndpoint, PlatformEndpoints endpoints)
    {
        if (_config.Platforms.Any(p => p.PlatformName == platformName))
            throw new Exception("平台名称已存在");

        _config.Platforms.Add(new AgentPlatform
        {
            PlatformName = platformName,
            BaseEndpoint = baseEndpoint,
            Endpoints = endpoints ?? new PlatformEndpoints(),
            Agents = new List<AgentConfig>()
        });
        SaveConfiguration(_config);
    }

    /// <summary>
    /// 删除平台
    /// </summary>
    public void RemovePlatform(string platformName)
    {
        var platform = _config.Platforms.FirstOrDefault(p => p.PlatformName == platformName);
        if (platform != null)
        {
            _config.Platforms.Remove(platform);
            if (_config.CurrentPlatform == platformName && _config.Platforms.Any())
            {
                _config.CurrentPlatform = _config.Platforms.First().PlatformName;
                _config.CurrentAgent = _config.Platforms.First().Agents.FirstOrDefault()?.AgentName ?? "";
            }
            SaveConfiguration(_config);
        }
    }

    /// <summary>
    /// 添加智能体
    /// </summary>
    public void AddAgent(string platformName, AgentConfig agent)
    {
        var platform = _config.Platforms.FirstOrDefault(p => p.PlatformName == platformName);
        if (platform == null) throw new Exception("平台不存在");

        if (platform.Agents.Any(a => a.AgentName == agent.AgentName))
            throw new Exception("智能体名称已存在");

        platform.Agents.Add(agent);
        SaveConfiguration(_config);
    }

    /// <summary>
    /// 删除智能体
    /// </summary>
    public void RemoveAgent(string platformName, string agentName)
    {
        var platform = _config.Platforms.FirstOrDefault(p => p.PlatformName == platformName);
        if (platform == null) return;

        var agent = platform.Agents.FirstOrDefault(a => a.AgentName == agentName);
        if (agent != null)
        {
            platform.Agents.Remove(agent);
            if (_config.CurrentAgent == agentName && platform.Agents.Any())
            {
                _config.CurrentAgent = platform.Agents.First().AgentName;
            }
            SaveConfiguration(_config);
        }
    }

    /// <summary>
    /// 设置当前智能体
    /// </summary>
    public void SetCurrentAgent(string platformName, string agentName)
    {
        _config.CurrentPlatform = platformName;
        _config.CurrentAgent = agentName;
        SaveConfiguration(_config);
        
        // 清除模型配置，避免冲突
        _modelsConfig.CurrentProvider = null;
        _modelsConfig.CurrentModel = null;
        SaveModelsConfiguration(_modelsConfig);
    }

    /// <summary>
    /// 获取当前平台
    /// </summary>
    public AgentPlatform? GetCurrentPlatform()
    {
        return _config.Platforms.FirstOrDefault(p => p.PlatformName == _config.CurrentPlatform);
    }

    /// <summary>
    /// 获取当前智能体
    /// </summary>
    public AgentConfig? GetCurrentAgent()
    {
        var platform = GetCurrentPlatform();
        return platform?.Agents.FirstOrDefault(a => a.AgentName == _config.CurrentAgent);
    }

    /// <summary>
    /// 获取当前配置
    /// </summary>
    public AgentsConfiguration GetConfiguration()
    {
        return _config;
    }

    /// <summary>
    /// 获取当前模型配置
    /// </summary>
    public ModelsConfiguration GetModelsConfiguration()
    {
        return _modelsConfig;
    }

    /// <summary>
    /// 获取所有平台名称
    /// </summary>
    public List<string> GetPlatformNames()
    {
        return _config.Platforms.Select(p => p.PlatformName).ToList();
    }

    /// <summary>
    /// 获取指定平台的所有智能体名称
    /// </summary>
    public List<string> GetAgentNames(string platformName)
    {
        var platform = _config.Platforms.FirstOrDefault(p => p.PlatformName == platformName);
        return platform?.Agents.Select(a => a.AgentName).ToList() ?? new List<string>();
    }

    /// <summary>
    /// 加载模型配置
    /// </summary>
    public ModelsConfiguration LoadModelsConfiguration()
    {
        try
        {
            if (File.Exists(_modelsConfigFilePath))
            {
                var json = File.ReadAllText(_modelsConfigFilePath);
                _modelsConfig = JsonSerializer.Deserialize<ModelsConfiguration>(json) ?? new ModelsConfiguration();
            }
            else
            {
                CreateDefaultModelsConfiguration();
            }
            return _modelsConfig;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"加载模型配置失败: {ex.Message}");
            CreateDefaultModelsConfiguration();
            return _modelsConfig;
        }
    }

    /// <summary>
    /// 保存模型配置
    /// </summary>
    public void SaveModelsConfiguration(ModelsConfiguration config)
    {
        try
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            var json = JsonSerializer.Serialize(config, options);
            File.WriteAllText(_modelsConfigFilePath, json);
            _modelsConfig = config;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"保存模型配置失败: {ex.Message}");
            throw;
        }
    }

    private void CreateDefaultModelsConfiguration()
    {
        _modelsConfig = new ModelsConfiguration
        {
            Providers = new List<ModelProvider>(),
            CurrentProvider = "",
            CurrentModel = ""
        };
        SaveModelsConfiguration(_modelsConfig);
        Console.WriteLine("已创建默认模型配置");
    }

    /// <summary>
    /// 添加模型厂商
    /// </summary>
    public ModelsConfiguration AddModelProvider(string providerName, bool isCustom, string apiKey = "")
    {
        if (_modelsConfig.Providers.Any(p => p.ProviderName == providerName))
            throw new Exception("模型厂商已存在");

        var provider = new ModelProvider
        {
            ProviderName = providerName,
            IsCustom = isCustom,
            ApiKey = apiKey,
            IsConfigured = !string.IsNullOrEmpty(apiKey),
            Models = new List<ModelConfig>()
        };
        _modelsConfig.Providers.Add(provider);
        SaveModelsConfiguration(_modelsConfig);
        // 返回更新后的配置
        return _modelsConfig;
    }

    /// <summary>
    /// 删除模型厂商
    /// </summary>
    public ModelsConfiguration RemoveModelProvider(string providerName)
    {
        var provider = _modelsConfig.Providers.FirstOrDefault(p => p.ProviderName == providerName);
        if (provider != null)
        {
            _modelsConfig.Providers.Remove(provider);
            if (_modelsConfig.CurrentProvider == providerName && _modelsConfig.Providers.Any())
            {
                _modelsConfig.CurrentProvider = _modelsConfig.Providers.First().ProviderName;
                _modelsConfig.CurrentModel = _modelsConfig.Providers.First().Models.FirstOrDefault()?.ModelName ?? "";
            }
            SaveModelsConfiguration(_modelsConfig);
        }
        return _modelsConfig;
    }

    /// <summary>
    /// 添加模型
    /// </summary>
    public ModelsConfiguration AddModel(string providerName, ModelConfig model)
    {
        var provider = _modelsConfig.Providers.FirstOrDefault(p => p.ProviderName == providerName);
        if (provider == null) throw new Exception("模型厂商不存在");

        if (provider.Models.Any(m => m.ModelName == model.ModelName))
            throw new Exception("模型名称已存在");

        provider.Models.Add(model);
        // 厂商是否已配置取决于是否有 API Key
        if (!string.IsNullOrEmpty(provider.ApiKey))
        {
            provider.IsConfigured = true;
        }
        SaveModelsConfiguration(_modelsConfig);
        return _modelsConfig;
    }

    /// <summary>
    /// 删除模型
    /// </summary>
    public ModelsConfiguration RemoveModel(string providerName, string modelName)
    {
        var provider = _modelsConfig.Providers.FirstOrDefault(p => p.ProviderName == providerName);
        if (provider == null) return _modelsConfig;

        var model = provider.Models.FirstOrDefault(m => m.ModelName == modelName);
        if (model != null)
        {
            provider.Models.Remove(model);
            if (_modelsConfig.CurrentModel == modelName && provider.Models.Any())
            {
                _modelsConfig.CurrentModel = provider.Models.First().ModelName;
            }
            // 检查是否还有已配置的模型
            if (!provider.IsCustom)
            {
                provider.IsConfigured = !string.IsNullOrEmpty(provider.ApiKey);
            }
            SaveModelsConfiguration(_modelsConfig);
        }
        return _modelsConfig;
    }

    /// <summary>
    /// 设置当前模型
    /// </summary>
    public void SetCurrentModel(string providerName, string modelName)
    {
        _modelsConfig.CurrentProvider = providerName;
        _modelsConfig.CurrentModel = modelName;
        SaveModelsConfiguration(_modelsConfig);
        
        // 清除智能体配置，避免冲突
        _config.CurrentPlatform = null;
        _config.CurrentAgent = null;
        SaveConfiguration(_config);
    }

    /// <summary>
    /// 获取当前模型厂商
    /// </summary>
    public ModelProvider? GetCurrentModelProvider()
    {
        return _modelsConfig.Providers.FirstOrDefault(p => p.ProviderName == _modelsConfig.CurrentProvider);
    }

    /// <summary>
    /// 获取当前模型
    /// </summary>
    public ModelConfig? GetCurrentModel()
    {
        var provider = GetCurrentModelProvider();
        if (provider == null || string.IsNullOrEmpty(_modelsConfig.CurrentModel)) return null;
        
        // 对于预置厂商，从预定义模型列表中查找
        if (!provider.IsCustom && PredefinedProviders.ProviderModels.TryGetValue(provider.ProviderName, out var predefinedModels))
        {
            var modelName = _modelsConfig.CurrentModel;
            if (predefinedModels.Contains(modelName))
            {
                return new ModelConfig
                {
                    ModelName = modelName,
                    Description = $"{provider.ProviderName} - {modelName}"
                };
            }
            return null;
        }
        
        // 对于自定义厂商，从配置的模型列表中查找
        return provider.Models.FirstOrDefault(m => m.ModelName == _modelsConfig.CurrentModel);
    }

    /// <summary>
    /// 获取所有模型厂商名称
    /// </summary>
    public List<string> GetModelProviderNames()
    {
        return _modelsConfig.Providers.Select(p => p.ProviderName).ToList();
    }

    /// <summary>
    /// 获取指定厂商的所有模型名称
    /// </summary>
    public List<string> GetModelNames(string providerName)
    {
        var provider = _modelsConfig.Providers.FirstOrDefault(p => p.ProviderName == providerName);
        
        if (provider == null) return new List<string>();
        
        // 对于预置厂商，返回预定义的模型列表
        if (!provider.IsCustom && PredefinedProviders.ProviderModels.TryGetValue(providerName, out var predefinedModels))
        {
            return predefinedModels.ToList();
        }
        
        // 对于自定义厂商，返回配置的模型列表
        return provider.Models.Select(m => m.ModelName).ToList();
    }
}
