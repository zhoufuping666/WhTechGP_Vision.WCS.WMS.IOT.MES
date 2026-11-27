using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using VM.Start.Common.Enums;
using VM.Start.Common.Provide;

namespace VM.Start.Communacation
{
    /// <summary>
    /// 虚拟 PLC 寄存器（全局仿真用）。
    /// <para>
    /// 挂在 <see cref="ECommunacation"/> 的寄存器读写入口上：仿真开启时 PLC 的
    /// <c>Connect</c> 只建立一个"逻辑连接"，读写全部走这里的内存表，<b>不下发任何真实地址</b>。
    /// 这样 PLC 通讯 / PLC 读取 / PLC 写入三个模块在没有 PLC 的机器上也能跑通时序与位宽逻辑。
    /// </para>
    /// <para>
    /// 语义按真实 Modbus 对齐，免得"仿真通过、现场不对"：
    /// <list type="bullet">
    /// <item>布尔读回 <c>True</c>/<c>False</c>（与 <c>ReadCoil().Content.ToString()</c> 一致），
    ///       写入只认 <c>"1"</c> 为 true（与真实写入的 <c>data == "1" ? true : false</c> 一致）。</item>
    /// <item>整型按 16/32/64 位截断后返回；浮点按 32/64 位返回。</item>
    /// <item>字符串读取与真实实现一致地返回空串（真实实现里读分支是空的，不假装支持）。</item>
    /// <item>未写过的地址读出默认值（布尔 false、数值 0），不会抛异常。</item>
    /// </list>
    /// </para>
    /// </summary>
    public static class PlcSimulationStore
    {
        private static readonly object _lock = new object();

        /// <summary>Key（通讯名）→ 地址 → 单元。</summary>
        private static readonly Dictionary<string, Dictionary<int, PlcSimCell>> _cells =
            new Dictionary<string, Dictionary<int, PlcSimCell>>(StringComparer.Ordinal);

        /// <summary>累计写入次数（验证器/日志用）。</summary>
        public static int WriteCount { get; private set; }

        /// <summary>累计读取次数（验证器/日志用）。</summary>
        public static int ReadCount { get; private set; }

        /// <summary>已产生过读写的通讯 Key。</summary>
        public static IReadOnlyList<string> Keys
        {
            get
            {
                lock (_lock)
                {
                    return _cells.Keys.ToList();
                }
            }
        }

        /// <summary>清空所有寄存器（开启仿真时调用，保证每次仿真从干净状态开始）。</summary>
        public static void ResetAll()
        {
            lock (_lock)
            {
                _cells.Clear();
                WriteCount = 0;
                ReadCount = 0;
            }
        }

        /// <summary>清空指定通讯的寄存器。</summary>
        public static void Reset(string key)
        {
            if (key == null) return;
            lock (_lock)
            {
                _cells.Remove(key);
            }
        }

        /// <summary>
        /// 直接写一个寄存器（不经模块）。给验证器、将来的"PLC 仿真调试面板"预置初值用。
        /// </summary>
        public static void Set(string key, int address, PLCDataWriteReadTypeEnum type, string value)
        {
            if (key == null) return;
            lock (_lock)
            {
                var cell = GetOrAddCell(key, address);
                ApplyWrite(cell, type, value);
            }
        }

        /// <summary>写寄存器（供 <see cref="ECommunacation.WriteRegister"/> 调用）。</summary>
        public static bool Write(
            string key,
            int address,
            PLCDataWriteReadTypeEnum type,
            string data,
            PLCIntDataLengthEnum intLength,
            PLCDoubleDataLengthEnum doubleLength)
        {
            if (key == null || data == null) return false;

            lock (_lock)
            {
                var cell = GetOrAddCell(key, address);
                // 与真实实现一致：转换失败直接抛（Convert.ToInt32 等），
                // 不在这里吞掉，否则会培养出"仿真能写、现场崩"的错觉。
                ApplyWrite(cell, type, data);
                WriteCount++;
            }

            return true;
        }

