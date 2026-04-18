using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace EmbeddedGPT.Core.Preview;

/// <summary>
/// 预览服务实现
/// </summary>
public class PreviewService : IPreviewService
{
    /// <summary>
    /// 检测文本中的所有可预览代码块
    /// </summary>
    public PreviewDetectionResult DetectCodeBlocks(string content)
    {
        var result = new PreviewDetectionResult();
        
        if (string.IsNullOrWhiteSpace(content))
            return result;

        // 1. 检测标准代码块
        var standardBlocks = DetectStandardCodeBlocks(content);
        result.CodeBlocks.AddRange(standardBlocks);

        // 2. 如果没有标准代码块，检测嵌入内容
        if (result.CodeBlocks.Count == 0)
        {
            var embeddedBlocks = DetectEmbeddedContent(content);
            result.CodeBlocks.AddRange(embeddedBlocks);
        }

        // 3. 检测代码片段
        var snippetBlocks = DetectCodeSnippets(content);
        result.CodeBlocks.AddRange(snippetBlocks);

        return result;
    }

    private List<CodeBlockInfo> DetectStandardCodeBlocks(string fullContent)
    {
        var blocks = new List<CodeBlockInfo>();
        var codeBlockPattern = @"```\s*(\w*)\s*[\r\n]+([\s\S]*?)```";
        var matches = Regex.Matches(fullContent, codeBlockPattern, RegexOptions.IgnoreCase);
        
        foreach (Match match in matches)
        {
            string lang = match.Groups[1].Value.Trim().ToLower();
            string content = match.Groups[2].Value.Trim();
            var blockInfo = AnalyzeContent(lang, content);
            if (blockInfo != null)
            {
                blocks.Add(blockInfo);
            }
        }
        return blocks;
    }

    private List<CodeBlockInfo> DetectEmbeddedContent(string fullContent)
    {
        var blocks = new List<CodeBlockInfo>();

        // 检测完整HTML文档
        var htmlDocPattern = @"<(!DOCTYPE\s+html|html)[^>]*>[\s\S]*?</html>";
        var htmlMatches = Regex.Matches(fullContent, htmlDocPattern, RegexOptions.IgnoreCase);
        foreach (Match match in htmlMatches)
        {
            blocks.Add(new CodeBlockInfo
            {
                Type = CodeBlockType.Html,
                Language = "html",
                Content = match.Value,
                ProcessedContent = match.Value,
                Description = "HTML网页 (完整文档)",
                FileName = "preview.html"
            });
        }

        // 检测SVG
        var svgPattern = @"<svg[^>]*>[\s\S]*?</svg>";
        var svgMatches = Regex.Matches(fullContent, svgPattern, RegexOptions.IgnoreCase);
        foreach (Match match in svgMatches)
        {
            if (!blocks.Any(b => b.Content.Contains(match.Value)))
            {
                blocks.Add(new CodeBlockInfo
                {
                    Type = CodeBlockType.Svg,
                    Language = "svg",
                    Content = match.Value,
                    ProcessedContent = match.Value,
                    Description = "SVG矢量图形",
                    FileName = "preview.svg"
                });
            }
        }

        return blocks;
    }

    private List<CodeBlockInfo> DetectCodeSnippets(string fullContent)
    {
        var blocks = new List<CodeBlockInfo>();
        var lines = fullContent.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);

