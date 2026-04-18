namespace EmbeddedGPT.Core.FileUpload;

/// <summary>
/// 文件上传服务接口
/// </summary>
public interface IFileUploadService
{
    /// <summary>
    /// 上传文件并解析
    /// </summary>
    Task<UploadResult> UploadAndParseAsync(
        string filePath,
        string appKey,
        string sessionId,
        CosCredentialData credentials,
        string docParseApiUrl,
        IProgress<UploadProgressEventArgs>? progress = null,
        CancellationToken cancellationToken = default);
}
