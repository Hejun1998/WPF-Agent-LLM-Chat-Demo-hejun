namespace EmbeddedGPT.Core.Preview;

/// <summary>
/// 代码块类型
/// </summary>
public enum CodeBlockType
{
    Unknown,
    Html,
    Svg,
    ImageBase64,
    MarkdownMindmap,
    Mermaid,
    ImageUrl,
    PlainCode
}

/// <summary>
/// 代码块信息
/// </summary>
public class CodeBlockInfo
{
    public CodeBlockType Type { get; set; }
    public string Language { get; set; } = "";
    public string Content { get; set; } = "";
    public string ProcessedContent { get; set; } = "";
    public string FileName { get; set; } = "";
    public string Description { get; set; } = "";
}

/// <summary>
/// 预览内容类型
/// </summary>
public enum PreviewContentType
{
    Html,
    Svg,
    ImageBase64,
    ImageUrl,
    Mermaid,
    MarkdownMindmap,
    PlainCode
}

/// <summary>
/// 预览内容
/// </summary>
public class PreviewContent
{
    public PreviewContentType Type { get; set; }
    public string Content { get; set; } = "";
    public string Description { get; set; } = "";
    public string FileName { get; set; } = "";
    public string Language { get; set; } = "";
}

/// <summary>
/// 预览检测结果
/// </summary>
public class PreviewDetectionResult
{
    public List<CodeBlockInfo> CodeBlocks { get; set; } = new();
    public bool HasContent => CodeBlocks.Count > 0;
    public int Count => CodeBlocks.Count;
}
