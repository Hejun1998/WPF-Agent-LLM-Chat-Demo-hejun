namespace EmbeddedGPT.Core.Preview;

/// <summary>
/// 预览服务接口 - 用于检测和准备预览内容
/// </summary>
public interface IPreviewService
{
    /// <summary>
    /// 检测文本中的所有可预览代码块
    /// </summary>
    /// <param name="content">要检测的文本内容</param>
    /// <returns>检测结果</returns>
    PreviewDetectionResult DetectCodeBlocks(string content);

    /// <summary>
    /// 检测单个代码块
    /// </summary>
    /// <param name="language">语言标识</param>
    /// <param name="content">代码内容</param>
    /// <returns>代码块信息，如果无法预览则返回null</returns>
    CodeBlockInfo? AnalyzeContent(string language, string content);

    /// <summary>
    /// 包装HTML内容（添加样式等）
    /// </summary>
    /// <param name="htmlContent">原始HTML</param>
    /// <returns>包装后的完整HTML文档</returns>
    string WrapHtmlContent(string htmlContent);

    /// <summary>
    /// 包装SVG内容
    /// </summary>
    /// <param name="svgContent">SVG代码</param>
    /// <returns>包装后的HTML文档</returns>
    string WrapSvgContent(string svgContent);

    /// <summary>
    /// 包装图片URL
    /// </summary>
    /// <param name="imageUrl">图片URL</param>
    /// <returns>包装后的HTML文档</returns>
    string WrapImageUrlContent(string imageUrl);

    /// <summary>
    /// 包装Base64图片
    /// </summary>
    /// <param name="base64Data">Base64数据</param>
    /// <param name="imageType">图片类型</param>
    /// <returns>包装后的HTML文档</returns>
    string WrapBase64ImageContent(string base64Data, string imageType);

    /// <summary>
    /// 生成Mermaid预览HTML
    /// </summary>
    /// <param name="mermaidContent">Mermaid图表代码</param>
    /// <returns>完整的HTML文档</returns>
    string GenerateMermaidHtml(string mermaidContent);

    /// <summary>
    /// 生成Markdown思维导图HTML
    /// </summary>
    /// <param name="markdownContent">Markdown内容</param>
    /// <returns>完整的HTML文档</returns>
    string GenerateMindmapHtml(string markdownContent);

    /// <summary>
    /// 生成代码预览HTML
    /// </summary>
    /// <param name="code">代码内容</param>
    /// <param name="language">编程语言</param>
    /// <returns>完整的HTML文档</returns>
    string GenerateCodeHtml(string code, string language);

    /// <summary>
    /// 检测图片类型
    /// </summary>
    /// <param name="base64Data">Base64数据</param>
    /// <returns>图片类型描述</returns>
    string DetectImageType(string base64Data);

    /// <summary>
    /// 获取图片扩展名
    /// </summary>
    /// <param name="base64Data">Base64数据</param>
    /// <returns>扩展名</returns>
    string GetImageExtension(string base64Data);

    /// <summary>
    /// 格式化文件大小
    /// </summary>
    /// <param name="bytes">字节数</param>
    /// <returns>格式化后的字符串</returns>
    string FormatFileSize(long bytes);
}
