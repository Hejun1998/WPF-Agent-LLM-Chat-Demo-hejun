using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using EmbeddedGPT.Core.Configuration;
using EmbeddedGPT.Core.Helpers;

namespace EmbeddedGPT.Windows.Common
{
    public partial class AgentConfigWindow : Window
    {
        private readonly IAgentConfigService _configService;
        private AgentsConfiguration _config;
        private ModelsConfiguration _modelsConfig;

        public AgentConfigWindow(IAgentConfigService configService)
        {
            InitializeComponent();
            _configService = configService;
            _config = _configService.LoadConfiguration();
            _modelsConfig = _configService.LoadModelsConfiguration();
            RefreshPlatformList();
            RefreshModelProviderList();
        }

        private void RefreshPlatformList()
        {
            _config = _configService.GetConfiguration();
            // 重新绑定 ItemsSource 以触发 UI 更新
            PlatformListBox.ItemsSource = null;
            PlatformListBox.ItemsSource = _config.Platforms.Select(p => p.PlatformName).ToList();
            if (_config.Platforms.Any())
            {
                PlatformListBox.SelectedItem = _config.CurrentPlatform;
            }
        }

        private void RefreshAgentList(string platformName)
        {
            _config = _configService.GetConfiguration();
            var platform = _config.Platforms.FirstOrDefault(p => p.PlatformName == platformName);
            // 重新绑定 ItemsSource 以触发 UI 更新
            AgentListBox.ItemsSource = null;
            AgentListBox.ItemsSource = platform?.Agents;
            if (platform?.Agents.Any() == true)
            {
                AgentListBox.SelectedItem = platform.Agents.FirstOrDefault(a => a.AgentName == _config.CurrentAgent);
            }
        }

        private void PlatformListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (PlatformListBox.SelectedItem == null) return;
            RefreshAgentList(PlatformListBox.SelectedItem.ToString());
        }

