using System.Text.Json.Serialization;

namespace EmbeddedGPT.Core.FileUpload;

/// <summary>
/// COS 凭证数据
/// </summary>
public class CosCredentialData
{
    [JsonPropertyName("bucket")]
    public string Bucket { get; set; } = string.Empty;
    
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;
    
    [JsonPropertyName("region")]
    public string Region { get; set; } = string.Empty;
    
    [JsonPropertyName("upload_path")]
    public string UploadPath { get; set; } = string.Empty;
    
    [JsonPropertyName("tmp_secret_id")]
    public string TmpSecretId { get; set; } = string.Empty;
    
    [JsonPropertyName("tmp_secret_key")]
    public string TmpSecretKey { get; set; } = string.Empty;
    
    [JsonPropertyName("token")]
    public string Token { get; set; } = string.Empty;
}

/// <summary>
/// COS 上传结果
/// </summary>
public class CosUploadResult
{
    public string CosUrl { get; set; } = string.Empty;
    public string ETag { get; set; } = string.Empty;
    public string CosHash { get; set; } = string.Empty;
    public string FileSize { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FileType { get; set; } = string.Empty;
}

/// <summary>
/// 文档解析进度事件
/// </summary>
public class DocParseProgressEvent
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;
    
    [JsonPropertyName("payload")]
    public DocParsePayload Payload { get; set; } = new();
    
    [JsonPropertyName("message_id")]
    public string MessageId { get; set; } = string.Empty;
}

/// <summary>
/// 文档解析载荷
/// </summary>
public class DocParsePayload
{
    [JsonPropertyName("doc_id")]
    public string DocId { get; set; } = string.Empty;
    
    [JsonPropertyName("error_message")]
    public string ErrorMessage { get; set; } = string.Empty;
    
    [JsonPropertyName("is_final")]
    public bool IsFinal { get; set; }
    
    [JsonPropertyName("process")]
    public int Process { get; set; }
    
    [JsonPropertyName("session_id")]
    public string SessionId { get; set; } = string.Empty;
    
    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;
    
    [JsonPropertyName("timestamp")]
    public long Timestamp { get; set; }
    
    [JsonPropertyName("trace_id")]
    public string TraceId { get; set; } = string.Empty;
}

/// <summary>
/// 上传进度事件参数
/// </summary>
public class UploadProgressEventArgs : EventArgs
{
    public int Progress { get; set; }
    public string Status { get; set; } = string.Empty;
}

/// <summary>
/// 上传结果
/// </summary>
public class UploadResult
{
    public bool Success { get; set; }
    public string? DocId { get; set; }
    public string? Error { get; set; }
}