        // 检测Mermaid
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (IsMermaidStartLine(line))
            {
                var mermaidContent = ExtractMermaidContent(lines, i);
                if (!string.IsNullOrEmpty(mermaidContent))
                {
                    blocks.Add(new CodeBlockInfo
                    {
                        Type = CodeBlockType.Mermaid,
                        Language = "mermaid",
                        Content = mermaidContent,
                        ProcessedContent = mermaidContent,
                        Description = "Mermaid图表",
                        FileName = "diagram.mmd"
                    });
                }
            }
        }

        // 检测Base64图片
        var base64Pattern = @"[A-Za-z0-9+/]{100,}={0,2}";
        var base64Matches = Regex.Matches(fullContent, base64Pattern);
        foreach (Match match in base64Matches)
        {
            if (IsValidImageBase64(match.Value))
            {
                blocks.Add(new CodeBlockInfo
                {
                    Type = CodeBlockType.ImageBase64,
                    Language = "base64",
                    Content = match.Value,
                    ProcessedContent = match.Value,
                    Description = DetectImageType(match.Value) + "图片 (Base64)",
                    FileName = "image." + GetImageExtension(match.Value)
                });
                break;
            }
        }

        // 检测Markdown思维导图
        if (IsMarkdownMindmap(fullContent))
        {
            blocks.Add(new CodeBlockInfo
            {
                Type = CodeBlockType.MarkdownMindmap,
                Language = "markdown",
                Content = fullContent,
                ProcessedContent = fullContent,
                Description = "Markdown思维导图",
                FileName = "mindmap.md"
            });
        }

        return blocks;
    }

    /// <summary>
    /// 分析内容类型
    /// </summary>
    public CodeBlockInfo? AnalyzeContent(string language, string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return null;

        // Mermaid
        if (language == "mermaid" || IsMermaidStartLine(content))
        {
            return new CodeBlockInfo
            {
                Type = CodeBlockType.Mermaid,
                Language = "mermaid",
                Content = content,
                ProcessedContent = content,
                Description = "Mermaid图表",
                FileName = "diagram.mmd"
            };
        }

        // SVG
        if (language == "svg" || content.StartsWith("<svg", StringComparison.OrdinalIgnoreCase))
        {
            return new CodeBlockInfo
            {
                Type = CodeBlockType.Svg,
                Language = "svg",
                Content = content,
                ProcessedContent = content,
                Description = "SVG矢量图形",
                FileName = "preview.svg"
            };
        }

        // HTML
        if (language == "html" || language == "htm" || IsHtmlContent(content))
        {
            return new CodeBlockInfo
            {
                Type = CodeBlockType.Html,
                Language = "html",
                Content = content,
                ProcessedContent = content,
                Description = "HTML网页",
                FileName = "preview.html"
            };
        }

        // Base64图片
        if (language == "base64" || IsBase64Image(content))
        {
            var base64Data = ExtractBase64Data(content);
            if (!string.IsNullOrEmpty(base64Data))
            {
                return new CodeBlockInfo
                {
                    Type = CodeBlockType.ImageBase64,
                    Language = "base64",
                    Content = base64Data,
                    ProcessedContent = base64Data,
                    Description = DetectImageType(base64Data) + "图片 (Base64)",
                    FileName = "image." + GetImageExtension(base64Data)
                };
            }
        }

        // Markdown
        if (language == "markdown" || language == "md")
        {
            return new CodeBlockInfo
            {
                Type = CodeBlockType.MarkdownMindmap,
                Language = "markdown",
                Content = content,
                ProcessedContent = content,
                Description = "Markdown文档",
                FileName = "document.md"
            };
        }

        // 纯代码
        if (!string.IsNullOrEmpty(language))
        {
            return new CodeBlockInfo
            {
                Type = CodeBlockType.PlainCode,
                Language = language,
                Content = content,
                ProcessedContent = content,
                Description = $"{language.ToUpper()} 代码",
                FileName = $"code.{language}"
            };
        }

        return null;
    }

    private bool IsMermaidStartLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return false;

        var lower = line.ToLower().Trim();
        var mermaidKeywords = new[] {
            "graph ", "graph:", "graph td", "graph lr", "graph bt", "graph rl",
            "flowchart ", "flowchart:", "flowchart td", "flowchart lr",
            "sequence diagram", "sequencediagram",
            "class diagram", "classdiagram",
            "state diagram", "statediagram",
            "er diagram", "erdiagram",
            "journey", "gantt", "pie ", "pie:", "mindmap",
            "gitgraph", "git graph",
            "timeline", "sankey", "xychart"
        };
        return mermaidKeywords.Any(keyword =>
            lower.StartsWith(keyword) || lower.Contains(keyword));
    }

    private string ExtractMermaidContent(string[] lines, int startIndex)
    {
        var sb = new StringBuilder();
        sb.AppendLine(lines[startIndex]);
        for (int i = startIndex + 1; i < lines.Length; i++)
        {
            string line = lines[i];
            string trimmed = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                break;
            if (trimmed.StartsWith("```") || (trimmed.StartsWith("<") && !trimmed.StartsWith("</")))
                break;
            if (trimmed.Contains("：") || trimmed.Contains("在这个") || trimmed.Contains("你可以"))
                break;
            sb.AppendLine(line);
        }
        return sb.ToString().Trim();
    }

    private bool IsMarkdownMindmap(string content)
    {
        var lines = content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        int headerCount = lines.Count(l => l.TrimStart().StartsWith("#") && l.Trim().Length > 1);
        bool hasMindmapKeyword = content.Contains("思维导图") ||
                                 content.Contains("mindmap") ||
                                 content.Contains("项目规划") ||
                                 content.Contains("项目概述");
        return headerCount >= 3 && hasMindmapKeyword;
    }

    private bool IsHtmlContent(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return false;

        var lower = content.ToLower();
        var htmlTags = new[] {
            "<!doctype", "<html", "<head", "<body", "<div", "<span",
            "<p>", "<h1", "<h2", "<form", "<input", "<button", "<table",
            "<script", "<style", "<img", "<a ", "<ul", "<ol", "<li"
        };
        return htmlTags.Any(tag => lower.Contains(tag));
    }

    private bool IsBase64Image(string content)
    {
        if (string.IsNullOrWhiteSpace(content) || content.Length < 50)
            return false;

        var clean = content;
        if (content.Contains("base64,"))
        {
            clean = content.Substring(content.IndexOf("base64,") + 7);
        }
        clean = clean.Trim();

        if (!Regex.IsMatch(clean, @"^[A-Za-z0-9+/]+={0,2}$"))
            return false;

        try
        {
            var bytes = Convert.FromBase64String(clean);
            if (bytes.Length > 4)
            {
                if (bytes[0] == 0x89 && bytes[1] == 0x50) return true; // PNG
                if (bytes[0] == 0xFF && bytes[1] == 0xD8) return true; // JPEG
                if (bytes[0] == 0x47 && bytes[1] == 0x49) return true; // GIF
            }
        }
        catch { }
        return false;
    }

    private bool IsValidImageBase64(string base64String)
    {
        try
        {
            var bytes = Convert.FromBase64String(base64String);
            if (bytes.Length < 10) return false;
            if (bytes[0] == 0x89 && bytes[1] == 0x50) return true;
            if (bytes[0] == 0xFF && bytes[1] == 0xD8) return true;
            if (bytes[0] == 0x47 && bytes[1] == 0x49) return true;
            return false;
        }
        catch
        {
            return false;
        }
    }

    private string ExtractBase64Data(string content)
    {
        if (content.Contains("base64,"))
        {
            return content.Substring(content.IndexOf("base64,") + 7).Trim();
        }
        return content.Trim();
    }

    /// <summary>
    /// 检测图片类型
    /// </summary>
    public string DetectImageType(string base64Data)
    {
        if (base64Data.StartsWith("/9j/")) return "JPEG";
        if (base64Data.StartsWith("iVBORw0KGgo")) return "PNG";
        if (base64Data.StartsWith("R0lGOD")) return "GIF";
        return "未知";
    }

    /// <summary>
    /// 获取图片扩展名
    /// </summary>
    public string GetImageExtension(string base64Data)
    {
        return DetectImageType(base64Data).ToLower() switch
        {
            "jpeg" => "jpg",
            "png" => "png",
            "gif" => "gif",
            _ => "png"
        };
    }

    /// <summary>
    /// 格式化文件大小
    /// </summary>
    public string FormatFileSize(long bytes)
    {
        const int scale = 1024;
        string[] orders = { "B", "KB", "MB", "GB" };
        int order = 0;
        double size = bytes;
        while (size >= scale && order < orders.Length - 1)
        {
            size /= scale;
            order++;
        }
        return $"{size:0.##} {orders[order]}";
    }

    /// <summary>
    /// 包装HTML内容
    /// </summary>
    public string WrapHtmlContent(string htmlContent)
    {
        if (htmlContent.Trim().StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) ||
            htmlContent.Trim().StartsWith("<html", StringComparison.OrdinalIgnoreCase))
        {
            return htmlContent;
        }

        return $@"<!DOCTYPE html>
