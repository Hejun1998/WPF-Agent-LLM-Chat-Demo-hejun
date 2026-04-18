using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;

namespace EmbeddedGPT.Core.Chat.Helpers;

/// <summary>
/// 参考文献显示工具 - 统一处理所有聊天窗口的参考文献显示
/// </summary>
public static class ReferenceDisplayHelper
{
    /// <summary>
    /// 显示参考文献列表
    /// </summary>
    /// <param name="referencesPanel">用于显示参考文献的 StackPanel</param>
    /// <param name="references">参考文献列表</param>
    public static void ShowReferences(StackPanel referencesPanel, List<ReferenceInfo> references)
    {
        if (references == null || referencesPanel == null) return;
        
        referencesPanel.Children.Clear();
        referencesPanel.Children.Add(new TextBlock
        {
            Text = $"📚 参考来源 ({references.Count})",
            FontWeight = FontWeights.Bold,
            FontSize = 12,
            Foreground = Brushes.Gray,
            Margin = new Thickness(0, 0, 0, 5)
        });
        
        foreach (var refer in references)
        {
            var refItem = CreateReferenceItem(refer);
            referencesPanel.Children.Add(refItem);
        }
        referencesPanel.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// 创建单个参考文献项
    /// </summary>
    private static Border CreateReferenceItem(ReferenceInfo refer)
    {
        var refItem = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(245, 245, 245)),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(0, 0, 0, 5),
            Cursor = Cursors.Hand
        };
        
        var refPanel = new StackPanel();
        var nameTextBlock = new TextBlock
        {
            FontWeight = FontWeights.Bold,
            FontSize = 11,
            Foreground = Brushes.DarkBlue,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        
        if (!string.IsNullOrEmpty(refer.Url))
        {
            var hyperlink = new Hyperlink
            {
                NavigateUri = new Uri(refer.Url),
                TextDecorations = null
            };
            hyperlink.Inlines.Add($"[{GetReferenceTypeName(refer.Type)}] {refer.Name}");
            hyperlink.RequestNavigate += Hyperlink_RequestNavigate;
            hyperlink.MouseEnter += (s, e) => hyperlink.TextDecorations = TextDecorations.Underline;
            hyperlink.MouseLeave += (s, e) => hyperlink.TextDecorations = null;
            nameTextBlock.Inlines.Add(hyperlink);
        }
        else
        {
            nameTextBlock.Text = $"[{GetReferenceTypeName(refer.Type)}] {refer.Name}";
        }
        refPanel.Children.Add(nameTextBlock);
        
        if (!string.IsNullOrEmpty(refer.Url))
        {
            var urlTextBlock = CreateUrlTextBlock(refer.Url);
            refPanel.Children.Add(urlTextBlock);
        }
        
        refItem.Child = refPanel;
        if (!string.IsNullOrEmpty(refer.Url))
        {
            refItem.MouseLeftButtonUp += (s, e) => OpenUrl(refer.Url);
        }
        
        return refItem;
    }

    /// <summary>
    /// 创建 URL 文本块
    /// </summary>
    private static TextBlock CreateUrlTextBlock(string url)
    {
        var urlTextBlock = new TextBlock
        {
            FontSize = 10,
            Foreground = Brushes.Gray,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 0)
        };
        var urlHyperlink = new Hyperlink
        {
            NavigateUri = new Uri(url),
            Foreground = Brushes.Gray
        };
        urlHyperlink.Inlines.Add(url);
        urlHyperlink.RequestNavigate += Hyperlink_RequestNavigate;
        urlTextBlock.Inlines.Add(urlHyperlink);
        return urlTextBlock;
    }

    /// <summary>
    /// Hyperlink 点击事件处理
    /// </summary>
    private static void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        OpenUrl(e.Uri.AbsoluteUri);
        e.Handled = true;
    }

    /// <summary>
    /// 打开 URL
    /// </summary>
    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
            System.Diagnostics.Debug.WriteLine($"打开链接：{url}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"打开链接失败：{ex.Message}");
            MessageBox.Show($"无法打开链接：{url}\n错误：{ex.Message}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// 获取参考文献类型名称
    /// </summary>
    private static string GetReferenceTypeName(int type)
    {
        return type switch
        {
            1 => "问答",
            2 => "文档片段",
            4 => "联网检索",
            _ => "其他"
        };
    }
}
