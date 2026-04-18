using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace EmbeddedGPT.Core.Chat.UI;

/// <summary>
/// 消息气泡渲染器实现
/// </summary>
public class MessageBubbleRenderer : IMessageBubbleRenderer
{
    private readonly string _userAvatar;
    private readonly string _aiAvatar;
    private readonly Brush _userBubbleColor;
    private readonly Brush _aiBubbleColor;

    public MessageBubbleRenderer(
        string userAvatar = "👤",
        string aiAvatar = "🤖",
        string? userBubbleColor = null,
        string? aiBubbleColor = null)
    {
        _userAvatar = userAvatar;
        _aiAvatar = aiAvatar;
        _userBubbleColor = new SolidColorBrush((Color)ColorConverter.ConvertFromString(userBubbleColor ?? "#95EC69"));
        _aiBubbleColor = new SolidColorBrush((Color)ColorConverter.ConvertFromString(aiBubbleColor ?? "#FFFFFF"));
    }

    public UIElement CreateUserBubble(string message, DateTime timestamp, double maxWidth)
    {
        var container = new Grid { Margin = new Thickness(10, 8, 10, 8) };
        container.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // 用户头像
        var avatarBorder = new Border
        {
            Width = 36, Height = 36, CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(Color.FromRgb(33, 150, 243)),
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 0, 0)
        };
        avatarBorder.Child = new TextBlock
        {
            Text = _userAvatar, FontSize = 18,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };

        // 消息气泡
        var border = new Border
        {
            Background = _userBubbleColor,
            CornerRadius = new CornerRadius(12, 12, 2, 12),
            Padding = new Thickness(12, 10, 12, 10),
            MaxWidth = maxWidth,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var contentPanel = new StackPanel();
        var textBox = new TextBox
        {
            Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 14,
            Foreground = Brushes.Black, Background = Brushes.Transparent,
            BorderThickness = new Thickness(0), IsReadOnly = true,
            SelectionBrush = new SolidColorBrush(Color.FromRgb(0, 120, 215)),
            SelectionOpacity = 0.4, Padding = new Thickness(0)
        };
        contentPanel.Children.Add(textBox);

        var timeText = new TextBlock
        {
            Text = timestamp.ToString("HH:mm"), FontSize = 10,
            Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100)),
            HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, 0, 0)
        };
        contentPanel.Children.Add(timeText);
        border.Child = contentPanel;

        var placeholder = new Border { Width = 44 };
        Grid.SetColumn(placeholder, 0);
        Grid.SetColumn(border, 1);
        Grid.SetColumn(avatarBorder, 2);
        container.Children.Add(placeholder);
        container.Children.Add(border);
        container.Children.Add(avatarBorder);

        return container;
    }

    public (UIElement Container, TextBox TextBox) CreateAiBubble(double maxWidth)
    {
        var container = new Grid { Margin = new Thickness(10, 8, 10, 8) };
        container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        container.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // AI头像
        var avatarBorder = new Border
        {
            Width = 36, Height = 36, CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(Color.FromRgb(156, 39, 176)),
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 8, 0)
        };
        avatarBorder.Child = new TextBlock
        {
            Text = _aiAvatar, FontSize = 18,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };

        // 消息气泡
        var border = new Border
        {
            Background = _aiBubbleColor,
            CornerRadius = new CornerRadius(12, 12, 12, 2),
            Padding = new Thickness(12, 10, 12, 10),
            MaxWidth = maxWidth,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            { ShadowDepth = 1, BlurRadius = 4, Opacity = 0.1 }
        };

        var contentPanel = new StackPanel();
        var textBox = new TextBox
        {
            Text = "", TextWrapping = TextWrapping.Wrap, FontSize = 14,
            Foreground = Brushes.Black, Background = Brushes.Transparent,
            BorderThickness = new Thickness(0), IsReadOnly = true,
            SelectionBrush = new SolidColorBrush(Color.FromRgb(0, 120, 215)),
            SelectionOpacity = 0.4, Padding = new Thickness(0)
        };
        contentPanel.Children.Add(textBox);

        var timeText = new TextBlock
        {
            Text = DateTime.Now.ToString("HH:mm"), FontSize = 10,
            Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100)),
            HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, 0, 0)
        };
        contentPanel.Children.Add(timeText);
        border.Child = contentPanel;

        var placeholder = new Border { Width = 44 };
        Grid.SetColumn(avatarBorder, 0);
        Grid.SetColumn(border, 1);
        Grid.SetColumn(placeholder, 2);
        container.Children.Add(avatarBorder);
        container.Children.Add(border);
        container.Children.Add(placeholder);

        return (container, textBox);
    }

    public (UIElement Container, FrameworkElement ContentElement) CreateAiBubbleWithMarkdown(double maxWidth)
    {
        // 这里可以返回一个支持Markdown的控件
        // 为了简化，暂时返回TextBox版本
        var result = CreateAiBubble(maxWidth);
        return (result.Container, result.TextBox);
    }

    public void UpdateAiContent(TextBox textBox, string content)
    {
        textBox.Text = content;
    }
}
