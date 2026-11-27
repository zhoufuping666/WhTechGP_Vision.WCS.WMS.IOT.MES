namespace WhTechGP.Infrastructure.Communication;

/// <summary>通道状态。</summary>
public enum ChannelState
{
    Closed = 0,
    Connecting = 1,
    Connected = 2,
    Reconnecting = 3,
    Faulted = 4,
}

/// <summary>通道配置。</summary>
public class ChannelOptions
{
    /// <summary>通道名称（日志与诊断用）。</summary>
    public string Name { get; set; } = "channel";

    /// <summary>TCP 主机（串口通道忽略）。</summary>
    public string Host { get; set; } = "127.0.0.1";

    /// <summary>TCP 端口。</summary>
    public int Port { get; set; } = 502;

    /// <summary>串口名（如 COM3，串口通道使用）。</summary>
    public string PortName { get; set; } = "COM1";

    public int BaudRate { get; set; } = 9600;

    public int DataBits { get; set; } = 8;

    /// <summary>连接/打开超时。</summary>
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>接收超时（等待完整响应）。</summary>
    public TimeSpan ReceiveTimeout { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>断线后是否自动重连（WCS 设备必须开启）。</summary>
    public bool AutoReconnect { get; set; } = true;

    /// <summary>重连基础间隔（内部使用指数退避）。</summary>
    public TimeSpan ReconnectInterval { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>最大重连间隔。</summary>
    public TimeSpan MaxReconnectInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>心跳间隔（为 null 则不发心跳）。</summary>
    public TimeSpan? HeartbeatInterval { get; set; }

    /// <summary>心跳报文（为 null 则不发心跳）。</summary>
    public byte[]? HeartbeatBytes { get; set; }

    /// <summary>接收缓冲区大小。</summary>
    public int BufferSize { get; set; } = 4096;
}

/// <summary>
/// 设备通信通道抽象。屏蔽 TCP / 串口 / 后续可加的 OPC UA、S7 等差异，
/// 让 WCS 的输送机、堆垛机、扫码枪与 MES 的 PLC 数据采集共用同一套代码与重试/重连策略。
/// </summary>
public interface IChannel : IAsyncDisposable
{
    string Name { get; }

    ChannelOptions Options { get; }

    ChannelState State { get; }

    bool IsConnected { get; }

    /// <summary>最近一次异常（诊断面板展示）。</summary>
    Exception? LastError { get; }

    /// <summary>最近一次成功通信时间（断线检测用）。</summary>
    DateTime? LastActivityAt { get; }

    /// <summary>收到数据（含 TCP 粘包未处理时的原始分片）。</summary>
    event EventHandler<byte[]>? DataReceived;

    /// <summary>状态变化（连上/断开/重连中）。</summary>
    event EventHandler<ChannelStateChangedEventArgs>? StateChanged;

    /// <summary>通信异常（已内部处理，仅用于日志/告警）。</summary>
    event EventHandler<Exception>? Error;

    Task ConnectAsync(CancellationToken cancellationToken = default);

    Task DisconnectAsync();

    /// <summary>发送字节，返回实际发送长度。</summary>
    Task<int> SendAsync(byte[] data, CancellationToken cancellationToken = default);

    /// <summary>
    /// 请求-响应式通信：发送后等待完整响应（由 <paramref name="isComplete"/> 判定封包完整性）。
    /// Modbus / 自定义协议据此解决 TCP 粘包拆包。
    /// </summary>
    Task<byte[]> RequestAsync(
        byte[] request,
        Func<byte[], bool> isComplete,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);
}

/// <summary>通道状态变化事件参数。</summary>
public sealed class ChannelStateChangedEventArgs : EventArgs
{
    public ChannelStateChangedEventArgs(ChannelState oldState, ChannelState newState, string? message = null)
    {
        OldState = oldState;
        NewState = newState;
        Message = message;
    }

    public ChannelState OldState { get; }

    public ChannelState NewState { get; }

    public string? Message { get; }

    public bool IsConnected => NewState == ChannelState.Connected;
}

/// <summary>通信异常。</summary>
public sealed class ChannelException : Exception
{
    public ChannelException(string message, Exception? innerException = null) : base(message, innerException)
    {
    }
}

/// <summary>
/// 通道工厂：按配置创建 TCP / 串口 / ModbusTCP 通道，便于插件在运行时按需接入设备。
/// </summary>
public interface IChannelFactory
{
    IChannel CreateTcp(ChannelOptions options);

    IChannel CreateSerial(ChannelOptions options);

    ModbusTcpClient CreateModbusTcp(ChannelOptions options);
}
