using System;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;

namespace EmbeddedGPT.Core.Chat.Helpers;

/// <summary>
/// FlowDocument URL 转换工具 - 将 URL 文本转换为可点击链接或内嵌图片
/// 所有聊天窗口统一使用此工具类处理 URL 和图片显示
/// </summary>
public static class FlowDocumentUrlHelper
{
    /// <summary>
    /// 正则表达式匹配 URL 模式（支持 www. 前缀、协议前缀、以及纯域名）
    /// </summary>
    private static readonly Regex UrlRegex = new Regex(
        @"(?:https?://)?(?:www\.)?[a-zA-Z0-9](?:[a-zA-Z0-9-]*[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]*[a-zA-Z0-9])?)*\.[a-zA-Z]{2,}(?:[/?#][^\s<>""]*)?",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// 正则表达式匹配图片 URL 模式
    /// </summary>
    private static readonly Regex ImageUrlRegex = new Regex(
        @"https?://[^\s<>""{}|\\^`\[\]]+\.(?:jpg|jpeg|png|gif|bmp|webp|svg)(?:\?[^\s]*)?",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// 将 FlowDocument 中的纯文本 URL 转换为可点击链接或图片
    /// </summary>
    public static void ConvertUrlsToLinks(FlowDocument document)
    {
        System.Diagnostics.Debug.WriteLine($"[FlowDocumentUrlHelper.ConvertUrlsToLinks] 开始，共 {document.Blocks.Count} 个块");
        
        // 第一步：收集所有需要处理的段落
        var paragraphsToProcess = new List<Paragraph>();
        
        foreach (var block in document.Blocks.ToList())
        {
            System.Diagnostics.Debug.WriteLine($"[FlowDocumentUrlHelper.ConvertUrlsToLinks] 块类型：{block.GetType().Name}");
            
            if (block is Paragraph paragraph)
            {
                paragraphsToProcess.Add(paragraph);
            }
            else if (block is List list)
            {
                foreach (var listItem in list.ListItems)
                {
                    foreach (var itemBlock in listItem.Blocks.ToList())
                    {
                        if (itemBlock is Paragraph itemParagraph)
                        {
                            paragraphsToProcess.Add(itemParagraph);
                        }
                    }
                }
            }
        }
        
        // 第二步：统一处理所有段落的 URL 转换
        foreach (var paragraph in paragraphsToProcess)
        {
            ConvertParagraphUrlsToLinks(paragraph);
        }
        
        // 第三步：统一处理所有段落的 Hyperlink 转图片
        foreach (var paragraph in paragraphsToProcess)
        {
            ConvertExistingHyperlinksToImages(paragraph);
        }
        
        System.Diagnostics.Debug.WriteLine($"[FlowDocumentUrlHelper.ConvertUrlsToLinks] 完成");
    }

    /// <summary>
    /// 将段落中的 URL 文本转换为超链接或图片
    /// </summary>
    public static void ConvertParagraphUrlsToLinks(Paragraph paragraph)
    {
        System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] 开始，段落原有 {paragraph.Inlines.Count} 个内联元素");
        
        var inlines = paragraph.Inlines.ToList();
        paragraph.Inlines.Clear();
        
        foreach (var inline in inlines)
        {
            if (inline is Run run)
            {
                string text = run.Text;
                System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] Run 文本：{text.Substring(0, Math.Min(100, text.Length))}...");
                
                if (!UrlRegex.IsMatch(text))
                {
                    System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] 未检测到 URL，直接添加 Run");
                    paragraph.Inlines.Add(new Run(text));
                    continue;
                }
                
                System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] 检测到 {UrlRegex.Matches(text).Count} 个 URL");
                
                int lastIndex = 0;
                var matches = UrlRegex.Matches(text);
                
                foreach (Match match in matches)
                {
                    if (match.Index > lastIndex)
                    {
                        string beforeText = text.Substring(lastIndex, match.Index - lastIndex);
                        if (!string.IsNullOrEmpty(beforeText))
                        {
                            paragraph.Inlines.Add(new Run(beforeText));
                        }
                    }
                    
                    string url = match.Value;
                    System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] 处理 URL: {url}");
                    
                    if (url.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
                    {
                        url = "http://" + url;
                    }
                    
                    if (ImageUrlRegex.IsMatch(url))
                    {
                        System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] 识别为图片 URL");
                        var imageInline = new InlineUIContainer();
                        var image = new Image
                        {
                            Source = new System.Windows.Media.Imaging.BitmapImage(new Uri(url)),
                            MaxWidth = 400,
                            Stretch = Stretch.Uniform,
                            Margin = new Thickness(0, 4, 0, 4)
                        };
                        imageInline.Child = image;
                        paragraph.Inlines.Add(imageInline);
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] 创建超链接：{url}");
                        var hyperlink = new Hyperlink
                        {
                            NavigateUri = new Uri(url),
                            Foreground = new SolidColorBrush(Color.FromRgb(0, 102, 204)),
                            TextDecorations = TextDecorations.Underline
                        };
                        hyperlink.Inlines.Add(match.Value);
                        hyperlink.RequestNavigate += Hyperlink_RequestNavigate;
                        
                        hyperlink.MouseEnter += (s, e) =>
                        {
                            hyperlink.Foreground = new SolidColorBrush(Color.FromRgb(204, 0, 0));
                        };
                        hyperlink.MouseLeave += (s, e) =>
                        {
                            hyperlink.Foreground = new SolidColorBrush(Color.FromRgb(0, 102, 204));
                        };
                        
                        paragraph.Inlines.Add(hyperlink);
                    }
                    