<html>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <style>
        body {{ 
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif;
            line-height: 1.6;
            padding: 20px;
            margin: 0;
            background: #fff;
        }}
        pre {{
            background: #f5f5f5;
            padding: 15px;
            border-radius: 5px;
            overflow-x: auto;
        }}
        code {{
            font-family: 'Consolas', 'Monaco', 'Courier New', monospace;
            background: #f5f5f5;
            padding: 2px 5px;
            border-radius: 3px;
        }}
        img {{ max-width: 100%; height: auto; }}
        table {{ border-collapse: collapse; width: 100%; }}
        th, td {{ border: 1px solid #ddd; padding: 8px; text-align: left; }}
        th {{ background: #f5f5f5; }}
    </style>
</head>
<body>
{htmlContent}
</body>
</html>";
    }

    /// <summary>
    /// 包装SVG内容
    /// </summary>
    public string WrapSvgContent(string svgContent)
    {
        return $@"<!DOCTYPE html>
<html>
<head>
    <style>
        body {{ margin: 0; display: flex; justify-content: center; align-items: center; min-height: 100vh; background: #f0f0f0; }}
        .svg-container {{ background: white; padding: 20px; box-shadow: 0 2px 10px rgba(0,0,0,0.1); }}
        svg {{ max-width: 100%; height: auto; }}
    </style>
</head>
<body>
    <div class='svg-container'>
        {svgContent}
    </div>
</body>
</html>";
    }

    /// <summary>
    /// 包装图片URL
    /// </summary>
    public string WrapImageUrlContent(string imageUrl)
    {
        return $@"<!DOCTYPE html>
<html>
<head>
    <style>
        body {{ margin: 0; display: flex; justify-content: center; align-items: center; min-height: 100vh; background: #f0f0f0; }}
        img {{ max-width: 90%; max-height: 90vh; box-shadow: 0 4px 6px rgba(0,0,0,0.1); }}
        .error {{ color: red; font-family: sans-serif; }}
    </style>
</head>
<body>
    <img src='{imageUrl}' onerror='this.outerHTML=""<div class=error>图片加载失败</div>""' />
</body>
</html>";
    }

    /// <summary>
    /// 包装Base64图片
    /// </summary>
    public string WrapBase64ImageContent(string base64Data, string imageType)
    {
        string mimeType = imageType.ToLower() switch
        {
            "jpeg" or "jpg" => "image/jpeg",
            "png" => "image/png",
            "gif" => "image/gif",
            _ => "image/png"
        };

        return $@"<!DOCTYPE html>
<html>
<head>
    <style>
        body {{ margin: 0; display: flex; justify-content: center; align-items: center; min-height: 100vh; background: #f0f0f0; }}
        img {{ max-width: 90%; max-height: 90vh; box-shadow: 0 4px 6px rgba(0,0,0,0.1); }}
    </style>
</head>
<body>
    <img src='data:{mimeType};base64,{base64Data}' />
</body>
</html>";
    }

    /// <summary>
    /// 生成Mermaid预览HTML
    /// </summary>
    public string GenerateMermaidHtml(string mermaidContent)
    {
        return $@"<!DOCTYPE html>
<html>
<head>
    <meta charset='UTF-8'>
    <script src='https://cdn.jsdelivr.net/npm/mermaid@10/dist/mermaid.min.js'></script>
    <style>
        body {{ 
            margin: 0; 
            padding: 20px; 
            background: #f5f5f5;
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
        }}
        .mermaid {{ 
            background: white; 
            padding: 20px; 
            border-radius: 8px;
            box-shadow: 0 2px 8px rgba(0,0,0,0.1);
        }}
    </style>
</head>
<body>
    <div class='mermaid'>
{mermaidContent}
    </div>
    <script>
        mermaid.initialize({{ 
            startOnLoad: true,
            theme: 'default',
            securityLevel: 'loose'
        }});
    </script>
</body>
</html>";
    }

    /// <summary>
    /// 生成Markdown思维导图HTML
    /// </summary>
    public string GenerateMindmapHtml(string markdownContent)
    {
        // 将Markdown转换为思维导图数据
        var lines = markdownContent.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        var root = new { name = "思维导图", children = new List<object>() };
        var currentLevel1 = root;
        object? currentLevel2 = null;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmed)) continue;

            var match = Regex.Match(trimmed, "^(#+)\\s*(.+)$");
            if (match.Success)
            {
                int level = match.Groups[1].Value.Length;
                string text = match.Groups[2].Value.Trim();

                if (level == 1)
                {
                    root = new { name = text, children = new List<object>() };
                    currentLevel1 = root;
                    currentLevel2 = null;
                }
                else if (level == 2)
                {
                    var newNode = new { name = text, children = new List<object>() };
                    ((List<object>)currentLevel1.children).Add(newNode);
                    currentLevel2 = newNode;
                }
                else if (level == 3 && currentLevel2 != null)
                {
                    var newNode = new { name = text, children = new List<object>() };
                    ((List<object>)((dynamic)currentLevel2).children).Add(newNode);
                }
            }
        }

        string jsonData = System.Text.Json.JsonSerializer.Serialize(root);

        return $@"<!DOCTYPE html>
<html>
<head>
    <meta charset='UTF-8'>
    <script src='https://d3js.org/d3.v7.min.js'></script>
    <script src='https://cdn.jsdelivr.net/npm/d3-flextree@2.1.2/build/d3-flextree.min.js'></script>
    <style>
        body {{ margin: 0; padding: 20px; background: #f5f5f5; font-family: sans-serif; }}
        #mindmap {{ width: 100%; height: 100vh; background: white; border-radius: 8px; box-shadow: 0 2px 8px rgba(0,0,0,0.1); }}
        .node circle {{ fill: #4CAF50; stroke: #fff; stroke-width: 2px; }}
        .node text {{ font: 14px sans-serif; }}
        .link {{ fill: none; stroke: #ccc; stroke-width: 2px; }}
    </style>
</head>
<body>
    <div id='mindmap'></div>
    <script>
        const data = {jsonData};
        
        const width = document.getElementById('mindmap').clientWidth;
        const height = document.getElementById('mindmap').clientHeight;
        
        const svg = d3.select('#mindmap').append('svg')
            .attr('width', width)
            .attr('height', height)
            .call(d3.zoom().on('zoom', (event) => {{
                g.attr('transform', event.transform);
            }}));
            
        const g = svg.append('g')
            .attr('transform', 'translate(100,' + height/2 + ')');
            
        const treeLayout = d3.tree().size([height - 100, width - 200]);
        const root = d3.hierarchy(data);
        treeLayout(root);
        
        g.selectAll('.link')
            .data(root.links())
            .enter().append('path')
            .attr('class', 'link')
            .attr('d', d3.linkHorizontal()
                .x(d => d.y)
                .y(d => d.x));
                
        const node = g.selectAll('.node')
            .data(root.descendants())
            .enter().append('g')
            .attr('class', 'node')
            .attr('transform', d => 'translate(' + d.y + ',' + d.x + ')');
            
        node.append('circle').attr('r', 6);
        node.append('text')
            .attr('dy', '.35em')
            .attr('x', d => d.children ? -10 : 10)
            .style('text-anchor', d => d.children ? 'end' : 'start')
            .text(d => d.data.name);
    </script>
</body>
</html>";
    }

    /// <summary>
    /// 生成代码预览HTML
    /// </summary>
    public string GenerateCodeHtml(string code, string language)
    {
        string escapedCode = WebUtility.HtmlEncode(code);
        return $@"<!DOCTYPE html>
<html>
<head>
    <meta charset='UTF-8'>
    <link rel='stylesheet' href='https://cdnjs.cloudflare.com/ajax/libs/highlight.js/11.9.0/styles/github.min.css'>
    <script src='https://cdnjs.cloudflare.com/ajax/libs/highlight.js/11.9.0/highlight.min.js'></script>
    <script src='https://cdnjs.cloudflare.com/ajax/libs/highlight.js/11.9.0/languages/{language}.min.js'></script>
    <style>
        body {{ 
            margin: 0; 
            padding: 20px; 
            background: #f5f5f5;
            font-family: 'Consolas', 'Monaco', 'Courier New', monospace;
        }}
        pre {{
            background: white;
            padding: 20px;
            border-radius: 8px;
            box-shadow: 0 2px 8px rgba(0,0,0,0.1);
            overflow-x: auto;
        }}
        code {{
            font-family: 'Consolas', 'Monaco', 'Courier New', monospace;
            font-size: 14px;
            line-height: 1.5;
        }}
    </style>
</head>
<body>
    <pre><code class='language-{language}'>{escapedCode}</code></pre>
    <script>hljs.highlightAll();</script>
</body>
</html>";
    }
}
