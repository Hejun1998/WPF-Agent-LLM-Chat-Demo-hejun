namespace EmbeddedGPT.Core.Cadence;

/// <summary>
/// Cadence 连接状态变化事件参数
/// </summary>
public class ConnectionStateChangedEventArgs : EventArgs
{
    public bool IsConnected { get; set; }
}

/// <summary>
/// Cadence 数据接收事件参数
/// </summary>
public class CadenceDataReceivedEventArgs : EventArgs
{
    public string Command { get; set; } = string.Empty;
    public string Response { get; set; } = string.Empty;
}

/// <summary>
/// Cadence 选中数量变化事件参数
/// </summary>
public class SelectionCountChangedEventArgs : EventArgs
{
    public int SelectionCount { get; set; }
}
