namespace WhTechGP.Infrastructure.Communication;

/// <summary>
/// Modbus TCP 客户端（基于 <see cref="IChannel"/> 实现）。
/// <para>
/// Modbus 是 WCS/MES 与 PLC、变频器、称重仪表对接的事实标准。
/// 实现要点：MBAP 事务号自增匹配、TCP 粘包由「长度字段」判定封包完整性、
/// 异常响应（功能码 + 0x80）转换为明确异常。
/// </para>
/// </summary>
public sealed class ModbusTcpClient
{
    private const byte ReadHoldingRegisters = 0x03;
    private const byte WriteSingleRegister = 0x06;
    private const byte WriteMultipleRegisters = 0x10;

    private readonly IChannel _channel;
    private readonly object _sync = new();
    private ushort _transactionId;

    public ModbusTcpClient(IChannel channel)
    {
        _channel = channel ?? throw new ArgumentNullException(nameof(channel));
    }

    public IChannel Channel => _channel;

    public bool IsConnected => _channel.IsConnected;

    public Task ConnectAsync(CancellationToken cancellationToken = default) => _channel.ConnectAsync(cancellationToken);

    public Task DisconnectAsync() => _channel.DisconnectAsync();

    /// <summary>读取保持寄存器（4x）。</summary>
    public async Task<ushort[]> ReadHoldingRegistersAsync(
        byte unitId,
        ushort startAddress,
        ushort count,
        CancellationToken cancellationToken = default)
    {
        if (count is 0 or > 125) throw new ArgumentOutOfRangeException(nameof(count), "单次读取寄存器数量需在 1~125 之间。");

        var request = BuildRequest(unitId, ReadHoldingRegisters, pdu =>
        {
            WriteUInt16(pdu, startAddress);
            WriteUInt16(pdu, count);
        });

        var response = await TransactAsync(request, cancellationToken).ConfigureAwait(false);
        Validate(unitId, ReadHoldingRegisters, response);

        var byteCount = response[8];
        var values = new ushort[byteCount / 2];
        for (var i = 0; i < values.Length; i++)
            values[i] = ReadUInt16(response, 9 + i * 2);

        return values;
    }

    /// <summary>写单个保持寄存器。</summary>
    public async Task WriteSingleRegisterAsync(
        byte unitId,
        ushort address,
        ushort value,
        CancellationToken cancellationToken = default)
    {
        var request = BuildRequest(unitId, WriteSingleRegister, pdu =>
        {
            WriteUInt16(pdu, address);
            WriteUInt16(pdu, value);
        });

        var response = await TransactAsync(request, cancellationToken).ConfigureAwait(false);
        Validate(unitId, WriteSingleRegister, response);
    }

    /// <summary>写多个保持寄存器。</summary>
    public async Task WriteMultipleRegistersAsync(
        byte unitId,
        ushort startAddress,
        ushort[] values,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length is 0 or > 123) throw new ArgumentOutOfRangeException(nameof(values), "单次写入寄存器数量需在 1~123 之间。");

        var request = BuildRequest(unitId, WriteMultipleRegisters, pdu =>
        {
            WriteUInt16(pdu, startAddress);
            WriteUInt16(pdu, (ushort)values.Length);
            pdu.Add((byte)(values.Length * 2));
            foreach (var value in values) WriteUInt16(pdu, value);
        });

        var response = await TransactAsync(request, cancellationToken).ConfigureAwait(false);
        Validate(unitId, WriteMultipleRegisters, response);
    }

    /// <summary>
    /// 读取 32 位整数（常见于产量、长度、重量等超过 65535 的值）。
    /// 默认按「高字在前」解析；<paramref name="swapWords"/> 可切换字序以适配不同 PLC。
    /// </summary>
    public async Task<int> ReadInt32Async(byte unitId, ushort address, bool swapWords = false, CancellationToken cancellationToken = default)
    {
        var registers = await ReadHoldingRegistersAsync(unitId, address, 2, cancellationToken).ConfigureAwait(false);

        return swapWords
            ? (registers[0] << 16) | registers[1]
            : (registers[1] << 16) | registers[0];
    }

    private byte[] BuildRequest(byte unitId, byte functionCode, Action<List<byte>> buildPdu)
    {
        var pdu = new List<byte> { functionCode };
        buildPdu(pdu);

        var transactionId = NextTransactionId();
        var request = new List<byte>(6 + 1 + pdu.Count)
        {
            (byte)(transactionId >> 8),
            (byte)(transactionId & 0xFF),
            0x00,
            0x00,
            (byte)(((1 + pdu.Count) >> 8) & 0xFF),
            (byte)((1 + pdu.Count) & 0xFF),
            unitId,
        };

        request.AddRange(pdu);
        return request.ToArray();
    }

    private ushort NextTransactionId()
    {
        lock (_sync)
        {
            unchecked
            {
                _transactionId++;
                if (_transactionId == 0) _transactionId = 1;
            }

            return _transactionId;
        }
    }

    private async Task<byte[]> TransactAsync(byte[] request, CancellationToken cancellationToken)
        => await _channel.RequestAsync(request, IsCompleteResponse, null, cancellationToken).ConfigureAwait(false);

    /// <summary>响应完整性判定：MBAP 长度字段 + 6 字节头。</summary>
    private static bool IsCompleteResponse(byte[] buffer)
    {
        if (buffer.Length < 8) return false;

        var length = (buffer[4] << 8) | buffer[5];
        return buffer.Length >= 6 + length;
    }

    private static void Validate(byte unitId, byte functionCode, byte[] response)
    {
        if (response.Length < 9)
            throw new ChannelException($"Modbus 响应长度不足：{response.Length} 字节。");

        if (response[6] != unitId)
            throw new ChannelException($"Modbus 响应站号不匹配：期望 {unitId}，实际 {response[6]}。");

        if ((response[7] & 0x80) != 0)
            throw new ChannelException($"Modbus 设备返回异常：功能码 0x{response[7] & 0x7F:X2}，异常码 {response[8]}（{DescribeException(response[8])}）。");

        if (response[7] != functionCode)
            throw new ChannelException($"Modbus 响应功能码不匹配：期望 0x{functionCode:X2}，实际 0x{response[7]:X2}。");
    }

    private static string DescribeException(byte code) => code switch
    {
        0x01 => "非法功能",
        0x02 => "非法数据地址",
        0x03 => "非法数据值",
        0x04 => "从站设备故障",
        0x05 => "确认（需等待）",
        0x06 => "从站忙",
        _ => "未知异常",
    };

    private static void WriteUInt16(List<byte> buffer, ushort value)
    {
        buffer.Add((byte)(value >> 8));
        buffer.Add((byte)(value & 0xFF));
    }

    private static ushort ReadUInt16(byte[] buffer, int offset) => (ushort)((buffer[offset] << 8) | buffer[offset + 1]);
}
