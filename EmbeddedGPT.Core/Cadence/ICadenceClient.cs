namespace EmbeddedGPT.Core.Cadence;

/// <summary>
/// Cadence Socket 客户端接口
/// </summary>
public interface ICadenceClient : IDisposable
{
    /// <summary>
    /// 连接状态变化事件
    /// </summary>
    event EventHandler<ConnectionStateChangedEventArgs> ConnectionStateChanged;
    
    /// <summary>
    /// 数据接收事件
    /// </summary>
    event EventHandler<CadenceDataReceivedEventArgs> DataReceived;
    
    /// <summary>
    /// 选中数量变化事件
    /// </summary>
    event EventHandler<SelectionCountChangedEventArgs> SelectionCountChanged;
    
    /// <summary>
    /// 是否已连接
    /// </summary>
    bool IsConnected { get; }
    
    /// <summary>
    /// 当前选中数量
    /// </summary>
    int SelectionCount { get; }
    
    /// <summary>
    /// 连接到 Cadence
    /// </summary>
    Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 发送指令
    /// </summary>
    Task<string?> SendCommandAsync(string command, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// 断开连接
    /// </summary>
    Task DisconnectAsync();
    
    /// <summary>
    /// 获取网络流
    /// </summary>
    System.IO.Stream? GetStream();
}
