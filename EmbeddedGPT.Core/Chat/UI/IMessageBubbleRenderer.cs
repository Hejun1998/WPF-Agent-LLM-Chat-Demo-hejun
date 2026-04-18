using System.Windows;
using System.Windows.Controls;

namespace EmbeddedGPT.Core.Chat.UI;

/// <summary>
/// 消息气泡渲染器接口
/// </summary>
public interface IMessageBubbleRenderer
{
    /// <summary>
    /// 创建用户消息气泡
    /// </summary>
    UIElement CreateUserBubble(string message, DateTime timestamp, double maxWidth);

    /// <summary>
    /// 创建AI消息气泡（初始状态）
    /// </summary>
    (UIElement Container, TextBox TextBox) CreateAiBubble(double maxWidth);

    /// <summary>
    /// 创建AI消息气泡（带Markdown支持）
    /// </summary>
    (UIElement Container, FrameworkElement ContentElement) CreateAiBubbleWithMarkdown(double maxWidth);

    /// <summary>
    /// 更新AI消息内容
    /// </summary>
    void UpdateAiContent(TextBox textBox, string content);
}
