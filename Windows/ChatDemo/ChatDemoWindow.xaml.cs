// 修正腾讯云COS SDK命名空间
using COSXML;
using COSXML.Auth;
using COSXML.Model.Object;
using Markdig;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Web;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using TencentCloud.Common;
using TencentCloud.Common.Profile;
using TencentCloud.Lke.V20231130;
using TencentCloud.Lke.V20231130.Models;
using FileInfo = System.IO.FileInfo;
using Mdw = Markdig.Wpf;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Threading; // Required for DispatcherTimer
using EmbeddedGPT.Core.Chat;
using EmbeddedGPT.Core.Chat.Helpers;
using EmbeddedGPT.Core.FileUpload;
using EmbeddedGPT.Core.Configuration;
using EmbeddedGPT.Core.Preview;
using EmbeddedGPT.Core.Helpers;

namespace EmbeddedGPT.Windows.ChatDemo
{
    public partial class ChatDemoWindow : Window
    {
        /// <summary>
        /// 思考中占位文本
        /// </summary>
        private const string ThinkingPlaceholder = "🤖 正在思考中，请稍候...";

        /// <summary>
        /// 当前AI内容缓存
        /// </summary>
        private string _currentAiContent = string.Empty;

        #region Core 模块实例
        /// <summary>
        /// 统一聊天服务
        /// </summary>
        private readonly UnifiedChatService _unifiedChatService;
        /// <summary>
        /// 文件上传服务
        /// </summary>
        private readonly IFileUploadService _uploadService;
  
        /// <summary>
        /// 预览服务
        /// </summary>
        private readonly IPreviewService _previewService;
        /// <summary>
        /// 智能体配置服务
        /// </summary>
        private readonly IAgentConfigService _configService;
        #endregion
        
        /// <summary>
        /// 标记是否已停止（用于流式回复过程中）
        /// </summary>
        private bool _isStopped = false;
        
        #region 会话管理
        /// <summary>
        /// 会话信息类
        /// </summary>
        public class SessionInfo
        {
            public string Id { get; set; } = Guid.NewGuid().ToString("N");
            public string Title { get; set; } = "新会话";
            public DateTime CreatedAt { get; set; } = DateTime.Now;
            public string SessionId { get; set; }
            public string VisitorBizId { get; set; }
        }

        /// <summary>
        /// 会话列表
        /// </summary>
        private List<SessionInfo> _sessions = new List<SessionInfo>();

        /// <summary>
        /// 当前会话ID
        /// </summary>
        private string _currentSessionId = "";
        #endregion

        // 核心配置（改为可变）
        private string CHAT_SSE_API_URL = "";
        private string DOC_PARSE_API_URL = "";
        private const string LKE_REGION = "ap-guangzhou";
        private const string FIXED_COS_BUCKET = "lke-realtime-1251316161";
        // 腾讯云API密钥 - 请通过配置文件或环境变量设置
        private const string TENCENT_SECRET_ID = ""; // TODO: 从配置文件读取
        private const string TENCENT_SECRET_KEY = ""; // TODO: 从配置文件读取
        private const string BOT_BIZ_ID = "1393050942";
        // 核心对象
        private HttpClient _httpClient;
        private CancellationTokenSource _requestCts;
        private string _sessionId;
        private string _visitorBizId;
        private string _requestId;
        private List<string> _debugLogs = new List<string>();
                
        // 【新增】AI 处理状态标记
        private bool _isAIProcessing = false;
                
        // UI 缓存
        private Border _currentAiBubble;
        private FlowDocumentScrollViewer _currentMarkdownViewer;
        private StackPanel _currentReferencesPanel;
        private StackPanel _chatPanel; // 聊天内容面板
        private MarkdownPipeline _markdownPipeline;
        /// <summary>
        /// 缓存的引用资料
        /// </summary>
        private List<EmbeddedGPT.Core.Chat.ReferenceInfo> _cachedReferences = new();
        // 文档解析相关
        private string _selectedDocPath;
        private string _parsedDocId;
        private CosCredentialData _cosCredential;

        public ChatDemoWindow()
        {
            InitializeComponent();
                            
            // 初始化 Core 模块
            _configService = new AgentConfigService();
            _unifiedChatService = new UnifiedChatService(_configService);
            _uploadService = new FileUploadService();
            _previewService = new PreviewService();
                            
            // 订阅 Core 模块事件
            SubscribeToCoreEvents();
                            
            InitializeApp();
                
            this.Closing += MainWindow_Closing;
        }
                
        /// <summary>
        /// 订阅 Core 模块事件
        /// </summary>
        private void SubscribeToCoreEvents()
        {
            // 聊天事件
            _unifiedChatService.MessageReceived += (s, e) =>
            {
                // 【关键优化】多重检查是否已取消或停止
                if (_requestCts?.IsCancellationRequested == true || _isStopped)
                {
                    AddDebugLog($"[MessageReceived] 检测到停止标志，忽略消息");
                    return;
                }
                                    
                // 【关键】使用 Background 优先级，让点击事件优先处理
                Dispatcher.InvokeAsync(() =>
                {
                    // 【二次检查】防止在 Invoke 期间被停止
                    if (_isStopped)
                    {
                        AddDebugLog("[Invoke] 检测到停止标志，放弃更新");
                        return;
                    }
                    
                    // 【重要】如果是第一条 AI 回复，先创建消息框
                    if (_currentMarkdownViewer == null)
                    {
                        CreateAiMessageBubble();
                    }
                                                    
                    // 【简化】统一使用赋值 - Service 层已经处理好累加
                    _currentAiContent = e.Content;
                            
                    UpdateMarkdownContent(_currentAiContent);
                }, System.Windows.Threading.DispatcherPriority.Background);
            };
                    
            _unifiedChatService.ReferencesReceived += (s, e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    _cachedReferences = e.References?.ToList() ?? new List<ReferenceInfo>();
                });
            };
                    
