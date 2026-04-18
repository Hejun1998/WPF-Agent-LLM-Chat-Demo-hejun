using System.Text.Json.Serialization;

namespace EmbeddedGPT.Core.Chat;

/// <summary>
/// 文档文件信息
/// </summary>
public class DocFileInfo
{
    [JsonPropertyName("doc_id")]
    public string DocId { get; set; } = string.Empty;
    
    [JsonPropertyName("file_name")]
    public string FileName { get; set; } = string.Empty;
    
    [JsonPropertyName("file_type")]
    public string FileType { get; set; } = string.Empty;
    
    [JsonPropertyName("file_size")]
    public string FileSize { get; set; } = string.Empty;
    
    [JsonPropertyName("file_url")]
    public string FileUrl { get; set; } = string.Empty;
}

/// <summary>
/// AI 回复消息事件参数
/// </summary>
public class ChatMessageEventArgs : EventArgs
{
    public string Content { get; set; } = string.Empty;
    public bool IsFinal { get; set; }
    public string RecordId { get; set; } = string.Empty;
    public string SessionId { get; set; } = string.Empty;
}

/// <summary>
/// 引用资料事件参数
/// </summary>
public class ReferencesEventArgs : EventArgs
{
    public List<ReferenceInfo> References { get; set; } = new();
    public string RecordId { get; set; } = string.Empty;
}

/// <summary>
/// 引用资料信息
/// </summary>
public class ReferenceInfo
{
    public int Type { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
}

/// <summary>
/// 错误事件参数
/// </summary>
public class ChatErrorEventArgs : EventArgs
{
    public int Code { get; set; }
    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// 响应完成事件参数
/// </summary>
public class ResponseCompletedEventArgs : EventArgs
{
    public string RecordId { get; set; } = string.Empty;
    public string SessionId { get; set; } = string.Empty;
}
