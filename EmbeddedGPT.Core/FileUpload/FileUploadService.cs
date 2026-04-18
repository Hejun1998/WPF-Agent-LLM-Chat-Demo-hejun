using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.IO;
using COSXML;
using COSXML.Auth;
using COSXML.Model.Object;

namespace EmbeddedGPT.Core.FileUpload;

/// <summary>
/// 文件上传服务实现 - 支持 COS 上传和文档解析
/// </summary>
public class FileUploadService : IFileUploadService
{
    private readonly HttpClient _httpClient;
    private const string LKE_REGION = "ap-beijing";
    private const string FIXED_COS_BUCKET = "tianji-assistant-1307527972";

    public FileUploadService()
    {
        _httpClient = new HttpClient();
        _httpClient.Timeout = TimeSpan.FromMinutes(5);
    }

    public async Task<UploadResult> UploadAndParseAsync(
        string filePath,
        string appKey,
        string sessionId,
        CosCredentialData credentials,
        string docParseApiUrl,
        IProgress<UploadProgressEventArgs>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Step 1: Upload to COS
            progress?.Report(new UploadProgressEventArgs { Progress = 10, Status = "正在上传文件..." });
            var cosResult = await UploadFileToCosAsync(credentials, filePath, cancellationToken);

            if (cosResult == null)
            {
                return new UploadResult { Success = false, Error = "COS 上传失败" };
            }

            progress?.Report(new UploadProgressEventArgs { Progress = 50, Status = "上传完成，正在解析文档..." });

            // Step 2: Call document parsing API
            var docId = await CallDocParseApiAsync(
                docParseApiUrl,
                appKey,
                sessionId,
                cosResult,
                progress,
                cancellationToken);

            if (string.IsNullOrEmpty(docId))
            {
                return new UploadResult { Success = false, Error = "文档解析失败" };
            }

            progress?.Report(new UploadProgressEventArgs { Progress = 100, Status = "解析完成" });

            return new UploadResult { Success = true, DocId = docId };
        }
        catch (OperationCanceledException)
        {
            return new UploadResult { Success = false, Error = "用户取消" };
        }
        catch (Exception ex)
        {
            return new UploadResult { Success = false, Error = ex.Message };
        }
    }

    private async Task<CosUploadResult?> UploadFileToCosAsync(
        CosCredentialData cred,
        string localFilePath,
        CancellationToken cancellationToken)
    {
        try
        {
            var fileInfo = new FileInfo(localFilePath);

            CosXmlConfig config = new CosXmlConfig.Builder()
                .IsHttps(true)
                .SetRegion(cred.Region)
                .SetDebugLog(true)
                .Build();

            long expireTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 600;
            QCloudCredentialProvider credentialProvider = new DefaultSessionQCloudCredentialProvider(
                cred.TmpSecretId,
                cred.TmpSecretKey,
                expireTime,
                cred.Token
            );

            CosXmlServer cosXml = new CosXmlServer(config, credentialProvider);

            PutObjectRequest request = new PutObjectRequest(cred.Bucket, cred.UploadPath, localFilePath);
            PutObjectResult result = await Task.Run(() => cosXml.PutObject(request), cancellationToken);

            if (result.httpCode != 200 && result.httpCode != 204)
            {
                return null;
            }

            string cosHash = "";
            if (result.responseHeaders != null && result.responseHeaders.ContainsKey("x-cos-hash-crc64ecma"))
            {
                var hashValues = result.responseHeaders["x-cos-hash-crc64ecma"];
                cosHash = hashValues != null && hashValues.Count > 0 ? string.Join(",", hashValues) : "";
            }

            return new CosUploadResult
            {
                CosUrl = cred.UploadPath,
                ETag = result.eTag ?? "",
                CosHash = cosHash,
                FileSize = fileInfo.Length.ToString(),
                FileName = fileInfo.Name,
                FileType = Path.GetExtension(fileInfo.Name).TrimStart('.')
            };
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<string?> CallDocParseApiAsync(
        string docParseApiUrl,
        string appKey,
        string sessionId,
        CosUploadResult cosResult,
        IProgress<UploadProgressEventArgs>? progress,
        CancellationToken cancellationToken)
    {
        try
        {
            var requestBody = new
            {
                session_id = sessionId,
                request_id = Guid.NewGuid().ToString(),
                cos_bucket = FIXED_COS_BUCKET,
                bot_app_key = appKey,
                cos_region = LKE_REGION,
                cos_object = cosResult.CosUrl,
                file_name = cosResult.FileName,
                file_type = cosResult.FileType,
                file_size = cosResult.FileSize,
                file_hash = cosResult.CosHash
            };

            var jsonBody = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(docParseApiUrl, content, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync(cancellationToken);
                return null;
            }

            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream, Encoding.UTF8);

            string docId = null;

            while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync();
                if (string.IsNullOrWhiteSpace(line)) continue;

                if (line.StartsWith("data: "))
                {
                    var jsonData = line.Substring(6).Trim();
                    var parseProgress = JsonSerializer.Deserialize<DocParseProgressEvent>(jsonData);

                    if (parseProgress?.Payload != null)
                    {
                        if (parseProgress.Payload.Process > 0 && parseProgress.Payload.Process < 100)
                        {
                            progress?.Report(new UploadProgressEventArgs
                            {
                                Progress = 50 + (parseProgress.Payload.Process / 2),
                                Status = $"解析中 {parseProgress.Payload.Process}%"
                            });
                        }

                        if (parseProgress.Payload.IsFinal && parseProgress.Payload.Status == "SUCCESS")
                        {
                            docId = parseProgress.Payload.DocId;
                            break;
                        }
                        else if (parseProgress.Payload.Status == "FAILED")
                        {
                            return null;
                        }
                    }
                }
            }

            return docId;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        GC.SuppressFinalize(this);
    }
}
