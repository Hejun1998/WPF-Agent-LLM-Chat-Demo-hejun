using System;
using System.Collections.Generic;
using System.Linq;

namespace EmbeddedGPT.Core.Configuration;

/// <summary>
/// 平台/智能体选择服务实现
/// 提供统一的平台和智能体/模型选择功能，供多个窗口复用
/// </summary>
public class PlatformSelectionService : IPlatformSelectionService
{
    private readonly IAgentConfigService _configService;
    private string _currentPlatform = string.Empty;
    private string _currentAgentOrModel = string.Empty;
    
    /// <summary>
    /// 平台选择变化事件
    /// </summary>
    public event Action<string>? OnPlatformChanged;
    
    /// <summary>
    /// 智能体/模型选择变化事件
    /// </summary>
    public event Action<string>? OnAgentOrModelChanged;
    
    public PlatformSelectionService(IAgentConfigService configService)
    {
        _configService = configService;
        InitializeCurrentSelection();
    }
    
    /// <summary>
    /// 初始化当前选择
    /// </summary>
    private void InitializeCurrentSelection()
    {
        // 获取所有平台选项
        var platforms = GetAllPlatformOptions();
        if (platforms.Any())
        {
            // 尝试从配置中恢复上次选择的平台
            var config = _configService.GetConfiguration();
            var modelsConfig = _configService.GetModelsConfiguration();
            
            // 优先使用当前配置的平台
            if (!string.IsNullOrEmpty(config.CurrentPlatform) && 
                platforms.Contains(config.CurrentPlatform))
            {
                _currentPlatform = config.CurrentPlatform;
            }
            else if (!string.IsNullOrEmpty(modelsConfig.CurrentProvider) && 
                     platforms.Contains(modelsConfig.CurrentProvider))
            {
                _currentPlatform = modelsConfig.CurrentProvider;
            }
            else
            {
                // 否则使用第一个平台
                _currentPlatform = platforms.First();
            }
            
            LoadDefaultAgentOrModel(_currentPlatform);
        }
    }
    
    /// <summary>
    /// 加载默认的智能体/模型
    /// </summary>
    private void LoadDefaultAgentOrModel(string platform)
    {
        var agentsOrModels = GetAgentsOrModels(platform);
        if (agentsOrModels.Any())
        {
            // 尝试从配置中恢复
            var isPlatform = _configService.GetPlatformNames().Contains(platform);
            if (isPlatform)
            {
                var config = _configService.GetConfiguration();
                _currentAgentOrModel = config.CurrentAgent ?? agentsOrModels.First();
            }
            else
            {
                var modelsConfig = _configService.GetModelsConfiguration();
                _currentAgentOrModel = modelsConfig.CurrentModel ?? agentsOrModels.First();
            }
        }
    }
    
    /// <summary>
    /// 获取所有平台选项（智能体平台 + 模型厂商）
    /// </summary>
    public List<string> GetAllPlatformOptions()
    {
        var platforms = _configService.GetPlatformNames();
        var modelProviders = _configService.GetModelProviderNames();
        
        return platforms.Concat(modelProviders).ToList();
    }
    
    /// <summary>
    /// 根据选中的平台加载对应的智能体/模型列表
    /// </summary>
    public List<string> GetAgentsOrModels(string selectedPlatform)
    {
        var isPlatform = _configService.GetPlatformNames().Contains(selectedPlatform);
        
        if (isPlatform)
        {
            // 智能体平台
            return _configService.GetAgentNames(selectedPlatform).ToList();
        }
        else
        {
            // 模型厂商
            return _configService.GetModelNames(selectedPlatform).ToList();
        }
    }
    
    /// <summary>
    /// 获取当前选中的平台
    /// </summary>
    public string GetCurrentPlatform() => _currentPlatform;
    
    /// <summary>
    /// 获取当前选中的智能体/模型
    /// </summary>
    public string GetCurrentAgentOrModel() => _currentAgentOrModel;
    
    /// <summary>
    /// 设置当前平台和智能体/模型
    /// </summary>
    public void SetCurrentSelection(string platform, string agentOrModel)
    {
        _currentPlatform = platform;
        _currentAgentOrModel = agentOrModel;
        
        OnPlatformChanged?.Invoke(platform);
        OnAgentOrModelChanged?.Invoke(agentOrModel);
    }
    
    /// <summary>
    /// 选择指定平台，并自动加载默认的智能体/模型
    /// </summary>
    public void SelectPlatform(string platform)
    {
        if (_currentPlatform != platform)
        {
            _currentPlatform = platform;
            LoadDefaultAgentOrModel(platform);
            
            OnPlatformChanged?.Invoke(platform);
            OnAgentOrModelChanged?.Invoke(_currentAgentOrModel);
        }
    }
}
