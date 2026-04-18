using System;
using System.Collections.Generic;

namespace EmbeddedGPT.Core.Configuration;

/// <summary>
/// 平台/智能体选择服务接口
/// 提供统一的平台和智能体/模型选择功能，供多个窗口复用
/// </summary>
public interface IPlatformSelectionService
{
    /// <summary>
    /// 获取所有平台选项（智能体平台 + 模型厂商）
    /// </summary>
    List<string> GetAllPlatformOptions();
    
    /// <summary>
    /// 根据选中的平台加载对应的智能体/模型列表
    /// </summary>
    List<string> GetAgentsOrModels(string selectedPlatform);
    
    /// <summary>
    /// 获取当前选中的平台
    /// </summary>
    string GetCurrentPlatform();
    
    /// <summary>
    /// 获取当前选中的智能体/模型
    /// </summary>
    string GetCurrentAgentOrModel();
    
    /// <summary>
    /// 设置当前平台和智能体/模型
    /// </summary>
    void SetCurrentSelection(string platform, string agentOrModel);
    
    /// <summary>
    /// 选择指定平台，并自动加载默认的智能体/模型
    /// </summary>
    void SelectPlatform(string platform);
    
    /// <summary>
    /// 平台选择变化事件
    /// </summary>
    event Action<string>? OnPlatformChanged;
    
    /// <summary>
    /// 智能体/模型选择变化事件
    /// </summary>
    event Action<string>? OnAgentOrModelChanged;
}