                    lastIndex = match.Index + match.Length;
                }
                
                if (lastIndex < text.Length)
                {
                    string afterText = text.Substring(lastIndex);
                    if (!string.IsNullOrEmpty(afterText))
                    {
                        paragraph.Inlines.Add(new Run(afterText));
                    }
                }
            }
            else if (inline is Span span)
            {
                // 处理 Span 元素（可能是 Markdown 的行内代码）
                System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] 处理 Span 元素，有 {span.Inlines.Count} 个子元素");
                
                // 收集 Span 中的所有内联元素
                var spanInlines = span.Inlines.ToList();
                
                // 清空 Span，然后逐个添加处理后的元素
                span.Inlines.Clear();
                
                foreach (var childInline in spanInlines)
                {
                    // 如果是 Run，检查是否包含 URL
                    if (childInline is Run childRun)
                    {
                        string text = childRun.Text;
                        if (UrlRegex.IsMatch(text))
                        {
                            // 递归处理包含 URL 的 Run
                            var tempParagraph = new Paragraph();
                            tempParagraph.Inlines.Add(new Run(text));
                            ConvertParagraphUrlsToLinks(tempParagraph);
                            
                            // 将处理后的元素添加到 Span
                            foreach (var processedInline in tempParagraph.Inlines)
                            {
                                span.Inlines.Add(processedInline);
                            }
                        }
                        else
                        {
                            span.Inlines.Add(childRun);
                        }
                    }
                    else
                    {
                        span.Inlines.Add(childInline);
                    }
                }
                
                // 将处理后的 Span 添加到原段落
                paragraph.Inlines.Add(span);
            }
            else if (inline is Hyperlink existingHyperlink)
            {
                // 处理已有的 Hyperlink（由 Markdig 创建），确保有事件处理
                System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] 处理已有 Hyperlink: {existingHyperlink.NavigateUri}");
                
                // 如果是图片 URL，转换为图片
                if (ImageUrlRegex.IsMatch(existingHyperlink.NavigateUri?.ToString() ?? ""))
                {
                    System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] Hyperlink 是图片 URL，转换为图片");
                    var imageInline = new InlineUIContainer();
                    try
                    {
                        var image = new Image
                        {
                            Source = new System.Windows.Media.Imaging.BitmapImage(existingHyperlink.NavigateUri),
                            MaxWidth = 400,
                            Stretch = Stretch.Uniform,
                            Margin = new Thickness(0, 4, 0, 4)
                        };
                        imageInline.Child = image;
                        paragraph.Inlines.Add(imageInline);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] 图片加载失败：{ex.Message}");
                        paragraph.Inlines.Add(existingHyperlink);
                    }
                }
                else
                {
                    // 确保有 RequestNavigate 事件处理
                    existingHyperlink.RequestNavigate -= Hyperlink_RequestNavigate; // 先移除避免重复
                    existingHyperlink.RequestNavigate += Hyperlink_RequestNavigate;
                    
                    // 设置样式
                    existingHyperlink.Foreground = new SolidColorBrush(Color.FromRgb(0, 102, 204));
                    existingHyperlink.TextDecorations = TextDecorations.Underline;
                    
                    // 添加鼠标悬停效果
                    existingHyperlink.MouseEnter += (s, e) =>
                    {
                        existingHyperlink.Foreground = new SolidColorBrush(Color.FromRgb(204, 0, 0));
                    };
                    existingHyperlink.MouseLeave += (s, e) =>
                    {
                        existingHyperlink.Foreground = new SolidColorBrush(Color.FromRgb(0, 102, 204));
                    };
                    
                    paragraph.Inlines.Add(existingHyperlink);
                    System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] Hyperlink 已添加事件处理");
                }
            }
            else
            {
                paragraph.Inlines.Add(inline);
            }
        }
        
        System.Diagnostics.Debug.WriteLine($"[ConvertParagraphUrlsToLinks] 完成，段落现有 {paragraph.Inlines.Count} 个内联元素");
    }

    /// <summary>
    /// 处理段落中已有的 Hyperlink，将图片 URL 转换为图片
    /// </summary>
    public static void ConvertExistingHyperlinksToImages(Paragraph paragraph)
    {
        var inlines = paragraph.Inlines.ToList();
        paragraph.Inlines.Clear();
        
        foreach (var inline in inlines)
        {
            if (inline is Hyperlink hyperlink)
            {
                string url = hyperlink.NavigateUri?.ToString() ?? "";
                
                if (!string.IsNullOrEmpty(url) && ImageUrlRegex.IsMatch(url))
                {
                    var imageInline = new InlineUIContainer();
                    var image = new Image
                    {
                        Source = new System.Windows.Media.Imaging.BitmapImage(new Uri(url)),
                        MaxWidth = 400,
                        Stretch = Stretch.Uniform,
                        Margin = new Thickness(0, 4, 0, 4)
                    };
                    imageInline.Child = image;
                    paragraph.Inlines.Add(imageInline);
                }
                else
                {
                    paragraph.Inlines.Add(hyperlink);
                }
            }
            else
            {
                paragraph.Inlines.Add(inline);
            }
        }
    }

    /// <summary>
    /// Hyperlink 点击事件处理 - 使用浏览器打开 URL
    /// </summary>
    private static void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = e.Uri.AbsoluteUri,
                UseShellExecute = true
            });
            System.Diagnostics.Debug.WriteLine($"打开链接：{e.Uri.AbsoluteUri}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"打开链接失败：{ex.Message}");
            MessageBox.Show($"无法打开链接：{e.Uri.AbsoluteUri}\n错误：{ex.Message}", "错误",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        e.Handled = true;
    }
}