            _unifiedChatService.ResponseCompleted += (s, e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    // 【新增】清除 AI 处理状态，触发 Markdown 渲染
                    _isAIProcessing = false;
                    _isStopped = false; // 【新增】重置停止标志
                                        
                    // 【优化】只有在没有手动停止时才更新 UI
                    if (_currentMarkdownViewer != null)
                    {
                        UpdateMarkdownContent(_currentAiContent);
                        ShowReferences(_cachedReferences);
                    }
                    else
                    {
                        AddDebugLog("[ResponseCompleted] 检测到已停止，跳过 UI 更新");
                    }
                    
                    AddDebugLog("AI 回复完成");
                            
                    // 【重置】清空累加器，为下次对话做准备
                    _currentAiContent = "";
                    
                    // 【新增】恢复按钮为发送状态
                    SendButton.Content = "发送";
                    SendButton.Style = FindResource("SendButtonStyle") as Style;
                    SendButton.ToolTip = "点击发送消息";
                    SendButton.IsEnabled = true;
                    
                    LoadingProgress.Visibility = Visibility.Collapsed;
                    StatusText.Text = _unifiedChatService.GetCurrentChatName();
                });
            };
                    
            _unifiedChatService.ErrorOccurred += (s, e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    // 【新增】错误时也要清除 AI 处理状态
                    _isAIProcessing = false;
                    _isStopped = false; // 【新增】重置停止标志
                                        
                    AddDebugLog($"聊天错误：{e.Message}");
                    // 显示错误消息到聊天界面
                    _currentAiContent = $"❌ 请求失败：{e.Message}";
                    UpdateMarkdownContent(_currentAiContent);
                });
            };
        }

        #region 初始化与基础配置
        private void InitializeApp()
        {
            // 初始化 UI 缓存
            _chatPanel = ChatPanel;
                    
            // 初始化 HTTP 客户端
            _httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            // 配置服务已在构造函数中初始化，这里只需加载配置
            _configService.LoadConfiguration();
            _configService.LoadModelsConfiguration();
            // 生成合规的会话 ID
            GenerateNewSession();
            // 初始化 Markdown 渲染
            _markdownPipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                .UseSoftlineBreakAsHardlineBreak()
                .Build();
            // 初始化会话列表
            InitializeSessionList();
            // 更新 UI
            UpdateAgentSelectionUI();
            AddDebugLog("应用初始化完成");
        }
        
        /// <summary>
        /// 更新平台和智能体选择 UI
        /// </summary>
        private void UpdateAgentSelectionUI()
        {
            var platformNames = _configService.GetPlatformNames();
            var modelProviderNames = _configService.GetModelProviderNames();
            var currentPlatform = _configService.GetCurrentPlatform();
            var currentAgent = _configService.GetCurrentAgent();
            var currentModelProvider = _configService.GetCurrentModelProvider();
            var currentModel = _configService.GetCurrentModel();
            var config = _configService.GetConfiguration();
            var modelsConfig = _configService.GetModelsConfiguration();
            
            Dispatcher.Invoke(() =>
            {
                // 合并智能体平台和模型厂商到一个列表
                var allOptions = new List<string>();
                allOptions.AddRange(platformNames);
                allOptions.AddRange(modelProviderNames);
                
                // 填充平台下拉框
                PlatformComboBox.ItemsSource = allOptions;
                
                // 设置当前选中的项
                if (!string.IsNullOrEmpty(config.CurrentPlatform))
                {
                    PlatformComboBox.SelectedItem = config.CurrentPlatform;
                }
                else if (!string.IsNullOrEmpty(modelsConfig.CurrentProvider))
                {
                    PlatformComboBox.SelectedItem = modelsConfig.CurrentProvider;
                }
                
                // 填充智能体/模型下拉框
                if (currentPlatform != null)
                {
                    var agentNames = currentPlatform.Agents.Select(a => a.AgentName).ToList();
                    AgentComboBox.ItemsSource = agentNames;
                    AgentComboBox.SelectedItem = config.CurrentAgent;
                }
                else if (currentModelProvider != null)
                {
                    var modelNames = _configService.GetModelNames(currentModelProvider.ProviderName);
                    AgentComboBox.ItemsSource = modelNames;
                    AgentComboBox.SelectedItem = modelsConfig.CurrentModel;
                }
                
                // 更新状态栏
                if (currentAgent != null)
                {
                    StatusText.Text = $"当前：{currentPlatform?.PlatformName} - {currentAgent.AgentName}";
                }
                else if (currentModel != null)
                {
                    StatusText.Text = $"当前：{currentModelProvider?.ProviderName} - {currentModel.ModelName}";
                }
            });
        }

        /// <summary>
        /// 初始化会话列表
        /// </summary>
        private void InitializeSessionList()
        {
            // 创建第一个会话
            var firstSession = new SessionInfo
            {
                Title = "新会话 1",
                SessionId = _sessionId,
                VisitorBizId = _visitorBizId
            };
            _sessions.Add(firstSession);
            _currentSessionId = firstSession.Id;
            
            SessionListBox.ItemsSource = _sessions;
            SessionListBox.SelectedIndex = 0;
        }

        /// <summary>
        /// 删除会话
        /// </summary>
        private void DeleteSession(string sessionId)
        {
            var session = _sessions.FirstOrDefault(s => s.Id == sessionId);
            if (session == null) return;

            // 如果只剩一个会话，不允许删除
            if (_sessions.Count <= 1)
            {
                MessageBox.Show("至少保留一个会话", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 删除会话
            _sessions.Remove(session);
            
            // 如果删除的是当前会话，切换到第一个会话
            if (session.Id == _currentSessionId)
            {
                SwitchToSession(_sessions[0]);
            }
            
            // 刷新列表
            RefreshSessionList();
            AddDebugLog($"【删除会话】{session.Title}");
        }

        /// <summary>
        /// 导出会话
        /// </summary>
        private void ExportSession(SessionInfo session)
        {
            if (session == null) return;

            var dialog = new SaveFileDialog
            {
                FileName = $"{session.Title}.md",
                Filter = "Markdown文件 (*.md)|*.md|文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
                Title = "导出对话记录"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"# {session.Title}");
                    sb.AppendLine($"创建时间: {session.CreatedAt:yyyy-MM-dd HH:mm:ss}");
                    sb.AppendLine($"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                    sb.AppendLine();
                    sb.AppendLine("_对话内容请手动从对话区域复制_");
                    
                    File.WriteAllText(dialog.FileName, sb.ToString(), Encoding.UTF8);
                    MessageBox.Show("导出成功！\n\n注意：对话内容请手动从对话区域复制", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    AddDebugLog($"【导出会话】{session.Title} -> {dialog.FileName}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"导出失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        /// <summary>
        /// 删除会话按钮点击
        /// </summary>
        private void DeleteSessionButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string sessionId)
            {
                DeleteSession(sessionId);
            }
        }

        #region 会话名称编辑
        private TextBox _currentEditingTextBox = null;
        private SessionInfo _currentEditingSession = null;

        /// <summary>
        /// 双击会话名称开始编辑
        /// </summary>
        private void TitleTextBlock_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) // 双击
            {
                StartEditingSessionTitle(sender as TextBlock);
            }
        }

        /// <summary>
        /// 开始编辑会话标题
        /// </summary>
        private void StartEditingSessionTitle(TextBlock textBlock)
        {
            if (textBlock == null) return;

            // 获取当前项的Grid
            var grid = textBlock.Parent as Grid;
            if (grid == null) return;

            // 在Grid的子元素中查找TextBox（通过遍历而不是FindName）
            TextBox textBox = null;
            foreach (var child in grid.Children)
            {
                if (child is TextBox tb && tb.Visibility == Visibility.Collapsed)
                {
                    textBox = tb;
                    break;
                }
            }
            if (textBox == null) return;

            // 获取当前会话
            if (textBlock.DataContext is SessionInfo session)
            {
                _currentEditingSession = session;
                _currentEditingTextBox = textBox;

                // 切换到编辑模式
                textBlock.Visibility = Visibility.Collapsed;
                textBox.Visibility = Visibility.Visible;
                textBox.Text = session.Title;
                textBox.Focus();
                textBox.SelectAll();
            }
        }

        /// <summary>
        /// 文本框按键处理
        /// </summary>
        private void TitleTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                FinishEditingSessionTitle();
            }
            else if (e.Key == Key.Escape)
            {
                CancelEditingSessionTitle();
            }
        }

        /// <summary>
        /// 文本框失去焦点
        /// </summary>
        private void TitleTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            FinishEditingSessionTitle();
        }

        /// <summary>
        /// 完成编辑
        /// </summary>
        private void FinishEditingSessionTitle()
        {
            if (_currentEditingTextBox != null && _currentEditingSession != null)
            {
                string newTitle = _currentEditingTextBox.Text.Trim();
                if (!string.IsNullOrEmpty(newTitle))
                {
                    _currentEditingSession.Title = newTitle;
                    AddDebugLog($"【重命名会话】{_currentEditingSession.Title}");
                }

                // 切换回显示模式
                _currentEditingTextBox.Visibility = Visibility.Collapsed;
                var grid = _currentEditingTextBox.Parent as Grid;
                
                // 在Grid的子元素中查找TextBlock（通过遍历）
                TextBlock textBlock = null;
                foreach (var child in grid.Children)
                {
                    if (child is TextBlock tb && tb.Visibility == Visibility.Collapsed)
                    {
                        textBlock = tb;
                        break;
                    }
                }
                if (textBlock != null)
                {
                    textBlock.Visibility = Visibility.Visible;
                }

                _currentEditingTextBox = null;
                _currentEditingSession = null;
            }
        }

        /// <summary>
        /// 取消编辑
        /// </summary>
        private void CancelEditingSessionTitle()
        {
            if (_currentEditingTextBox != null)
            {
                // 切换回显示模式，不保存修改
                _currentEditingTextBox.Visibility = Visibility.Collapsed;
                var grid = _currentEditingTextBox.Parent as Grid;
                
                // 在Grid的子元素中查找TextBlock（通过遍历）
                TextBlock textBlock = null;
                foreach (var child in grid.Children)
                {
                    if (child is TextBlock tb && tb.Visibility == Visibility.Collapsed)
                    {
                        textBlock = tb;
                        break;
                    }
                }
                if (textBlock != null)
                {
                    textBlock.Visibility = Visibility.Visible;
                }

                _currentEditingTextBox = null;
                _currentEditingSession = null;
            }
        }
        #endregion

        #region 右键菜单事件
        /// <summary>
        /// 预览鼠标右键按下 - 提前设置标志防止侧边栏收缩
        /// </summary>
        private void SessionItem_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            _isContextMenuOpen = true;
        }

        /// <summary>
        /// 右键菜单打开
        /// </summary>
        private void SessionContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            _isContextMenuOpen = true;
        }

        /// <summary>
        /// 右键菜单关闭
        /// </summary>
        private void SessionContextMenu_Closed(object sender, RoutedEventArgs e)
        {
            _isContextMenuOpen = false;
        }

        /// <summary>
        /// 右键菜单 - 重命名会话
        /// </summary>
        private void RenameSessionMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.Tag is SessionInfo session)
            {
                // 先选中该会话
                SwitchToSession(session);
                
                // 找到对应的ListBoxItem
                var listBoxItem = FindListBoxItemForSession(session);
                if (listBoxItem != null)
                {
                    // 在ListBoxItem中查找TextBlock
                    var textBlock = FindVisualChild<TextBlock>(listBoxItem, "TitleTextBlock");
                    if (textBlock != null)
                    {
                        StartEditingSessionTitle(textBlock);
                    }
                }
            }
        }

        /// <summary>
        /// 右键菜单 - 删除会话
        /// </summary>
        private void DeleteSessionMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.Tag is SessionInfo session)
            {
                DeleteSession(session.Id);
            }
        }

        /// <summary>
        /// 右键菜单 - 导出对话
        /// </summary>
        private void ExportSessionMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.Tag is SessionInfo session)
            {
                ExportSession(session);
            }
        }

        /// <summary>
        /// 查找会话对应的ListBoxItem
        /// </summary>
        private ListBoxItem FindListBoxItemForSession(SessionInfo session)
        {
            if (session == null) return null;
            
            // 遍历ListBox的所有项
            for (int i = 0; i < SessionListBox.Items.Count; i++)
            {
                if (SessionListBox.Items[i] is SessionInfo item && item.Id == session.Id)
                {
                    return SessionListBox.ItemContainerGenerator.ContainerFromIndex(i) as ListBoxItem;
                }
            }
            return null;
        }

        /// <summary>
        /// 在视觉树中查找指定名称的子元素
        /// </summary>
        private T FindVisualChild<T>(DependencyObject parent, string name) where T : FrameworkElement
        {
            if (parent == null) return null;
            
            int childCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childCount; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                
                if (child is T typedChild && typedChild.Name == name)
                {
                    return typedChild;
                }
                
                var result = FindVisualChild<T>(child, name);
                if (result != null) return result;
            }
            return null;
        }
        
        // 重载版本：查找第一个匹配类型的子控件
        private T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            
            int childCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childCount; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                
                if (child is T typedChild)
                {
                    return typedChild;
                }
                
                var result = FindVisualChild<T>(child);
                if (result != null) return result;
            }
            return null;
        }
        #endregion

        /// <summary>
        /// 刷新会话列表显示
        /// </summary>
        private void RefreshSessionList()
        {
            // 保存当前选中项
            var selectedId = _currentSessionId;
            
            SessionListBox.ItemsSource = null;
            SessionListBox.ItemsSource = _sessions;
            
            // 同时更新收缩状态的会话列表
            CollapsedSessionList.ItemsSource = null;
            CollapsedSessionList.ItemsSource = _sessions;
            
            // 恢复选中状态
            var selectedSession = _sessions.FirstOrDefault(s => s.Id == selectedId);
            if (selectedSession != null)
            {
                SessionListBox.SelectedItem = selectedSession;
            }
            else if (_sessions.Count > 0)
            {
                SessionListBox.SelectedIndex = 0;
            }
        }

        #region 侧边栏展开/收缩
        private bool _isSidebarExpanded = false;
        private bool _isContextMenuOpen = false;

        /// <summary>
        /// 鼠标进入侧边栏 - 展开
        /// </summary>
        private void Sidebar_MouseEnter(object sender, MouseEventArgs e)
        {
            if (!_isSidebarExpanded)
            {
                _isSidebarExpanded = true;
                
                // 直接设置宽度展开
                SidebarColumn.Width = new GridLength(250);
                
                // 显示展开内容，隐藏图标
                CollapsedIconsPanel.Visibility = Visibility.Collapsed;
                ExpandedContentPanel.Visibility = Visibility.Visible;
            }
        }

        /// <summary>
        /// 鼠标离开侧边栏 - 收缩
        /// </summary>
        private void Sidebar_MouseLeave(object sender, MouseEventArgs e)
        {
            // 如果右键菜单打开，不收缩
            if (_isContextMenuOpen) return;
            
            if (_isSidebarExpanded)
            {
                _isSidebarExpanded = false;
                
                // 直接设置宽度收缩
                SidebarColumn.Width = new GridLength(50);
                
                // 切换显示
                CollapsedIconsPanel.Visibility = Visibility.Visible;
                ExpandedContentPanel.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>
        /// 设置上下文菜单状态
        /// </summary>
        public void SetContextMenuState(bool isOpen)
        {
            _isContextMenuOpen = isOpen;
        }

        /// <summary>
        /// 点击平台图标
        /// </summary>
        private void PlatformIcon_Click(object sender, RoutedEventArgs e)
        {
            // 手动展开侧边栏
            Sidebar_MouseEnter(null, null);
            PlatformComboBox.Focus();
        }

        /// <summary>
        /// 点击智能体图标
        /// </summary>
        private void AgentIcon_Click(object sender, RoutedEventArgs e)
        {
            // 手动展开侧边栏
            Sidebar_MouseEnter(null, null);
            AgentComboBox.Focus();
        }

        /// <summary>
        /// 点击收缩状态的会话按钮
        /// </summary>
        private void CollapsedSessionButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string sessionId)
            {
                var session = _sessions.FirstOrDefault(s => s.Id == sessionId);
                if (session != null)
                {
                    SwitchToSession(session);
                }
            }
        }
        #endregion

        /// <summary>
        /// 切换到指定会话
        /// </summary>
        private void SwitchToSession(SessionInfo session)
        {
            _currentSessionId = session.Id;
            _sessionId = session.SessionId;
            _visitorBizId = session.VisitorBizId;
            
            // 清空聊天区域（实际应该加载历史记录）
            _chatPanel.Children.Clear();
            
            // 添加欢迎消息
            var welcomeText = new TextBlock
            {
                Text = $"切换到 {session.Title}",
                Foreground = new SolidColorBrush(Color.FromRgb(153, 153, 153)),
                FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 20, 0, 20)
            };
            _chatPanel.Children.Add(welcomeText);
            
            StatusText.Text = $"当前会话: {session.Title}";
            AddDebugLog($"【切换会话】{session.Title}, session_id={session.SessionId}");
        }

        private void GenerateNewSession()
        {
            // 使用GUID+时间戳，确保绝对唯一
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var guid = Guid.NewGuid().ToString("N").Substring(0, 16);
            _sessionId = $"sess_{guid}_{timestamp}";
            _visitorBizId = $"vis_{Guid.NewGuid().ToString("N").Substring(0, 16)}";
            _requestId = Guid.NewGuid().ToString();
            // 限制长度在64以内
            if (_sessionId.Length > 64) _sessionId = _sessionId.Substring(0, 64);
            if (_visitorBizId.Length > 64) _visitorBizId = _visitorBizId.Substring(0, 64);
            AddDebugLog($"【全新会话】session_id={_sessionId}");
        }

        private void AddDebugLog(string message)
        {
            var log = $"[{DateTime.Now:HH:mm:ss}] {message}";
            _debugLogs.Add(log);
            System.Diagnostics.Debug.WriteLine(log);
        }
        #endregion

        #region 智能体切换事件
        private void PlatformComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (PlatformComboBox.SelectedItem == null) return;
            string selectedName = PlatformComboBox.SelectedItem.ToString();
            
            // 检查是智能体平台还是模型厂商
            var platform = _configService.GetPlatformNames().Contains(selectedName);
            
            if (platform)
            {
                // 智能体平台
                var agentNames = _configService.GetAgentNames(selectedName);
                if (agentNames.Any())
                {
                    AgentComboBox.ItemsSource = agentNames;
                    AgentComboBox.SelectedItem = agentNames.First();
                }
            }
            else
            {
                // 模型厂商
                var modelNames = _configService.GetModelNames(selectedName);
                if (modelNames.Any())
                {
                    AgentComboBox.ItemsSource = modelNames;
                    AgentComboBox.SelectedItem = modelNames.First();
                }
            }
        }

        private void AgentComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (AgentComboBox.SelectedItem == null || PlatformComboBox.SelectedItem == null) return;
            string selectedName = PlatformComboBox.SelectedItem.ToString();
            string agentOrModelName = AgentComboBox.SelectedItem.ToString();
            
            // 检查是智能体平台还是模型厂商
            var platform = _configService.GetPlatformNames().Contains(selectedName);
            
            if (platform)
            {
                // 智能体
                _configService.SetCurrentAgent(selectedName, agentOrModelName);
                var agent = _configService.GetCurrentAgent();
                var platformObj = _configService.GetCurrentPlatform();
                if (agent != null)
                {
                    StatusText.Text = $"当前: {platformObj?.PlatformName} - {agent.AgentName}";
                    AddDebugLog($"切换到: {platformObj?.PlatformName} - {agent.AgentName}");
                }
            }
            else
            {
                // 模型
                _configService.SetCurrentModel(selectedName, agentOrModelName);
                var model = _configService.GetCurrentModel();
                var provider = _configService.GetCurrentModelProvider();
                if (model != null)
                {
                    StatusText.Text = $"当前: {provider?.ProviderName} - {model.ModelName}";
                    AddDebugLog($"切换到: {provider?.ProviderName} - {model.ModelName}");
                }
            }
        }

        private void ConfigButton_Click(object sender, RoutedEventArgs e)
        {
            var configWindow = new EmbeddedGPT.Windows.Common.AgentConfigWindow(_configService);
            configWindow.Owner = this;
            if (configWindow.ShowDialog() == true)
            {
                _configService.LoadConfiguration();
                _configService.LoadModelsConfiguration();
                UpdateAgentSelectionUI();
                AddDebugLog("配置已更新");
            }
        }
        #endregion

        #region 文档数据管理
        private void ClearDocumentData()
        {
            _parsedDocId = string.Empty;
            _selectedDocPath = null;
            _cosCredential = null;
            AddDebugLog("【文档清空】所有文档数据已清除");
        }
        #endregion

        #region 核心问答功能
        private void InputTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && !Keyboard.IsKeyDown(Key.LeftShift))
            {
                e.Handled = true;
                _ = SendMessage();
            }
        }

        private void InputTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (InputTextBox.Text == "请输入您的问题...")
            {
                InputTextBox.Text = "";
                InputTextBox.Foreground = Brushes.Black;
            }
        }

        private void InputTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(InputTextBox.Text))
            {
                InputTextBox.Text = "请输入您的问题...";
                InputTextBox.Foreground = new SolidColorBrush(Color.FromRgb(153, 153, 153));
            }
        }

        private async Task SendMessage()
        {
            var userMessage = InputTextBox.Text.Trim();
            if (string.IsNullOrEmpty(userMessage))
                return;

            // 【日志】记录发送消息
            FileLogger.Info("========================================");
            FileLogger.Info($"[发送] 用户消息: {userMessage}");
            
            var chatType = _unifiedChatService.GetCurrentChatType();
            var chatName = _unifiedChatService.GetCurrentChatName();
            FileLogger.Info($"[发送] 对话类型: {chatType}");
            FileLogger.Info($"[发送] 对话对象: {chatName}");
            
            // 获取当前平台和智能体信息
            var platform = _configService.GetCurrentPlatform();
            var agent = _configService.GetCurrentAgent();
            
            if (platform != null)
            {
                FileLogger.Info($"[发送] 平台信息:");
                FileLogger.Info($"  - 平台名称: {platform.PlatformName}");
                FileLogger.Info($"  - 基础端点: {platform.BaseEndpoint}");
                FileLogger.Info($"  - 认证类型: {platform.AuthType}");
                
                if (platform.AuthType == "Token")
                {
                    FileLogger.Info($"  - 认证端点: {platform.AuthEndpoint}");
                    FileLogger.Info($"  - 用户名: {platform.Username}");
                    FileLogger.Info($"  - Domain: {platform.Domain}");
                    FileLogger.Info($"  - TenantId: {platform.TenantId}");
                }
                
                if (platform.Endpoints != null)
                {
                    FileLogger.Info($"  - ChatEndpoint: {platform.Endpoints.ChatEndpoint}");
                }
            }
            
            if (agent != null)
            {
                FileLogger.Info($"[发送] 智能体信息:");
                FileLogger.Info($"  - 智能体名称: {agent.AgentName}");
                FileLogger.Info($"  - AppKey: {agent.AppKey}");
                FileLogger.Info($"  - AgentId: {agent.AgentId}");
            }
            
            FileLogger.Info("========================================");

            // 【重置】清空累加器，准备接收新的 AI 回复
            _currentAiContent = "";
            _currentMarkdownViewer = null;  // 确保下次会创建新的消息框

            
            
            InputTextBox.Clear();
            AddUserMessage(userMessage);
            
           
            // 【新增】设置 AI 处理状态
            _isAIProcessing = true;
            
            // 重置状态
            _currentAiContent = string.Empty;
            _cachedReferences = null;
            _requestCts?.Cancel();
            _requestCts = new CancellationTokenSource();

            // 【修改】切换按钮为停止状态
            SendButton.Content = "⏹ 停止";
            SendButton.Style = FindResource("StopButtonStyle") as Style;
            SendButton.ToolTip = "点击停止 AI 生成";
            SendButton.IsEnabled = true;  // 【重要】确保按钮可用
            SendButton.UpdateLayout();  // 强制刷新 UI
            
            StatusText.Text = "AI 思考中...";
            LoadingProgress.Visibility = Visibility.Visible;

            AddDebugLog($"发送问答请求: {userMessage}");
            AddDebugLog($"当前文档状态: _parsedDocId='{_parsedDocId}'");
            AddDebugLog($"当前会话: session_id='{_sessionId}'");
            AddDebugLog($"当前对话类型: {_unifiedChatService.GetCurrentChatType()}");

            try
            {
                bool hasDoc = !string.IsNullOrWhiteSpace(_parsedDocId) &&
                             !string.IsNullOrWhiteSpace(_selectedDocPath) &&
                             _cosCredential != null;
                AddDebugLog($"【发送】hasDoc={hasDoc}");

                DocFileInfo? docFileInfo = null;
                if (hasDoc)
                {
                    docFileInfo = new DocFileInfo
                    {
                        DocId = _parsedDocId,
                        FileName = Path.GetFileName(_selectedDocPath),
                        FileType = Path.GetExtension(_selectedDocPath).TrimStart('.'),
                        FileSize = new FileInfo(_selectedDocPath).Length.ToString(),
                        FileUrl = $"https://{_cosCredential.Bucket}.{_cosCredential.Type}.{_cosCredential.Region}.myqcloud.com{_cosCredential.UploadPath}"
                    };
                    AddDebugLog($"【附加文档】doc_id={_parsedDocId}");
                }

                await _unifiedChatService.SendMessageAsync(
                    userMessage,
                    _sessionId,
                    _visitorBizId,
                    _requestId,
                    null,
                    _parsedDocId,
                    docFileInfo,
                    _requestCts.Token);
            }
            catch (OperationCanceledException)
            {
                FileLogger.Warn("[发送] 用户取消请求");
                AddDebugLog("用户取消请求");
                await Dispatcher.InvokeAsync(() =>
                {
                    // 【修改】清除 AI 处理状态，恢复按钮为发送状态
                    _isAIProcessing = false;
                    SendButton.Content = "发送";
                    SendButton.Style = FindResource("SendButtonStyle") as Style;
                    SendButton.ToolTip = "点击停止 AI 生成";
                    SendButton.IsEnabled = true;  // 【重要】重新启用按钮
                    
                    StatusText.Text = "已停止";
                    LoadingProgress.Visibility = Visibility.Collapsed;
                    
                    // 【关键】清除 viewer，防止后续消息继续更新 UI
                    _currentMarkdownViewer = null;
                    UpdateMarkdownContent("[用户已停止生成]");
                });
            }
            catch (Exception ex)
            {
                FileLogger.Error($"[发送] 问答异常: {ex.Message}");
                FileLogger.Error($"[发送] 堆栈跟踪: {ex.StackTrace}");
                AddDebugLog($"问答异常：{ex.Message}");
                await Dispatcher.InvokeAsync(() =>
                {
                    // 【修改】清除 AI 处理状态，恢复按钮为发送状态
                    _isAIProcessing = false;
                    SendButton.Content = "发送";
                    SendButton.Style = FindResource("SendButtonStyle") as Style;
                    SendButton.ToolTip = "点击发送消息";
                    SendButton.IsEnabled = true;  // 【重要】重新启用按钮
                    
                    StatusText.Text = "错误";
                    UpdateMarkdownContent($"[❌ 错误：{ex.Message}]");
                });
            }
            finally
            {
                await Task.Delay(300);
                await Dispatcher.InvokeAsync(() =>
                {
                    // 【修改】清除 AI 处理状态，恢复按钮为发送状态
                    _isAIProcessing = false;
                    SendButton.Content = "发送";
                    SendButton.Style = FindResource("SendButtonStyle") as Style;
                    SendButton.ToolTip = "点击发送消息";
                    SendButton.IsEnabled = true;  // 【重要】重新启用按钮
                    
                    LoadingProgress.Visibility = Visibility.Collapsed;
                    StatusText.Text = _unifiedChatService.GetCurrentChatName();
                });
            }
        }
        // ========== 【修改结束】 ==========

        private void SendButton_Click(object sender, RoutedEventArgs e)
        {
            // 【修改】根据 AI 处理状态决定是发送还是停止
            if (_isAIProcessing)
            {
                // AI 正在处理，执行停止操作
                AddDebugLog("=== 用户点击停止按钮 ===");
                
                // 【关键】设置停止标志，立即阻止 UI 更新
                _isStopped = true;
                
                // 【关键】立即取消，不等待
                _requestCts?.Cancel();
                
                _httpClient?.CancelPendingRequests();
                
                // 【新增】立即清除 MarkdownViewer，阻止后续更新
                _currentMarkdownViewer = null;
                
                AddDebugLog("=== 已停止 AI 回复和 UI 更新 ===");
            }
            else
            {
                // AI 未处理，执行发送操作
                // 【重要】检查输入框内容是否有效
                var userMessage = InputTextBox.Text?.Trim();
                if (string.IsNullOrEmpty(userMessage) || userMessage == "请输入您的问题...")
                {
                    return;
                }
                
                // 【重置】停止标志
                _isStopped = false;
                
                _ = SendMessage();
            }
        }

        private void NewSession_Click(object sender, RoutedEventArgs e)
        {
            // 停止任务
            _requestCts?.Cancel();
            
            // 保存当前会话的sessionId和visitorBizId
            var currentSession = _sessions.FirstOrDefault(s => s.Id == _currentSessionId);
            if (currentSession != null)
            {
                currentSession.SessionId = _sessionId;
                currentSession.VisitorBizId = _visitorBizId;
            }
            
            // 创建新会话
            var newSessionNumber = _sessions.Count + 1;
            var newSession = new SessionInfo
            {
                Title = $"新会话 {newSessionNumber}",
                SessionId = $"sess_{Guid.NewGuid().ToString("N").Substring(0, 16)}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
                VisitorBizId = $"vis_{Guid.NewGuid().ToString("N").Substring(0, 16)}"
            };
            
            // 限制长度在64以内
            if (newSession.SessionId.Length > 64) newSession.SessionId = newSession.SessionId.Substring(0, 64);
            if (newSession.VisitorBizId.Length > 64) newSession.VisitorBizId = newSession.VisitorBizId.Substring(0, 64);
            
            _sessions.Add(newSession);
            _currentSessionId = newSession.Id;
            _sessionId = newSession.SessionId;
            _visitorBizId = newSession.VisitorBizId;
            
            // 刷新列表并选中新会话
            RefreshSessionList();
            SessionListBox.SelectedItem = newSession;
            
            // 清空聊天区域
            _chatPanel.Children.Clear();
            _debugLogs.Clear();
            
            // 添加欢迎消息
            var welcomeText = new TextBlock
            {
                Text = "开始新的对话吧！",
                Foreground = new SolidColorBrush(Color.FromRgb(153, 153, 153)),
                FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 40, 0, 0)
            };
            _chatPanel.Children.Add(welcomeText);
            
            StatusText.Text = $"新会话: {newSession.Title}";
            AddDebugLog($"【新建会话】{newSession.Title}, session_id={newSession.SessionId}");
        }

        /// <summary>
        /// 会话列表选择改变
        /// </summary>
        private void SessionListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SessionListBox.SelectedItem is SessionInfo selectedSession)
            {
                if (selectedSession.Id != _currentSessionId)
                {
                    // 保存当前会话状态
                    var currentSession = _sessions.FirstOrDefault(s => s.Id == _currentSessionId);
                    if (currentSession != null)
                    {
                        currentSession.SessionId = _sessionId;
                        currentSession.VisitorBizId = _visitorBizId;
                    }
                    
                    // 切换到新会话
                    SwitchToSession(selectedSession);
                }
            }
        }

        private void ClearChat_Click(object sender, RoutedEventArgs e)
        {
            _requestCts?.Cancel();
            _chatPanel.Children.Clear();
            StatusText.Text = "对话已清空";
        }

        /// <summary>
        /// 打开百度浏览器
        /// </summary>
        private void OpenBrowserButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 使用默认浏览器打开github
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://github.com/Hejun1998/",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"无法打开浏览器：{ex.Message}", "错误", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 导出对话记录
        /// </summary>
        private void ExportChat_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 获取当前会话名称
                var currentSession = _sessions.FirstOrDefault(s => s.Id == _currentSessionId);
                string defaultFileName = $"{currentSession?.Title ?? "对话记录"}_{DateTime.Now:yyyyMMdd_HHmmss}.md";

                // 创建保存对话框
                var saveDialog = new SaveFileDialog
                {
                    Filter = "Markdown文件|*.md|文本文件|*.txt|所有文件|*.*",
                    Title = "导出对话记录",
                    FileName = defaultFileName,
                    DefaultExt = "md"
                };

                if (saveDialog.ShowDialog() != true)
                {
                    return;
                }

                // 构建导出内容
                var exportContent = new StringBuilder();
                exportContent.AppendLine($"# {currentSession?.Title ?? "对话记录"}");
                exportContent.AppendLine();
                exportContent.AppendLine($"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                exportContent.AppendLine();
                exportContent.AppendLine("---");
                exportContent.AppendLine();

                // 遍历所有消息
                foreach (var child in _chatPanel.Children)
                {
                    if (child is Grid messageGrid)
                    {
                        // 查找消息内容
                        var messageContent = ExtractMessageContent(messageGrid);
                        if (!string.IsNullOrEmpty(messageContent))
                        {
                            exportContent.AppendLine(messageContent);
                            exportContent.AppendLine();
                        }
                    }
                }

                // 写入文件
                File.WriteAllText(saveDialog.FileName, exportContent.ToString(), Encoding.UTF8);

                StatusText.Text = "对话已导出";
                AddDebugLog($"【导出对话】{saveDialog.FileName}");
                MessageBox.Show($"对话记录已导出到:\n{saveDialog.FileName}", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AddDebugLog($"导出对话失败: {ex.Message}");
                MessageBox.Show($"导出失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 从消息Grid中提取内容
        /// </summary>
        private string ExtractMessageContent(Grid messageGrid)
        {
            var result = new StringBuilder();

            // 遍历Grid的所有子元素
            foreach (var child in messageGrid.Children)
            {
                if (child is Border border && border.Child is StackPanel panel)
                {
                    foreach (var panelChild in panel.Children)
                    {
                        if (panelChild is TextBox textBox)
                        {
                            // 用户消息
                            result.AppendLine($"**用户:** {textBox.Text}");
                            return result.ToString();
                        }
                        else if (panelChild is FlowDocumentScrollViewer docViewer)
                        {
                            // AI消息
                            var docText = new TextRange(docViewer.Document.ContentStart, docViewer.Document.ContentEnd).Text;
                            result.AppendLine($"**AI:** {docText}");
                            return result.ToString();
                        }
                    }
                }
            }

            return result.ToString();
        }
        #endregion

        #region 链接处理功能

        /// <summary>
        /// 将 FlowDocument 中的纯文本 URL 转换为可点击链接
        /// </summary>
        private void ConvertUrlsToLinks(FlowDocument document)
        {
            FlowDocumentUrlHelper.ConvertUrlsToLinks(document);
        }

        #endregion

        #region UI渲染逻辑
        private void AddUserMessage(string message)
        {
            // 创建水平布局容器（头像 + 消息气泡）
            var container = new Grid
            {
                Margin = new Thickness(10, 8, 10, 8)
            };
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // 用户头像
            var avatarBorder = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(18),
                Background = new SolidColorBrush(Color.FromRgb(33, 150, 243)),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(8, 0, 0, 0)
            };
            var avatarText = new TextBlock
            {
                Text = "👤",
                FontSize = 18,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            avatarBorder.Child = avatarText;

            // 消息气泡
            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(149, 236, 105)),
                CornerRadius = new CornerRadius(12, 12, 2, 12),
                Padding = new Thickness(12, 10, 12, 10),
                MaxWidth = 500,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var contentPanel = new StackPanel();

            // 使用 TextBox 替代 TextBlock，支持文本选择和复制
            var textBox = new TextBox
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 14,
                Foreground = Brushes.Black,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                IsReadOnly = true,
                IsReadOnlyCaretVisible = false,
                SelectionBrush = new SolidColorBrush(Color.FromRgb(0, 120, 215)),
                SelectionOpacity = 0.4,
                Padding = new Thickness(0)
            };
            contentPanel.Children.Add(textBox);

            // 时间戳
            var timeText = new TextBlock
            {
                Text = DateTime.Now.ToString("HH:mm"),
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100)),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 4, 0, 0)
            };
            contentPanel.Children.Add(timeText);

            border.Child = contentPanel;

            // 占位符（左侧空白）
            var placeholder = new Border { Width = 44 };

            Grid.SetColumn(placeholder, 0);
            Grid.SetColumn(border, 1);
            Grid.SetColumn(avatarBorder, 2);

            container.Children.Add(placeholder);
            container.Children.Add(border);
            container.Children.Add(avatarBorder);

            ChatPanel.Children.Add(container);
            ChatScrollViewer.ScrollToEnd();
        }

        private void CreateAiMessageBubble()
        {
            System.Diagnostics.Debug.WriteLine($"[CreateAiMessageBubble] 开始创建，ChatPanel 当前有 {_chatPanel.Children.Count} 个元素");
            
            // 创建水平布局容器（头像 + 消息气泡）
            var container = new Grid
            {
                Margin = new Thickness(10, 8, 10, 8)
            };
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // AI 头像
            var avatarBorder = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(18),
                Background = new SolidColorBrush(Color.FromRgb(156, 39, 176)),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 8, 0)
            };
            var avatarText = new TextBlock
            {
                Text = "🤖",
                FontSize = 18,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            avatarBorder.Child = avatarText;

            // 消息内容面板
            var mainPanel = new StackPanel();
            _currentMarkdownViewer = new FlowDocumentScrollViewer
            {
                // 【移除 MaxHeight 限制，让内容自然撑开】
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,  // 禁用内部滚动
                Document = new FlowDocument
                {
                    FontSize = 14,
                    FontFamily = new FontFamily("Segoe UI, Microsoft YaHei"),
                    PagePadding = new Thickness(0),
                    Background = Brushes.Transparent
                }
            };
            // 【重要】禁用延迟滚动以支持实时更新
            ScrollViewer.SetIsDeferredScrollingEnabled(_currentMarkdownViewer, false);
                        
            // 禁用动画以实现即时滚动
            _currentMarkdownViewer.Loaded += (s, e) =>
            {
                var scrollViewer = FindVisualChild<System.Windows.Controls.ScrollViewer>(_currentMarkdownViewer);
                if (scrollViewer != null)
                {
                    scrollViewer.ScrollChanged += (ss, ee) => {
                        // 已禁用调试日志
                    };
                }
            };

            mainPanel.Children.Add(_currentMarkdownViewer);
            _currentReferencesPanel = new StackPanel
            {
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _currentReferencesPanel.Children.Add(new TextBlock
            {
                Text = "📚 参考来源",
                FontWeight = FontWeights.Bold,
                FontSize = 12,
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 0, 0, 5)
            });
            mainPanel.Children.Add(_currentReferencesPanel);

            // 时间戳
            var timeText = new TextBlock
            {
                Text = DateTime.Now.ToString("HH:mm"),
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 0)
            };
            mainPanel.Children.Add(timeText);

            // 消息气泡
            _currentAiBubble = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(12, 12, 12, 2),
                Padding = new Thickness(12, 10, 12, 10),
                MaxWidth = 500,
                BorderBrush = new SolidColorBrush(Color.FromRgb(230, 230, 230)),
                BorderThickness = new Thickness(1),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    ShadowDepth = 1,
                    BlurRadius = 4,
                    Opacity = 0.1
                },
                Child = mainPanel
            };

            // 占位符（右侧空白）
            var placeholder = new Border { Width = 44 };

            Grid.SetColumn(avatarBorder, 0);
            Grid.SetColumn(_currentAiBubble, 1);
            Grid.SetColumn(placeholder, 2);

            container.Children.Add(avatarBorder);
            container.Children.Add(_currentAiBubble);
            container.Children.Add(placeholder);

            _chatPanel.Children.Add(container);
            ChatScrollViewer.ScrollToEnd();
        }

        private void UpdateMarkdownContent(string markdownText)
        {
            if (string.IsNullOrEmpty(markdownText) || _currentMarkdownViewer == null)
            {
                return;
            }
        
            try
            {
                // 【优化】流式更新期间只显示纯文本，完成后再渲染 Markdown
                // 判断是否还在流式传输中（没有明确的结束标记）
                var isStreaming = _isAIProcessing;  // 使用 AI 处理状态作为判断依据
                
                if (isStreaming)
                {
                    // 流式期间：直接修改现有文档的第一个段落
                    var doc = _currentMarkdownViewer.Document;
                    if (doc == null)
                    {
                        // 创建新文档
                        doc = new FlowDocument();
                        doc.Background = Brushes.Transparent;
                        doc.PagePadding = new Thickness(0);
                        _currentMarkdownViewer.Document = doc;
                    }
                    
                    // 查找或创建第一个段落
                    var paragraph = doc.Blocks.FirstBlock as Paragraph;
                    if (paragraph == null)
                    {
                        paragraph = new Paragraph();
                        doc.Blocks.Add(paragraph);
                    }
                    
                    // 【关键修改】直接替换整个 Run 对象，确保 UI 刷新
                    var run = new System.Windows.Documents.Run(markdownText);
                    paragraph.Inlines.Clear();
                    paragraph.Inlines.Add(run);
                    
                    // 【强制立即渲染】使用更高优先级
                    _currentMarkdownViewer.UpdateLayout();
                    _currentMarkdownViewer.Dispatcher.Invoke(new Action(() => { }), 
                        System.Windows.Threading.DispatcherPriority.Render);
                }
                else
                {
                    // 流式完成后：渲染完整的 Markdown
                    // 渲染 Markdown
                    var flowDocument = Mdw.Markdown.ToFlowDocument(markdownText, _markdownPipeline);
                    flowDocument.Background = Brushes.Transparent;
                    flowDocument.PagePadding = new Thickness(0);
                    ApplyCodeBlockStyling(flowDocument);
            
                    // ========== 【新增】将纯文本 URL 转换为可点击链接 ==========
                    ConvertUrlsToLinks(flowDocument);
                    // ========== 【新增结束】 ==========
            
                    // 更新文档
                    _currentMarkdownViewer.Document = flowDocument;
                }
                
                // 【重要】强制刷新布局
                _currentMarkdownViewer.UpdateLayout();
                
                // 【关键修改】强制重新计算布局并立即刷新显示
                _currentMarkdownViewer.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                _currentMarkdownViewer.Arrange(new Rect(_currentMarkdownViewer.DesiredSize));
                
                // 【修复】直接设置滚动条位置到底部
                var scrollAmount = ChatScrollViewer.ExtentHeight - ChatScrollViewer.ViewportHeight;
                if (scrollAmount > 0)
                {
                    ChatScrollViewer.ScrollToVerticalOffset(scrollAmount);
                }
                
                // 【备用方案】使用 Dispatcher 再次确保滚动生效
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    var finalScrollAmount = ChatScrollViewer.ExtentHeight - ChatScrollViewer.ViewportHeight;
                    if (finalScrollAmount > 0 && finalScrollAmount != ChatScrollViewer.VerticalOffset)
                    {
                        ChatScrollViewer.ScrollToVerticalOffset(finalScrollAmount);
                    }
                }), System.Windows.Threading.DispatcherPriority.Background);
            }
            catch (Exception ex)
            {
                AddDebugLog($"Markdown 渲染错误：{ex.Message}");
                // 异常降级：直接显示纯文本
                _currentMarkdownViewer.Document.Blocks.Clear();
                _currentMarkdownViewer.Document.Blocks.Add(new Paragraph(new Run(markdownText)));
            }
        }



        /// <summary>
        /// 应用代码块样式
        /// </summary>
        private void ApplyCodeBlockStyling(FlowDocument document)
        {
            var blocksToRemove = new List<Block>();
            
            foreach (var block in document.Blocks)
            {
                // 检查是否是代码块
                if (IsCodeBlock(block, out string codeContent, out string language))
                {
                    // 记住这个块以便删除
                    blocksToRemove.Add(block);
                    
                    // 创建新的代码块容器
                    var codeBlockParagraph = new Paragraph();
                    codeBlockParagraph.Background = new SolidColorBrush(Color.FromRgb(246, 248, 250));
                    codeBlockParagraph.BorderBrush = new SolidColorBrush(Color.FromRgb(225, 228, 232));
                    codeBlockParagraph.BorderThickness = new Thickness(1);
                    codeBlockParagraph.Padding = new Thickness(12);
                    codeBlockParagraph.Margin = new Thickness(0, 8, 0, 8);
                    codeBlockParagraph.FontFamily = new FontFamily("Consolas, Monaco, 'Courier New', monospace");
                    codeBlockParagraph.FontSize = 13;
                    codeBlockParagraph.Foreground = new SolidColorBrush(Color.FromRgb(36, 41, 46));
                    
                    // 添加语言标签（如果有）
                    if (!string.IsNullOrEmpty(language))
                    {
                        var languageRun = new System.Windows.Documents.Run(language);
                        languageRun.Foreground = new SolidColorBrush(Color.FromRgb(106, 115, 125));
                        languageRun.FontSize = 11;
                        languageRun.FontStyle = FontStyles.Italic;
                        codeBlockParagraph.Inlines.Add(languageRun);
                        codeBlockParagraph.Inlines.Add(new LineBreak());
                    }
                    
                    // 对代码内容进行语法高亮
                    HighlightCodeContent(codeBlockParagraph, codeContent);
                    
                    // 将新代码块添加到文档
                    document.Blocks.InsertAfter(block, codeBlockParagraph);
                }
            }
            
            // 删除原始的代码块
            foreach (var block in blocksToRemove)
            {
                document.Blocks.Remove(block);
            }
        }
        
        /// <summary>
        /// 判断一个块是否为代码块
        /// </summary>
        private bool IsCodeBlock(Block block, out string codeContent, out string language)
        {
            codeContent = "";
            language = "";
            
            if (block is Paragraph para)
            {
                // 获取段落文本
                var textRange = new TextRange(para.ContentStart, para.ContentEnd);
                string content = textRange.Text;
                
                // 检查是否包含代码块标记（由 Markdig 解析后的特征）
                // Markdig 会将 ```code``` 解析为单独的段落
                if (!string.IsNullOrWhiteSpace(content))
                {
                    // 检查是否看起来像代码块（多行、有缩进或包含代码特征）
                    string[] lines = content.Split('\n');
                    
                    // 如果是多行且至少有一行以空格开头（缩进）
                    if (lines.Length > 1 && lines.Any(l => l.StartsWith(" ") || l.StartsWith("\t")))
                    {
                        codeContent = content.Trim();
                        return true;
                    }
                    
                    // 检查是否包含常见的代码模式
                    if (lines.Length > 1 && Regex.IsMatch(content, @"^\s*(public|private|protected|static|void|int|string|var|function|const|let|def|import|class|interface|namespace|using)\s"))
                    {
                        codeContent = content.Trim();
                        return true;
                    }
                    
                    // 检查第一段是否包含语言标记（如 "csharp", "python" 等）
                    if (lines.Length >= 1 && lines[0].Length < 20)
                    {
                        string firstLine = lines[0].Trim().ToLower();
                        string[] knownLanguages = { "csharp", "cs", "c#", "vb", "javascript", "js", "typescript", "ts", "python", "py", "java", "cpp", "c++", "go", "rust", "ruby", "php", "swift", "kotlin", "sql", "html", "css", "xml", "json", "yaml", "markdown", "shell", "bash", "powershell" };
                        
                        if (knownLanguages.Contains(firstLine))
                        {
                            language = firstLine;
                            // 剩余的内容是代码
                            codeContent = string.Join("\n", lines.Skip(1)).Trim();
                            return !string.IsNullOrEmpty(codeContent);
                        }
                    }
                }
            }
            
            return false;
        }
        
        /// <summary>
        /// 对代码内容进行语法高亮
        /// </summary>
        private void HighlightCodeContent(Paragraph para, string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return;
            
            // 清空原有内容
            para.Inlines.Clear();
            
            // 按行处理代码
            var lines = code.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                ProcessCodeLine(para, line);
                if (i < lines.Length - 1)
                {
                    para.Inlines.Add(new LineBreak());
                }
            }
        }

        /// <summary>
        /// 应用简单的语法高亮
        /// </summary>
        private void ApplySyntaxHighlighting(Paragraph para)
        {
            // 获取代码文本
            var textRange = new TextRange(para.ContentStart, para.ContentEnd);
            string code = textRange.Text;
            if (string.IsNullOrWhiteSpace(code)) return;

            // 清空原有内容
            para.Inlines.Clear();

            // 简单的语法高亮 - 按行处理
            var lines = code.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                ProcessCodeLine(para, line);
                if (i < lines.Length - 1)
                {
                    para.Inlines.Add(new LineBreak());
                }
            }
        }

        /// <summary>
        /// 处理单行代码，应用语法高亮
        /// </summary>
        private void ProcessCodeLine(Paragraph para, string line)
        {
            // 定义关键字
            string[] keywords = { "public", "private", "protected", "internal", "static", "void", "int", "string", "bool", "var", "class", "interface", "namespace", "using", "return", "if", "else", "for", "foreach", "while", "switch", "case", "break", "continue", "new", "true", "false", "null", "async", "await", "task", "function", "const", "let", "def", "import", "from", "as", "try", "catch", "finally", "throw", "this", "base" };
            string[] types = { "int", "string", "bool", "double", "float", "decimal", "char", "byte", "object", "dynamic", "void", "Task", "List", "Dictionary", "IEnumerable", "var" };

            int pos = 0;
            while (pos < line.Length)
            {
                // 跳过空白字符
                while (pos < line.Length && char.IsWhiteSpace(line[pos]))
                {
                    para.Inlines.Add(new Run(line[pos].ToString()));
                    pos++;
                }
                if (pos >= line.Length) break;

                // 检查注释
                if (pos < line.Length - 1 && line[pos] == '/' && line[pos + 1] == '/')
                {
                    // 行注释
                    var commentRun = new Run(line.Substring(pos));
                    commentRun.Foreground = new SolidColorBrush(Color.FromRgb(106, 115, 125)); // 灰色
                    para.Inlines.Add(commentRun);
                    break;
                }

                // 检查字符串
                if (line[pos] == '"' || line[pos] == '\'')
                {
                    char quote = line[pos];
                    int endPos = pos + 1;
                    while (endPos < line.Length && line[endPos] != quote)
                    {
                        if (line[endPos] == '\\' && endPos + 1 < line.Length)
                            endPos += 2;
                        else
                            endPos++;
                    }
                    if (endPos < line.Length) endPos++;

                    var stringRun = new Run(line.Substring(pos, endPos - pos));
                    stringRun.Foreground = new SolidColorBrush(Color.FromRgb(3, 47, 98)); // 深蓝色
                    para.Inlines.Add(stringRun);
                    pos = endPos;
                    continue;
                }

                // 检查数字
                if (char.IsDigit(line[pos]))
                {
                    int endPos = pos;
                    while (endPos < line.Length && (char.IsDigit(line[endPos]) || line[endPos] == '.'))
                        endPos++;

                    var numberRun = new Run(line.Substring(pos, endPos - pos));
                    numberRun.Foreground = new SolidColorBrush(Color.FromRgb(0, 92, 197)); // 蓝色
                    para.Inlines.Add(numberRun);
                    pos = endPos;
                    continue;
                }

                // 检查标识符（关键字或类型）
                if (char.IsLetter(line[pos]) || line[pos] == '_')
                {
                    int endPos = pos;
                    while (endPos < line.Length && (char.IsLetterOrDigit(line[endPos]) || line[endPos] == '_'))
                        endPos++;

                    string word = line.Substring(pos, endPos - pos);
                    var run = new Run(word);

                    if (keywords.Contains(word))
                    {
                        run.Foreground = new SolidColorBrush(Color.FromRgb(215, 58, 73)); // 红色（关键字）
                        run.FontWeight = FontWeights.Bold;
                    }
                    else if (types.Contains(word))
                    {
                        run.Foreground = new SolidColorBrush(Color.FromRgb(0, 92, 197)); // 蓝色（类型）
                    }
                    else
                    {
                        run.Foreground = new SolidColorBrush(Color.FromRgb(36, 41, 46)); // 黑色（普通文本）
                    }

                    para.Inlines.Add(run);
                    pos = endPos;
                    continue;
                }

                // 检查运算符
                string[] operators = { "==", "!=", "<=", ">=", "&&", "||", "++", "--", "+=", "-=", "*=", "/=", "=>" };
                bool foundOp = false;
                foreach (var op in operators)
                {
                    if (pos + op.Length <= line.Length && line.Substring(pos, op.Length) == op)
                    {
                        var opRun = new Run(op);
                        opRun.Foreground = new SolidColorBrush(Color.FromRgb(215, 58, 73)); // 红色
                        para.Inlines.Add(opRun);
                        pos += op.Length;
                        foundOp = true;
                        break;
                    }
                }
                if (foundOp) continue;

                // 单字符运算符或标点
                if ("+-*/=<>!&|".Contains(line[pos]))
                {
                    var opRun = new Run(line[pos].ToString());
                    opRun.Foreground = new SolidColorBrush(Color.FromRgb(215, 58, 73)); // 红色
                    para.Inlines.Add(opRun);
                }
                else
                {
                    // 其他字符（标点等）
                    var punctRun = new Run(line[pos].ToString());
                    punctRun.Foreground = new SolidColorBrush(Color.FromRgb(36, 41, 46)); // 黑色
                    para.Inlines.Add(punctRun);
                }
                pos++;
            }
        }

        private void ShowReferences(List<EmbeddedGPT.Core.Chat.ReferenceInfo> references)
        {
            ReferenceDisplayHelper.ShowReferences(_currentReferencesPanel, references);
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            OpenUrl(e.Uri.AbsoluteUri);
            e.Handled = true;
        }

        private void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
                AddDebugLog($"打开链接: {url}");
            }
            catch (Exception ex)
            {
                AddDebugLog($"打开链接失败: {ex.Message}");
                MessageBox.Show($"无法打开链接: {url}\n错误: {ex.Message}", "错误",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private string GetReferenceTypeName(int type)
        {
            return type switch
            {
                1 => "问答",
                2 => "文档片段",
                4 => "联网检索",
                _ => "其他"
            };
        }
        #endregion

        #region 文档解析核心功能
        private async void UploadAndParseButton_Click(object sender, RoutedEventArgs e)
        {
            ClearDocumentData();
            var openFileDialog = new OpenFileDialog
            {
                Filter = "支持的文档格式|*.docx;*.doc;*.txt;*.pdf;*.pptx;*.xlsx|所有文件|*.*",
                Title = "选择要解析的文档",
                Multiselect = false
            };
            if (openFileDialog.ShowDialog() != true)
            {
                AddDebugLog("用户取消选择文档");
                return;
            }
            _selectedDocPath = openFileDialog.FileName;
            string fileName = Path.GetFileName(_selectedDocPath);
            AddDebugLog($"选择文档: {_selectedDocPath}");

            if (string.IsNullOrEmpty(TENCENT_SECRET_ID) || TENCENT_SECRET_ID == "替换为你的腾讯云SecretId" ||
                string.IsNullOrEmpty(TENCENT_SECRET_KEY) || TENCENT_SECRET_KEY == "替换为你的腾讯云SecretKey" ||
                string.IsNullOrEmpty(BOT_BIZ_ID) || BOT_BIZ_ID == "替换为你的BotBizId")
            {
                AddDebugLog("腾讯云密钥配置不完整");
                MessageBox.Show("请先配置腾讯云SecretId、SecretKey和BotBizId", "配置错误",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var cosCredResponse = await GetCosCredentialWithSDK(fileName);
                if (cosCredResponse == null)
                {
                    AddDebugLog("获取COS凭证失败");
                    return;
                }
                _cosCredential = cosCredResponse;

                var cosUploadResult = await UploadFileToCos(_cosCredential, _selectedDocPath);
                if (cosUploadResult == null)
                {
                    AddDebugLog("上传文件到COS失败");
                    return;
                }

                var currentAgent = _configService.GetCurrentAgent();
                _parsedDocId = await CallDocParseApi(currentAgent?.AppKey ?? "", cosUploadResult);
                if (!string.IsNullOrEmpty(_parsedDocId))
                {
                    AddDebugLog($"文档解析成功，doc_id={_parsedDocId}");
                }
                else
                {
                    AddDebugLog("文档解析失败");
                    MessageBox.Show("文档解析失败", "解析失败",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                AddDebugLog($"文档解析异常: {ex.Message}");
                MessageBox.Show($"文档解析异常: {ex.Message}", "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task<CosCredentialData> GetCosCredentialWithSDK(string fileName)
        {
            try
            {
                AddDebugLog("开始使用腾讯云SDK获取COS凭证...");
                Credential cred = new Credential
                {
                    SecretId = TENCENT_SECRET_ID,
                    SecretKey = TENCENT_SECRET_KEY
                };
                HttpProfile httpProfile = new HttpProfile();
                var platform = _configService.GetCurrentPlatform();
                httpProfile.Endpoint = platform?.Endpoints?.CosCredentialEndpoint ?? "lke.tencentcloudapi.com";
                ClientProfile clientProfile = new ClientProfile();
                clientProfile.HttpProfile = httpProfile;
                LkeClient client = new LkeClient(cred, LKE_REGION, clientProfile);
                DescribeStorageCredentialRequest req = new DescribeStorageCredentialRequest();
                req.BotBizId = BOT_BIZ_ID;
                req.FileType = Path.GetExtension(fileName).TrimStart('.').ToLower();
                req.IsPublic = false;
                req.TypeKey = "realtime";
                AddDebugLog($"请求参数: BotBizId={req.BotBizId}, FileType={req.FileType}");
                DescribeStorageCredentialResponse resp = await Task.Run(() => client.DescribeStorageCredential(req));
                AddDebugLog($"COS凭证获取成功: Bucket={resp.Bucket}");
                return new CosCredentialData
                {
                    Bucket = resp.Bucket,
                    Type = resp.Type,
                    Region = resp.Region,
                    UploadPath = resp.UploadPath,
                    TmpSecretId = resp.Credentials.TmpSecretId,
                    TmpSecretKey = resp.Credentials.TmpSecretKey,
                    Token = resp.Credentials.Token
                };
            }
            catch (TencentCloudSDKException e)
            {
                AddDebugLog($"腾讯云SDK异常: {e.Message}");
                return null;
            }
            catch (Exception ex)
            {
                AddDebugLog($"获取COS凭证异常: {ex.Message}");
                return null;
            }
        }

        private async Task<CosUploadResult> UploadFileToCos(CosCredentialData cred, string localFilePath)
        {
            try
            {
                var fileInfo = new FileInfo(localFilePath);
                AddDebugLog($"开始上传文件到COS: {fileInfo.Name}");
                CosXmlConfig config = new CosXmlConfig.Builder()
                    .IsHttps(true)
                    .SetRegion(cred.Region)
                    .SetDebugLog(true)
                    .Build();
                long expireTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 600;
                QCloudCredentialProvider credentialProvider = new DefaultSessionQCloudCredentialProvider(
                    cred.TmpSecretId,
                    cred.TmpSecretKey,
                    expireTime,
                    cred.Token
                );
                CosXmlServer cosXml = new CosXmlServer(config, credentialProvider);
                PutObjectRequest request = new PutObjectRequest(cred.Bucket, cred.UploadPath, localFilePath);
                PutObjectResult result = await Task.Run(() => cosXml.PutObject(request));
                if (result.httpCode != 200 && result.httpCode != 204)
                {
                    AddDebugLog($"COS上传失败: HTTP码={result.httpCode}");
                    return null;
                }
                string cosHash = "";
                if (result.responseHeaders != null && result.responseHeaders.ContainsKey("x-cos-hash-crc64ecma"))
                {
                    var hashValues = result.responseHeaders["x-cos-hash-crc64ecma"];
                    cosHash = hashValues != null && hashValues.Count > 0 ? string.Join(",", hashValues) : "";
                }
                AddDebugLog($"COS上传成功");
                return new CosUploadResult
                {
                    CosUrl = cred.UploadPath,
                    ETag = result.eTag ?? "",
                    CosHash = cosHash,
                    FileSize = fileInfo.Length.ToString(),
                    FileName = fileInfo.Name,
                    FileType = Path.GetExtension(fileInfo.Name).TrimStart('.')
                };
            }
            catch (Exception ex)
            {
                AddDebugLog($"COS上传异常: {ex.Message}");
                return null;
            }
        }

        private async Task<string> CallDocParseApi(string appKey, CosUploadResult cosResult)
        {
            try
            {
                var requestBody = new
                {
                    session_id = _sessionId,
                    request_id = Guid.NewGuid().ToString(),
                    cos_bucket = _configService.GetCurrentPlatform()?.Endpoints?.CosBucket ?? FIXED_COS_BUCKET,
                    bot_app_key = appKey,
                    cos_region = LKE_REGION,
                    cos_object = cosResult.CosUrl,
                    file_name = cosResult.FileName,
                    file_type = cosResult.FileType,
                    file_size = cosResult.FileSize,
                    file_hash = cosResult.CosHash
                };
                var jsonBody = JsonSerializer.Serialize(requestBody);
                AddDebugLog($"docParse请求");
                var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                var response = await _httpClient.PostAsync(DOC_PARSE_API_URL, content);
                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync();
                    AddDebugLog($"docParse调用失败: {response.StatusCode}");
                    return null;
                }
                using var stream = await response.Content.ReadAsStreamAsync();
                using var reader = new StreamReader(stream, Encoding.UTF8);
                string docId = null;
                while (!reader.EndOfStream)
                {
                    var line = await reader.ReadLineAsync();
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    if (line.StartsWith("data: "))
                    {
                        var jsonData = line.Substring(6).Trim();
                        var parseProgress = JsonSerializer.Deserialize<DocParseProgress>(jsonData);
                        if (parseProgress?.Payload != null)
                        {
                            if (parseProgress.Payload.Process > 0 && parseProgress.Payload.Process < 100)
                            {
                                AddDebugLog($"文档解析进度: {parseProgress.Payload.Process}%");
                            }
                            if (parseProgress.Payload.IsFinal && parseProgress.Payload.Status == "SUCCESS")
                            {
                                docId = parseProgress.Payload.DocId;
                                break;
                            }
                            if (parseProgress.Payload.Status == "FAIL")
                            {
                                throw new Exception($"解析失败: {parseProgress.Payload.ErrorMessage}");
                            }
                        }
                    }
                }
                return docId;
            }
            catch (Exception ex)
            {
                AddDebugLog($"docParse调用异常: {ex.Message}");
                return null;
            }
        }
        #endregion

        #region 预览功能

        #region 智能预览功能
        private void PreviewButton_Click(object sender, RoutedEventArgs e)
        {
            var result = DetectAllCodeBlocks();
            if (!result.HasContent)
            {
                MessageBox.Show("当前AI回复中没有找到可预览的代码块！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (result.Count == 1)
            {
                StatusText.Text = "渲染中...";
                LoadingProgress.Visibility = Visibility.Visible;
                ShowPreviewWindow(result.CodeBlocks[0]);
            }
            else
            {
                ShowCodeBlockSelector(result);
            }
        }

        private PreviewDetectionResult DetectAllCodeBlocks()
        {
            if (_currentMarkdownViewer?.Document == null)
            {
                AddDebugLog("错误：_currentMarkdownViewer 或 Document 为 null");
                return new PreviewDetectionResult();
            }
            var textRange = new TextRange(
                _currentMarkdownViewer.Document.ContentStart,
                _currentMarkdownViewer.Document.ContentEnd);
            string fullContent = textRange.Text;
            AddDebugLog($"=== 开始检测可预览内容 ===");
            AddDebugLog($"内容总长度: {fullContent.Length}");
            
            // 使用Core服务的预览检测功能
            var result = _previewService.DetectCodeBlocks(fullContent);
            AddDebugLog($"=== 检测完成，共 {result.Count} 个可预览块 ===");
            return result;
        }
        #endregion

        #region 预览窗口创建
        private void ShowCodeBlockSelector(EmbeddedGPT.Core.Preview.PreviewDetectionResult result)
        {
            var selectorWindow = new Window
            {
                Title = "选择要预览的内容",
                Width = 500,
                Height = 400,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                Background = new SolidColorBrush(Color.FromRgb(245, 247, 250))
            };
            var scrollViewer = new ScrollViewer { Padding = new Thickness(20) };
            var stackPanel = new StackPanel { Orientation = Orientation.Vertical };
            var titleText = new TextBlock
            {
                Text = "检测到多个可预览内容，请选择：",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 15)
            };
            stackPanel.Children.Add(titleText);
            foreach (var block in result.CodeBlocks)
            {
                var btn = new Button
                {
                    Content = $"{GetIconForType(block.Type)} {block.Description} ({block.Content.Length} 字符)",
                    Tag = block,
                    Margin = new Thickness(0, 5, 0, 5),
                    Padding = new Thickness(15, 10, 15, 10),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Background = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(224, 224, 224)),
                    FontSize = 13
                };
                btn.Click += (s, e) =>
                {
                    selectorWindow.Close();
                    ShowPreviewWindow(block);
                };
                stackPanel.Children.Add(btn);
            }
            scrollViewer.Content = stackPanel;
            selectorWindow.Content = scrollViewer;
            selectorWindow.ShowDialog();
        }

        private string GetIconForType(EmbeddedGPT.Core.Preview.CodeBlockType type)
        {
            return type switch
            {
                EmbeddedGPT.Core.Preview.CodeBlockType.Html => "🌐",
                EmbeddedGPT.Core.Preview.CodeBlockType.Svg => "🎨",
                EmbeddedGPT.Core.Preview.CodeBlockType.ImageBase64 => "🖼️",
                EmbeddedGPT.Core.Preview.CodeBlockType.ImageUrl => "🖼️",
                EmbeddedGPT.Core.Preview.CodeBlockType.MarkdownMindmap => "🧠",
                EmbeddedGPT.Core.Preview.CodeBlockType.Mermaid => "📊",
                _ => "📄"
            };
        }

        private void ShowPreviewWindow(EmbeddedGPT.Core.Preview.CodeBlockInfo block)
        {
            var previewWindow = new Window
            {
                Title = $"预览: {block.Description}",
                Width = 1200,
                Height = 800,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this
            };
            previewWindow.Topmost = false;
            previewWindow.Owner = this;
            try
            {
                FrameworkElement renderer = block.Type switch
                {
                    EmbeddedGPT.Core.Preview.CodeBlockType.Html => CreateWebViewRenderer(block, true),
                    EmbeddedGPT.Core.Preview.CodeBlockType.Svg => CreateSvgRenderer(block),
                    EmbeddedGPT.Core.Preview.CodeBlockType.ImageBase64 => CreateImageRenderer(block),
                    EmbeddedGPT.Core.Preview.CodeBlockType.ImageUrl => CreateImageUrlRenderer(block),
                    EmbeddedGPT.Core.Preview.CodeBlockType.MarkdownMindmap => CreateMindmapRenderer(block),
                    EmbeddedGPT.Core.Preview.CodeBlockType.Mermaid => CreateMermaidRenderer(block),
                    _ => CreateCodeRenderer(block)
                };
                previewWindow.Content = renderer;
                AddDebugLog($"预览 {block.Description}: {block.Content.Length} 字符");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"创建预览失败: {ex.Message}", "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                AddDebugLog($"预览失败: {ex.Message}");
                return;
            }
            previewWindow.Show();
            StatusText.Text = "完成";
            LoadingProgress.Visibility = Visibility.Collapsed;
            previewWindow.Closed += (s, e) =>
            {
                if (previewWindow.Content is WebView2 webView)
                {
                    webView.Dispose();
                }
            };
        }
        #endregion

        #region 专用渲染器
        private FrameworkElement CreateWebViewRenderer(EmbeddedGPT.Core.Preview.CodeBlockInfo block, bool wrapHtml = true)
        {
            var webView = new WebView2();
            webView.Loaded += async (s, e) =>
            {
                try
                {
                    var env = await CoreWebView2Environment.CreateAsync(
                        null,
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WebView2Cache"));
                    await webView.EnsureCoreWebView2Async(env);
                    string html = wrapHtml ? _previewService.WrapHtmlContent(block.ProcessedContent) : block.ProcessedContent;
                    webView.CoreWebView2.NavigateToString(html);
                }
                catch (Exception ex)
                {
                    webView.NavigateToString($"<html><body>加载失败: {ex.Message}</body></html>");
                }
            };
            return webView;
        }

        private FrameworkElement CreateSvgRenderer(EmbeddedGPT.Core.Preview.CodeBlockInfo block)
        {
            var scrollViewer = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(240, 240, 240))
            };
            var webView = new WebView2();
            webView.Loaded += async (s, e) =>
            {
                try
                {
                    var env = await CoreWebView2Environment.CreateAsync(
                        null,
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WebView2Cache"));
                    await webView.EnsureCoreWebView2Async(env);
                    string wrappedSvg = _previewService.WrapSvgContent(block.ProcessedContent);
                    webView.CoreWebView2.NavigateToString(wrappedSvg);
                }
                catch (Exception ex)
                {
                    webView.NavigateToString($"<html><body>SVG加载失败: {ex.Message}</body></html>");
                }
            };
            scrollViewer.Content = webView;
            return scrollViewer;
        }

        private FrameworkElement CreateImageRenderer(EmbeddedGPT.Core.Preview.CodeBlockInfo block)
        {
            var grid = new Grid { Background = new SolidColorBrush(Color.FromRgb(240, 240, 240)) };
            try
            {
                byte[] imageBytes = Convert.FromBase64String(block.ProcessedContent);
                var bitmap = new BitmapImage();
                using (var stream = new MemoryStream(imageBytes))
                {
                    bitmap.BeginInit();
                    bitmap.StreamSource = stream;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();
                }
                var image = new Image
                {
                    Source = bitmap,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(20)
                };
                var scrollViewer = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = image
                };
                var infoPanel = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(10)
                };
                var infoText = new TextBlock
                {
                    Text = $"{bitmap.PixelWidth} x {bitmap.PixelHeight} px | {_previewService.FormatFileSize(imageBytes.Length)}",
                    Background = new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)),
                    Foreground = Brushes.White,
                    Padding = new Thickness(8, 4, 8, 4),
                    FontSize = 12
                };
                infoPanel.Children.Add(infoText);
                grid.Children.Add(scrollViewer);
                grid.Children.Add(infoPanel);
            }
            catch (Exception ex)
            {
                grid.Children.Add(new TextBlock
                {
                    Text = $"图片解码失败: {ex.Message}",
                    Foreground = Brushes.Red,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            return grid;
        }

        private FrameworkElement CreateImageUrlRenderer(EmbeddedGPT.Core.Preview.CodeBlockInfo block)
        {
            var grid = new Grid { Background = new SolidColorBrush(Color.FromRgb(240, 240, 240)) };
            var webView = new WebView2();
            webView.Loaded += async (s, e) =>
            {
                try
                {
                    var env = await CoreWebView2Environment.CreateAsync(
                        null,
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WebView2Cache"));
                    await webView.EnsureCoreWebView2Async(env);
                    string html = _previewService.WrapImageUrlContent(block.ProcessedContent);
                    webView.CoreWebView2.NavigateToString(html);
                }
                catch (Exception ex)
                {
                    webView.NavigateToString($"<html><body>加载失败: {ex.Message}</body></html>");
                }
            };
            grid.Children.Add(webView);
            return grid;
        }

        private FrameworkElement CreateMindmapRenderer(EmbeddedGPT.Core.Preview.CodeBlockInfo block)
        {
            var webView = new WebView2();
            webView.Loaded += async (s, e) =>
            {
                try
                {
                    var env = await CoreWebView2Environment.CreateAsync(
                        null, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WebView2Cache"));
                    await webView.EnsureCoreWebView2Async(env);
                    string html = _previewService.GenerateMindmapHtml(block.ProcessedContent);
                    webView.CoreWebView2.NavigateToString(html);
                }
                catch (Exception ex)
                {
                    webView.NavigateToString($"<pre>{HttpUtility.HtmlEncode(block.Content)}</pre>");
                }
            };
            webView.HorizontalAlignment = HorizontalAlignment.Stretch;
            webView.VerticalAlignment = VerticalAlignment.Stretch;
            return webView;
        }

        private FrameworkElement CreateMermaidRenderer(EmbeddedGPT.Core.Preview.CodeBlockInfo block)
        {
            var webView = new WebView2();
            webView.Loaded += async (s, e) =>
            {
                try
                {
                    var env = await CoreWebView2Environment.CreateAsync(
                        null,
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WebView2Cache"));
                    await webView.EnsureCoreWebView2Async(env);
                    string html = _previewService.GenerateMermaidHtml(block.ProcessedContent);
                    webView.CoreWebView2.NavigateToString(html);
                }
                catch (Exception ex)
                {
                    webView.NavigateToString($"<pre>{HttpUtility.HtmlEncode(block.Content)}</pre>");
                }
            };
            return webView;
        }

        private FrameworkElement CreateCodeRenderer(EmbeddedGPT.Core.Preview.CodeBlockInfo block)
        {
            var webView = new WebView2();
            webView.Loaded += async (s, e) =>
            {
                try
                {
                    var env = await CoreWebView2Environment.CreateAsync(
                        null,
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WebView2Cache"));
                    await webView.EnsureCoreWebView2Async(env);
                    string html = _previewService.GenerateCodeHtml(block.Content, block.Language);
                    webView.CoreWebView2.NavigateToString(html);
                }
                catch (Exception ex)
                {
                    webView.NavigateToString($"<pre>{HttpUtility.HtmlEncode(block.Content)}</pre>");
                }
            };
            return webView;
        }
        #endregion
        #endregion

        private void SaveCode_Click(object sender, RoutedEventArgs e)
        {
            if (_currentMarkdownViewer?.Document == null)
            {
                MessageBox.Show("还没有AI回复内容！", "提示");
                return;
            }
            var textRange = new TextRange(_currentMarkdownViewer.Document.ContentStart,
                _currentMarkdownViewer.Document.ContentEnd);
            var content = textRange.Text;
            var code = ExtractCode(content, "python")
                    ?? ExtractCode(content, "java")
                    ?? ExtractCode(content, "javascript")
                    ?? ExtractCode(content, "html")
                    ?? content;
            var saveDialog = new SaveFileDialog
            {
                Filter = "Python文件|*.py|Java文件|*.java|HTML文件|*.html|文本文件|*.txt|所有文件|*.*",
                FileName = "code.txt"
            };
            if (saveDialog.ShowDialog() == true)
            {
                File.WriteAllText(saveDialog.FileName, code);
                StatusText.Text = $"已保存: {saveDialog.FileName}";
            }
        }

        private string ExtractCode(string text, string language)
        {
            var pattern = $@"```{language}\s*[\r\n]+(.*?)[\r\n]+```";
            var match = Regex.Match(text, pattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }

        public class HtmlCodeBlock
        {
            public int Index { get; set; }
            public string Content { get; set; }
            public string Preview { get; set; }
            public DateTime Timestamp { get; set; }
        }

        #region 数据模型
        public class CosCredentialData
        {
            public string Bucket { get; set; }
            public string Type { get; set; }
            public string Region { get; set; }
            public string UploadPath { get; set; }
            public string TmpSecretId { get; set; }
            public string TmpSecretKey { get; set; }
            public string Token { get; set; }
        }

        #region Cadence 数据模型
        public class CadenceStatusResponse
        {
            [JsonPropertyName("connectStatus")]
            public string ConnectStatus { get; set; }

            [JsonPropertyName("selectionType")]
            public string SelectionType { get; set; }

            [JsonPropertyName("selectionCount")]
            public int SelectionCount { get; set; }
        }
        #endregion
        public class CosUploadResult
        {
            public string CosUrl { get; set; }
            public string ETag { get; set; }
            public string CosHash { get; set; }
            public string FileSize { get; set; }
            public string FileName { get; set; }
            public string FileType { get; set; }
        }
        public class DocParseProgress
        {
            [JsonPropertyName("type")] public string Type { get; set; }
            [JsonPropertyName("payload")] public DocParsePayload Payload { get; set; }
            [JsonPropertyName("message_id")] public string MessageId { get; set; }
        }
        public class DocParsePayload
        {
            [JsonPropertyName("doc_id")] public string DocId { get; set; }
            [JsonPropertyName("error_message")] public string ErrorMessage { get; set; }
            [JsonPropertyName("is_final")] public bool IsFinal { get; set; }
            [JsonPropertyName("process")] public int Process { get; set; }
            [JsonPropertyName("session_id")] public string SessionId { get; set; }
            [JsonPropertyName("status")] public string Status { get; set; }
            [JsonPropertyName("timestamp")] public long Timestamp { get; set; }
            [JsonPropertyName("trace_id")] public string TraceId { get; set; }
        }
        #endregion


      
        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // 【修改】完全关闭程序，而不是隐藏窗口
            AddDebugLog("=== 用户点击关闭按钮，开始清理资源 ===");
            
            // 停止所有任务
            _requestCts?.Cancel();
            _httpClient?.CancelPendingRequests();
            
            // 【关键】不再取消关闭事件，允许窗口正常关闭
            // 不需要调用 this.Close()，因为窗口已经在关闭过程中
            
            // 强制退出应用程序
            Application.Current.Shutdown();
        }

        #region 新UI事件处理
        /// <summary>
        /// 文件上传按钮点击
        /// </summary>
        private async void UploadFileButton_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "支持的文档格式|*.docx;*.doc;*.txt;*.pdf;*.pptx;*.xlsx|所有文件|*.*",
                Title = "选择要解析的文档",
                Multiselect = false
            };
            if (openFileDialog.ShowDialog() != true)
            {
                AddDebugLog("用户取消选择文档");
                return;
            }
            _selectedDocPath = openFileDialog.FileName;
            string fileName = Path.GetFileName(_selectedDocPath);
            
            // 显示已上传文件
            UploadedFileName.Text = fileName;
            UploadedFilePanel.Visibility = Visibility.Visible;
            UploadFileButton.Content = "✓";
            
            AddDebugLog($"选择文档: {_selectedDocPath}");

            // 执行文档解析
            await ParseSelectedDocument(fileName);
        }

        /// <summary>
        /// 移除已上传文件
        /// </summary>
        private void RemoveFileButton_Click(object sender, RoutedEventArgs e)
        {
            ClearDocumentData();
            UploadedFilePanel.Visibility = Visibility.Collapsed;
            UploadFileButton.Content = "📎";
            AddDebugLog("用户移除已上传文档");
        }

        /// <summary>
        /// 解析选中的文档
        /// </summary>
        private async Task ParseSelectedDocument(string fileName)
        {
            if (string.IsNullOrEmpty(TENCENT_SECRET_ID) || TENCENT_SECRET_ID == "替换为你的腾讯云SecretId" ||
                string.IsNullOrEmpty(TENCENT_SECRET_KEY) || TENCENT_SECRET_KEY == "替换为你的腾讯云SecretKey" ||
                string.IsNullOrEmpty(BOT_BIZ_ID) || BOT_BIZ_ID == "替换为你的BotBizId")
            {
                AddDebugLog("腾讯云密钥配置不完整");
                MessageBox.Show("请先配置腾讯云SecretId、SecretKey和BotBizId", "配置错误",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var cosCredResponse = await GetCosCredentialWithSDK(fileName);
                if (cosCredResponse == null)
                {
                    UploadedFileName.Text = $"✗ {fileName}";
                    return;
                }
                _cosCredential = cosCredResponse;

                var cosUploadResult = await UploadFileToCos(_cosCredential, _selectedDocPath);
                if (cosUploadResult == null)
                {
                    UploadedFileName.Text = $"✗ {fileName}";
                    return;
                }

                var currentAgent = _configService.GetCurrentAgent();
                _parsedDocId = await CallDocParseApi(currentAgent?.AppKey ?? "", cosUploadResult);
                if (!string.IsNullOrEmpty(_parsedDocId))
                {
                    UploadedFileName.Text = $"✓ {fileName}";
                    AddDebugLog($"文档解析成功，doc_id={_parsedDocId}");
                }
                else
                {
                    UploadedFileName.Text = $"✗ {fileName}";
                    AddDebugLog("文档解析失败");
                    MessageBox.Show("文档解析失败", "解析失败",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                UploadedFileName.Text = $"✗ {fileName}";
                AddDebugLog($"文档解析异常: {ex.Message}");
                MessageBox.Show($"文档解析异常: {ex.Message}", "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        #endregion
    }
}