        /// <summary>读寄存器（供 <see cref="ECommunacation.ReadRegister"/> 调用）。</summary>
        public static bool Read(
            string key,
            int address,
            PLCDataWriteReadTypeEnum type,
            out string data,
            PLCIntDataLengthEnum intLength,
            PLCDoubleDataLengthEnum doubleLength)
        {
            data = "";
            if (key == null) return false;

            lock (_lock)
            {
                var cell = GetOrAddCell(key, address);

                switch (type)
                {
                    case PLCDataWriteReadTypeEnum.布尔:
                        // 真实实现：ReadCoil(...).Content.ToString() → "True"/"False"
                        data = cell.Bool.ToString();
                        break;

                    case PLCDataWriteReadTypeEnum.整型:
                        // 按当前位宽截断，模拟"同一地址用不同位宽读"的现场写法
                        if (intLength == PLCIntDataLengthEnum._16位)
                            data = ((short)cell.Int64).ToString(CultureInfo.InvariantCulture);
                        else if (intLength == PLCIntDataLengthEnum._32位)
                            data = ((int)cell.Int64).ToString(CultureInfo.InvariantCulture);
                        else
                            data = cell.Int64.ToString(CultureInfo.InvariantCulture);
                        break;

                    case PLCDataWriteReadTypeEnum.浮点:
                        if (doubleLength == PLCDoubleDataLengthEnum._32位)
                            data = ((float)cell.Double).ToString(CultureInfo.InvariantCulture);
                        else
                            data = cell.Double.ToString(CultureInfo.InvariantCulture);
                        break;

                    case PLCDataWriteReadTypeEnum.字符串:
                        // 真实实现的字符串读分支是空的，恒返回 ""；这里保持一致，不制造虚假能力
                        data = "";
                        break;
                }

                ReadCount++;
            }

            return true;
        }

        /// <summary>导出某个通讯 Key 的寄存器快照（日志/验证器用）。</summary>
        public static string Dump(string key)
        {
            if (key == null) return "";

            lock (_lock)
            {
                if (!_cells.TryGetValue(key, out var map) || map.Count == 0)
                    return "";

                var sb = new StringBuilder();
                foreach (var kv in map.OrderBy(o => o.Key))
                {
                    var c = kv.Value;
                    sb.Append($"[{kv.Key}] bool={c.Bool} int={c.Int64} double={c.Double:0.####}");
                    if (!string.IsNullOrEmpty(c.Text)) sb.Append($" str={c.Text}");
                    sb.AppendLine();
                }
                return sb.ToString().TrimEnd();
            }
        }

        #region 内部
        private static PlcSimCell GetOrAddCell(string key, int address)
        {
            if (!_cells.TryGetValue(key, out var map))
            {
                map = new Dictionary<int, PlcSimCell>();
                _cells[key] = map;
                Logger.AddLog(
                    $"[{key}] PLC 仿真：寄存器读写走内存表，不下发真实地址。",
                    eMsgType.Warn);
            }

            if (!map.TryGetValue(address, out var cell))
            {
                cell = new PlcSimCell();
                map[address] = cell;
            }

            return cell;
        }

        private static void ApplyWrite(PlcSimCell cell, PLCDataWriteReadTypeEnum type, string data)
        {
            switch (type)
            {
                case PLCDataWriteReadTypeEnum.布尔:
                    // 与真实写入完全一致：只有 "1" 视为 true
                    cell.Bool = data == "1";
                    break;

                case PLCDataWriteReadTypeEnum.整型:
                    cell.Int64 = Convert.ToInt64(data, CultureInfo.InvariantCulture);
                    break;

                case PLCDataWriteReadTypeEnum.浮点:
                    cell.Double = Convert.ToDouble(data, CultureInfo.InvariantCulture);
                    break;

                case PLCDataWriteReadTypeEnum.字符串:
                    cell.Text = data;
                    break;
            }
        }

        private sealed class PlcSimCell
        {
            public bool Bool;
            public long Int64;
            public double Double;
            public string Text = "";
        }
        #endregion
    }
}
