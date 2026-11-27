using System.IO.Ports;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Infrastructure.Communication;

/// <summary>TCP 客户端通道（PLC、扫码枪、上位机 TCP 服务端）。</summary>
public sealed class TcpClientChannel : ChannelBase
{
    private TcpClient? _client;

    public TcpClientChannel(ChannelOptions options, ILogger? logger = null) : base(options, logger)
    {
    }

    protected override async Task<Stream> OpenStreamAsync(CancellationToken cancellationToken)
    {
        CloseTransport();

        var client = new TcpClient();
        try
        {
            using var registration = cancellationToken.Register(() =>
            {
                try
                {
                    client.Close();
                }
                catch
                {
                    // 取消时强制关闭
                }
            });

            await client.ConnectAsync(Options.Host, Options.Port, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            throw;
        }

        client.ReceiveTimeout = (int)Options.ReceiveTimeout.TotalMilliseconds;
        client.SendTimeout = (int)Options.ConnectTimeout.TotalMilliseconds;

        _client = client;

        var stream = client.GetStream();
        SetStream(stream);
        return stream;
    }

    protected override void CloseTransport()
    {
        try
        {
            _client?.Close();
        }
        catch
        {
            // 忽略关闭异常
        }
        finally
        {
            _client?.Dispose();
            _client = null;
            SetStream(null);
        }
    }

    protected override string DescribeTarget() => $"{Options.Host}:{Options.Port}";
}

/// <summary>串口通道（老式仪表、条码枪、单片机，WCS 现场仍大量存在）。</summary>
public sealed class SerialPortChannel : ChannelBase
{
    private SerialPort? _port;

    public SerialPortChannel(ChannelOptions options, ILogger? logger = null) : base(options, logger)
    {
    }

    public System.IO.Ports.Parity Parity { get; set; } = System.IO.Ports.Parity.None;

    public System.IO.Ports.StopBits StopBits { get; set; } = System.IO.Ports.StopBits.One;

    protected override Task<Stream> OpenStreamAsync(CancellationToken cancellationToken)
    {
        CloseTransport();

        var port = new SerialPort(Options.PortName, Options.BaudRate, Parity, Options.DataBits, StopBits)
        {
            ReadTimeout = (int)Options.ReceiveTimeout.TotalMilliseconds,
            WriteTimeout = (int)Options.ConnectTimeout.TotalMilliseconds,
        };

        port.Open();
        _port = port;

        var stream = port.BaseStream;
        SetStream(stream);
        return Task.FromResult(stream);
    }

    protected override void CloseTransport()
    {
        try
        {
            if (_port?.IsOpen == true) _port.Close();
        }
        catch
        {
            // 忽略关闭异常
        }
        finally
        {
            _port?.Dispose();
            _port = null;
            SetStream(null);
        }
    }

    protected override string DescribeTarget() => $"{Options.PortName}@{Options.BaudRate}";
}

/// <summary>通道工厂默认实现。</summary>
public sealed class ChannelFactory : IChannelFactory
{
    private readonly ILoggerFactory? _loggerFactory;

    public ChannelFactory(ILoggerFactory? loggerFactory = null) => _loggerFactory = loggerFactory;

    public IChannel CreateTcp(ChannelOptions options)
        => new TcpClientChannel(options, _loggerFactory?.CreateLogger($"Channel.Tcp.{options.Name}"));

    public IChannel CreateSerial(ChannelOptions options)
        => new SerialPortChannel(options, _loggerFactory?.CreateLogger($"Channel.Serial.{options.Name}"));

    public ModbusTcpClient CreateModbusTcp(ChannelOptions options)
        => new ModbusTcpClient(CreateTcp(options));
}
