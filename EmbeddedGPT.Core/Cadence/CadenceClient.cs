using System.Net.Sockets;
using System.Text;

namespace EmbeddedGPT.Core.Cadence;

/// <summary>
/// Cadence Socket 客户端实现
/// </summary>
public class CadenceClient : ICadenceClient
{
    private TcpClient? _client;
    private bool _disposed;
    private int _selectionCount;

    public event EventHandler<ConnectionStateChangedEventArgs>? ConnectionStateChanged;
    public event EventHandler<CadenceDataReceivedEventArgs>? DataReceived;
    public event EventHandler<SelectionCountChangedEventArgs>? SelectionCountChanged;

    public bool IsConnected => _client?.Connected ?? false;

    public int SelectionCount
    {
        get => _selectionCount;
        private set
        {
            if (_selectionCount != value)
            {
                _selectionCount = value;
                SelectionCountChanged?.Invoke(this, new SelectionCountChangedEventArgs { SelectionCount = value });
            }
        }
    }

    public async Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        try
        {
            _client = new TcpClient();
            await _client.ConnectAsync(host, port, cancellationToken);

            ConnectionStateChanged?.Invoke(this, new ConnectionStateChangedEventArgs { IsConnected = true });
        }
        catch
        {
            await DisconnectAsync();
            throw;
        }
    }

    public async Task<string?> SendCommandAsync(string command, CancellationToken cancellationToken = default)
    {
        if (!IsConnected || _client?.GetStream() == null)
        {
            throw new InvalidOperationException("未连接到 Cadence");
        }

        try
        {
            var stream = _client.GetStream();

            // 清空输入缓冲区
            while (stream.DataAvailable)
            {
                byte[] clearBuffer = new byte[1024];
                await stream.ReadAsync(clearBuffer, 0, clearBuffer.Length, cancellationToken);
            }

            // 发送命令
            byte[] commandBytes = Encoding.UTF8.GetBytes($"{command}\n");
            await stream.WriteAsync(commandBytes, 0, commandBytes.Length, cancellationToken);
            await stream.FlushAsync(cancellationToken);

            // 读取响应
            var responseBuilder = new StringBuilder();
            byte[] buffer = new byte[8192];
            DateTime startTime = DateTime.Now;
            bool isCompleted = false;

            while ((DateTime.Now - startTime).TotalSeconds < 5 && !isCompleted && !cancellationToken.IsCancellationRequested)
            {
                if (stream.DataAvailable)
                {
                    int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);
                    if (bytesRead > 0)
                    {
                        string chunk = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                        responseBuilder.Append(chunk);

                        string current = responseBuilder.ToString().Trim();
                        if (current.EndsWith("}") && current.StartsWith("{"))
                        {
                            isCompleted = true;
                            break;
                        }
                    }
                }
                else
                {
                    await Task.Delay(50, cancellationToken);
                }
            }

            string result = responseBuilder.ToString().Trim();
            return (result.StartsWith("{") && result.EndsWith("}")) ? result : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public Task DisconnectAsync()
    {
        if (_client != null)
        {
            try
            {
                _client.Close();
                _client.Dispose();
            }
            catch
            {
                // 忽略关闭异常
            }
            finally
            {
                _client = null;
            }
        }

        ConnectionStateChanged?.Invoke(this, new ConnectionStateChangedEventArgs { IsConnected = false });
        return Task.CompletedTask;
    }

    public System.IO.Stream? GetStream()
    {
        return _client?.GetStream();
    }

    public void Dispose()
    {
        if (_disposed) return;

        DisconnectAsync().ConfigureAwait(false).GetAwaiter().GetResult();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