        private void AgentListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // 可以在这里显示选中智能体的详细信息
        }

        private void AddPlatform_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new PlatformEditDialog();
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    // 【修复】无论 Token 还是 AppKey 认证，都保存 API 端点信息
                    var endpoints = new PlatformEndpoints
                    {
                        ChatEndpoint = dialog.ChatEndpoint,
                        DocParseEndpoint = dialog.DocParseEndpoint,
                        CosCredentialEndpoint = dialog.CosCredentialEndpoint,
                        CosBucket = dialog.CosBucket,
                        Region = dialog.Region
                    };

                    if (dialog.AuthType == "Token")
                    {
                        // MaaS 平台配置
                        FileLogger.Info($"[配置] 添加 MaaS 平台: {dialog.PlatformName}");
                        FileLogger.Info($"  - BaseEndpoint: {dialog.BaseEndpoint}");
                        FileLogger.Info($"  - AuthEndpoint: {dialog.AuthEndpoint}");
                        FileLogger.Info($"  - Username: {dialog.Username}");
                        FileLogger.Info($"  - Domain: {dialog.Domain}");
                        FileLogger.Info($"  - TenantId: {dialog.TenantId}");
                        FileLogger.Info($"  - ChatEndpoint: {dialog.ChatEndpoint}");
                        
                        var maasPlatform = new AgentPlatform
                        {
                            PlatformName = dialog.PlatformName,
                            BaseEndpoint = dialog.BaseEndpoint,
                            AuthType = "Token",
                            AuthEndpoint = dialog.AuthEndpoint,
                            Username = dialog.Username,
                            Password = dialog.Password,
                            Domain = dialog.Domain,
                            TenantId = dialog.TenantId,
                            Endpoints = endpoints,  // 【修复】保存 API 端点
                            Agents = new List<AgentConfig>()
                        };

                        _config.Platforms.Add(maasPlatform);
                        _configService.SaveConfiguration(_config);
                        _config = _configService.GetConfiguration();
                        RefreshPlatformList();
                        
                        FileLogger.Info($"[配置] MaaS 平台添加成功");
                    }
                    else
                    {
                        // LKE 平台配置
                        _configService.AddPlatform(dialog.PlatformName, dialog.BaseEndpoint, endpoints);
                        _config = _configService.GetConfiguration();
                        RefreshPlatformList();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        private void EditPlatform_Click(object sender, RoutedEventArgs e)
        {
            if (PlatformListBox.SelectedItem == null) return;

            var platformName = PlatformListBox.SelectedItem.ToString();
            _config = _configService.GetConfiguration();
            var platform = _config.Platforms.FirstOrDefault(p => p.PlatformName == platformName);
            if (platform == null) return;

            var dialog = new PlatformEditDialog(platform);
            if (dialog.ShowDialog() == true)
            {
                // 更新平台信息
                platform.PlatformName = dialog.PlatformName;
                platform.BaseEndpoint = dialog.BaseEndpoint;

                // 【修复】无论认证类型，都保存 API 端点
                platform.Endpoints = new PlatformEndpoints
                {
                    ChatEndpoint = dialog.ChatEndpoint,
                    DocParseEndpoint = dialog.DocParseEndpoint,
                    CosCredentialEndpoint = dialog.CosCredentialEndpoint,
                    CosBucket = dialog.CosBucket,
                    Region = dialog.Region
                };

                // 根据认证类型更新配置
                if (dialog.AuthType == "Token")
                {
                    // MaaS 平台配置
                    platform.AuthType = "Token";
                    platform.AuthEndpoint = dialog.AuthEndpoint;
                    platform.Username = dialog.Username;
                    platform.Password = dialog.Password;
                    platform.Domain = dialog.Domain;
                    platform.TenantId = dialog.TenantId;
                    
                    // 【调试日志】记录密码长度（不记录实际密码）
                    FileLogger.Info($"[配置] 保存 MaaS 平台配置");
                    FileLogger.Info($"  - Password 长度: {dialog.Password?.Length ?? 0}");
                    FileLogger.Info($"  - Password 是否为空: {string.IsNullOrEmpty(dialog.Password)}");
                }
                else
                {
                    // LKE 平台配置
                    platform.AuthType = "AppKey";
                    platform.AuthEndpoint = "";
                    platform.Username = "";
                    platform.Password = "";
                }

                _configService.SaveConfiguration(_config);
                _config = _configService.GetConfiguration();
                RefreshPlatformList();

                // 如果名称变了，重新选中
                if (_config.Platforms.Any(p => p.PlatformName == dialog.PlatformName))
                {
                    PlatformListBox.SelectedItem = dialog.PlatformName;
                }
            }
        }

        private void DeletePlatform_Click(object sender, RoutedEventArgs e)
        {
            if (PlatformListBox.SelectedItem == null) return;

            var result = MessageBox.Show($"确定删除平台 '{PlatformListBox.SelectedItem}' 吗？",
                "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _configService.RemovePlatform(PlatformListBox.SelectedItem.ToString());
                _config = _configService.GetConfiguration();
                RefreshPlatformList();
            }
        }

        private void AddAgent_Click(object sender, RoutedEventArgs e)
        {
            if (PlatformListBox.SelectedItem == null)
            {
                MessageBox.Show("请先选择一个平台", "提示");
                return;
            }

            var platformName = PlatformListBox.SelectedItem.ToString();
            _config = _configService.GetConfiguration();
            var platform = _config.Platforms.FirstOrDefault(p => p.PlatformName == platformName);
            if (platform == null) return;

            // 对于 MaaS 平台，提供默认的 AgentId 和 AppKey 字段
            var dialog = new AgentEditDialog();
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    FileLogger.Info($"[配置] 添加智能体: {dialog.AgentName}");
                    FileLogger.Info($"  - 所属平台: {platformName}");
                    FileLogger.Info($"  - AppKey: {dialog.AppKey}");
                    FileLogger.Info($"  - AgentId: {dialog.AgentId}");
                    
                    var agent = new AgentConfig
                    {
                        AgentName = dialog.AgentName,
                        AppKey = dialog.AppKey,
                        Description = dialog.Description,
                        // 对于 MaaS 平台，AgentId 是可选的
                        AgentId = platform.AuthType == "Token" ? dialog.AgentId ?? "" : ""
                    };
                    _configService.AddAgent(platformName, agent);
                    _config = _configService.GetConfiguration();
                    RefreshAgentList(platformName);
                    
                    FileLogger.Info($"[配置] 智能体添加成功");
                }
                catch (Exception ex)
                {
                    FileLogger.Error($"[配置] 智能体添加失败: {ex.Message}");
                    MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void EditAgent_Click(object sender, RoutedEventArgs e)
        {
            if (PlatformListBox.SelectedItem == null || AgentListBox.SelectedItem == null) return;

            var platformName = PlatformListBox.SelectedItem.ToString();
            var agent = (AgentConfig)AgentListBox.SelectedItem;

            var dialog = new AgentEditDialog(agent);
            if (dialog.ShowDialog() == true)
            {
                FileLogger.Info($"[配置] 编辑智能体: {agent.AgentName} -> {dialog.AgentName}");
                
                // 更新智能体信息
                agent.AgentName = dialog.AgentName;
                agent.AppKey = dialog.AppKey;
                agent.Description = dialog.Description;
                
                // 【修复】更新 AgentId（MaaS 平台需要）
                var platform = _config.Platforms.FirstOrDefault(p => p.PlatformName == platformName);
                if (platform != null && platform.AuthType == "Token")
                {
                    agent.AgentId = dialog.AgentId ?? "";
                    FileLogger.Info($"  - AgentId: {agent.AgentId}");
                }

                _configService.SaveConfiguration(_config);
                _config = _configService.GetConfiguration();
                RefreshAgentList(platformName);
                
                FileLogger.Info($"[配置] 智能体更新成功");

                // 重新选中
                var updatedAgent = _config.Platforms
                    .FirstOrDefault(p => p.PlatformName == platformName)?
                    .Agents.FirstOrDefault(a => a.AgentName == dialog.AgentName);

                if (updatedAgent != null)
                {
                    AgentListBox.SelectedItem = updatedAgent;
                }
            }
        }

        private void DeleteAgent_Click(object sender, RoutedEventArgs e)
        {
            if (PlatformListBox.SelectedItem == null || AgentListBox.SelectedItem == null) return;

            var agent = (AgentConfig)AgentListBox.SelectedItem;
            var result = MessageBox.Show($"确定删除智能体 '{agent.AgentName}' 吗？",
                "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _configService.RemoveAgent(PlatformListBox.SelectedItem.ToString(), agent.AgentName);
                _config = _configService.GetConfiguration();
                RefreshAgentList(PlatformListBox.SelectedItem.ToString());
            }
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        #region 模型厂商配置

        private void RefreshModelProviderList()
        {
            // 重新加载配置以获取最新数据
            _modelsConfig = _configService.GetModelsConfiguration();
            // 绑定整个ModelProvider对象列表，而不是仅名称列表
            ModelProviderListBox.ItemsSource = _modelsConfig.Providers;
            if (_modelsConfig.Providers.Any())
            {
                ModelProviderListBox.SelectedItem = _modelsConfig.Providers.FirstOrDefault(p => p.ProviderName == _modelsConfig.CurrentProvider);
            }
        }

        private void RefreshModelList(string providerName)
        {
            // 重新加载配置以获取最新数据
            _modelsConfig = _configService.GetModelsConfiguration();
            var provider = _modelsConfig.Providers.FirstOrDefault(p => p.ProviderName == providerName);

            if (provider == null) return;

            List<ModelConfig> displayModels;

            if (provider.IsCustom)
            {
                displayModels = provider.Models;
            }
            else
            {
                if (PredefinedProviders.ProviderModels.TryGetValue(providerName, out var predefinedModels))
                {
                    displayModels = predefinedModels.Select(modelName => 
                    {
                        var existingModel = provider.Models.FirstOrDefault(pm => pm.ModelName == modelName);
                        return new ModelConfig
                        {
                            ModelName = modelName,
                            Description = $"{providerName} 预置模型",
                            Url = existingModel?.Url ?? ""
                        };
                    }).ToList();
                }
                else
                {
                    displayModels = new List<ModelConfig>();
                }
            }

            // 重新绑定 ItemsSource 以触发 UI 更新
            ModelListBox.ItemsSource = null;
            ModelListBox.ItemsSource = displayModels;

            if (provider.Models.Any())
            {
                var configuredModel = displayModels.FirstOrDefault(m => 
                    provider.Models.Any(pm => pm.ModelName == m.ModelName));
                if (configuredModel != null)
                {
                    ModelListBox.SelectedItem = configuredModel;
                }
            }
        }

        private void ModelProviderListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ModelProviderListBox.SelectedItem == null) return;
            var provider = ModelProviderListBox.SelectedItem as ModelProvider;
            if (provider != null)
            {
                RefreshModelList(provider.ProviderName);
            }
        }

        private void ModelListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
        }

        private void AddModelProvider_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ModelProviderEditDialog();
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    _modelsConfig = _configService.AddModelProvider(dialog.ProviderName, dialog.IsCustom, dialog.ApiKey);
                    // 重新绑定 ItemsSource 以触发 UI 更新
                    ModelProviderListBox.ItemsSource = null;
                    ModelProviderListBox.ItemsSource = _modelsConfig.Providers;
                    
                    // 选中新添加的厂商
                    var newProvider = _modelsConfig.Providers.FirstOrDefault(p => p.ProviderName == dialog.ProviderName);
                    if (newProvider != null)
                    {
                        ModelProviderListBox.SelectedItem = newProvider;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void EditModelProvider_Click(object sender, RoutedEventArgs e)
        {
            if (ModelProviderListBox.SelectedItem == null) return;
            var provider = ModelProviderListBox.SelectedItem as ModelProvider;
            if (provider == null) return;

            var dialog = new ModelProviderEditDialog(provider);
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    // 保存配置
                    _configService.SaveModelsConfiguration(_modelsConfig);
                    
                    // 重新加载配置并重新绑定以触发 UI 更新
                    _modelsConfig = _configService.GetModelsConfiguration();
                    ModelProviderListBox.ItemsSource = null;
                    ModelProviderListBox.ItemsSource = _modelsConfig.Providers;
                    
                    // 重新选中编辑的厂商
                    var editedProvider = _modelsConfig.Providers.FirstOrDefault(p => p.ProviderName == provider.ProviderName);
                    if (editedProvider != null)
                    {
                        ModelProviderListBox.SelectedItem = editedProvider;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void DeleteModelProvider_Click(object sender, RoutedEventArgs e)
        {
            if (ModelProviderListBox.SelectedItem == null) return;
            var provider = ModelProviderListBox.SelectedItem as ModelProvider;
            if (provider == null) return;

            var result = MessageBox.Show($"确定删除模型厂商 '{provider.ProviderName}' 吗？",
                "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _modelsConfig = _configService.RemoveModelProvider(provider.ProviderName);
                // 重新绑定 ItemsSource 以触发 UI 更新
                ModelProviderListBox.ItemsSource = null;
                ModelProviderListBox.ItemsSource = _modelsConfig.Providers;
                
                // 清空模型列表
                ModelListBox.ItemsSource = null;
            }
        }

        private void AddModel_Click(object sender, RoutedEventArgs e)
        {
            if (ModelProviderListBox.SelectedItem == null) 
            {
                MessageBox.Show("请先选择一个模型厂商", "提示");
                return;
            }

            var provider = ModelProviderListBox.SelectedItem as ModelProvider;
            if (provider == null) return;

            // 添加模型（所有厂商都可以添加自定义模型）
            var dialog = new ModelEditDialog(provider);
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    var model = new ModelConfig
                    {
                        ModelName = dialog.ModelName,
                        Description = dialog.Description,
                        Url = dialog.Url
                    };
                    _modelsConfig = _configService.AddModel(provider.ProviderName, model);
                    
                    // 重新绑定模型列表以触发 UI 更新
                    ModelListBox.ItemsSource = null;
                    var updatedProvider = _modelsConfig.Providers.FirstOrDefault(p => p.ProviderName == provider.ProviderName);
                    if (updatedProvider != null)
                    {
                        ModelListBox.ItemsSource = updatedProvider.Models;
                        
                        // 选中新添加的模型
                        var newModel = updatedProvider.Models.FirstOrDefault(m => m.ModelName == model.ModelName);
                        if (newModel != null)
                        {
                            ModelListBox.SelectedItem = newModel;
                        }
                    }
                    
                    // 刷新厂商列表以更新 IsConfigured 状态
                    ModelProviderListBox.ItemsSource = null;
                    ModelProviderListBox.ItemsSource = _modelsConfig.Providers;
                    ModelProviderListBox.SelectedItem = updatedProvider;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void DeleteModel_Click(object sender, RoutedEventArgs e)
        {
            if (ModelProviderListBox.SelectedItem == null || ModelListBox.SelectedItem == null) return;

            var provider = ModelProviderListBox.SelectedItem as ModelProvider;
            if (provider == null) return;

            // 预置厂商的模型不需要删除
            if (!provider.IsCustom)
            {
                MessageBox.Show("预置厂商的模型不能删除。", "提示");
                return;
            }

            var model = (ModelConfig)ModelListBox.SelectedItem;
            var result = MessageBox.Show($"确定删除模型 '{model.ModelName}' 吗？",
                "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _modelsConfig = _configService.RemoveModel(provider.ProviderName, model.ModelName);
                
                // 重新绑定模型列表以触发 UI 更新
                ModelListBox.ItemsSource = null;
                var updatedProvider = _modelsConfig.Providers.FirstOrDefault(p => p.ProviderName == provider.ProviderName);
                if (updatedProvider != null)
                {
                    ModelListBox.ItemsSource = updatedProvider.Models;
                    
                    // 刷新厂商列表以更新 IsConfigured 状态
                    ModelProviderListBox.ItemsSource = null;
                    ModelProviderListBox.ItemsSource = _modelsConfig.Providers;
                    ModelProviderListBox.SelectedItem = updatedProvider;
                }
            }
        }

        #endregion
    }
}
