using System.Data;
using System.Data.Common;
using Dapper;
using WhTechGP.Infrastructure.Data;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 业务子系统（WCS 仓储管控 / WMS 仓储 / MES 生产制造 / IoT 物联网）的建表、迁移与种子数据。
/// <para>
/// 与 <c>DbInitializer</c> 拆成两个文件而不是一个大文件：平台层（用户/角色/菜单/日志/备份）
/// 与业务子系统的表结构变更节奏完全不同，混在一起后每次核对「谁动了 menus 表」都要翻 3700 行。
/// 业务表全部带 <c>wcs_</c> / <c>wms_</c> / <c>mes_</c> / <c>iot_</c> 前缀，与平台表不会撞名，
/// 因此这里独立建表、独立种子，平台层只负责在启动时按顺序调用三个入口。
/// </para>
/// <para>
/// 所有 DDL 依旧只经 <see cref="ISqlDialect"/> 生成，三种库（MySQL / SQL Server / SQLite）行为一致。
/// </para>
/// </summary>
public partial class DbInitializer
{
    // ---------------------------------------------------------------- 子系统入口

    /// <summary>
    /// 建业务子系统表（WCS / WMS / MES / IoT）。
    /// <para>
    /// 由 <c>DbInitializer.CreateTablesAsync</c> 在平台表之后调用：业务表全部带
    /// <c>wcs_</c> / <c>wms_</c> / <c>mes_</c> / <c>iot_</c> 前缀，与平台表不撞名，
    /// 顺序上放在后面只是为了让「平台先可用」这件事在日志里清楚可见。
    /// </para>
    /// </summary>
    private async Task CreateSubsystemTablesAsync(IDbConnection conn)
    {
        await CreateWcsTablesAsync(conn);
        await CreateWmsTablesAsync(conn);
        await CreateMesTablesAsync(conn);
        await CreateIotTablesAsync(conn);
    }

    /// <summary>
    /// 业务子系统的菜单树与演示数据。
    /// <para>
    /// 顺序固定为「先菜单、后演示数据」：演示数据里要反查库位/仓库等主数据，
    /// 菜单先落库能保证在初始化中途失败时，界面上至少有入口可点、错误可查。
    /// 菜单一律连带授给 <paramref name="adminRoleId"/>，避免装好了却看不到入口。
    /// </para>
    /// </summary>
    private async Task SeedSubsystemsAsync(IDbConnection conn, long adminRoleId)
    {
        await SeedWcsMenusAsync(conn, adminRoleId);
        await SeedWcsDemoDataAsync(conn);

        await SeedWmsMenusAsync(conn, adminRoleId);
        await SeedWmsDemoDataAsync(conn);

        await SeedMesMenusAsync(conn, adminRoleId);
        await SeedMesDemoDataAsync(conn);

        await SeedIotMenusAsync(conn, adminRoleId);
        await SeedIotDemoDataAsync(conn);
    }

    /// <summary>
    /// WCS 业务表（仓库/库位/站台/托盘/设备/任务…）。
    /// <para>
    /// 统一带 <c>IsDeleted</c> + 审计四列：WCS 的库位、任务、日志都要求可追溯，
    /// 现场排障时经常需要「这条库位日志是谁在什么时候删掉的」。
    /// </para>
    /// </summary>
    private async Task CreateWcsTablesAsync(IDbConnection conn)
    {
        var q = (Func<string, string>)D.Quote;

        // 所有 WCS 表共用的审计尾部（自增主键之后的统一收尾）
        var audit = $@"
            {q("IsDeleted")} {Bool()} NOT NULL DEFAULT {False()},
            {q("CreatedAt")} {DateTimeType()} NOT NULL,
            {q("CreatedBy")} {Text(64)} NULL,
            {q("UpdatedAt")} {DateTimeType()} NULL,
            {q("UpdatedBy")} {Text(64)} NULL";

        // ---- 仓库设置 ----
        await CreateTableAsync(conn, "wcs_warehouse", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("WarehouseType")} {Text(64)} NULL,
            {q("PutawayStrategy")} {Text(64)} NULL,
            {q("BasePath")} {Text(256)} NULL,
            {q("TestMode")} {Bool()} NOT NULL DEFAULT {False()},
            {audit}");

        await CreateTableAsync(conn, "wcs_floor", $@"
            {D.AutoIncrementColumn("Id")},
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("WarehouseName")} {Text(128)} NULL,
            {q("ZoneCode")} {Text(64)} NULL,
            {q("FloorZ")} INT NOT NULL DEFAULT 0,
            {q("MaxRows")} INT NOT NULL DEFAULT 0,
            {q("MaxColumns")} INT NOT NULL DEFAULT 0,
            {q("FloorArea")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("IsDisabled")} {Bool()} NOT NULL DEFAULT {False()},
            {audit}");

        await CreateTableAsync(conn, "wcs_zone", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("WarehouseName")} {Text(128)} NULL,
            {q("ZoneType")} {Text(64)} NULL,
            {q("AisleAssign")} {Text(64)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_aisle", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("AisleType")} {Text(64)} NULL,
            {q("Width")} INT NOT NULL DEFAULT 0,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("WarehouseName")} {Text(128)} NULL,
            {q("ZoneCode")} {Text(64)} NULL,
            {q("ZoneName")} {Text(128)} NULL,
            {q("DeviceCode")} {Text(64)} NULL,
            {q("StockStatus")} INT NOT NULL DEFAULT 0,
            {q("TaskStatus")} INT NOT NULL DEFAULT 0,
            {audit}");

        await CreateTableAsync(conn, "wcs_location", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NULL,
            {q("UpperCode")} {Text(64)} NULL,
            {q("LowerCode")} {Text(64)} NULL,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("AisleCode")} {Text(64)} NULL,
            {q("AisleName")} {Text(128)} NULL,
            {q("PreLocationCode")} {Text(64)} NULL,
            {q("X")} INT NOT NULL DEFAULT 0,
            {q("Y")} INT NOT NULL DEFAULT 0,
            {q("Z")} INT NOT NULL DEFAULT 0,
            {q("UseFrequency")} {Text(8)} NULL,
            {q("StockStatus")} INT NOT NULL DEFAULT 0,
            {q("TaskStatus")} INT NOT NULL DEFAULT 0,
            {q("IsDisabled")} {Bool()} NOT NULL DEFAULT {False()},
            {q("LocationType")} {Text(32)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_station", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("LowerCode")} {Text(64)} NULL,
            {q("GroupCode")} {Text(64)} NULL,
            {q("Name")} {Text(128)} NULL,
            {q("StationType")} {Text(64)} NULL,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("WarehouseName")} {Text(128)} NULL,
            {q("StockStatus")} INT NOT NULL DEFAULT 0,
            {q("TaskStatus")} INT NOT NULL DEFAULT 0,
            {q("IsDisabled")} {Bool()} NOT NULL DEFAULT {False()},
            {q("PlcIp")} {Text(64)} NULL,
            {q("Address1")} INT NOT NULL DEFAULT 0,
            {q("Address2")} INT NOT NULL DEFAULT 0,
            {q("Address3")} INT NOT NULL DEFAULT 0,
            {q("CanvasX")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("CanvasY")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {audit}");

        // ---- 基础信息 ----
        await CreateTableAsync(conn, "wcs_pallet_type", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("PalletWeight")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("LoadCapacity")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Length")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Width")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Height")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {audit}");

        await CreateTableAsync(conn, "wcs_pallet", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NULL,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("CurrentPosition")} {Text(128)} NULL,
            {q("TypeCode")} {Text(64)} NULL,
            {q("TypeName")} {Text(128)} NULL,
            {q("ParentPalletCode")} {Text(64)} NULL,
            {q("HasGoods")} {Bool()} NOT NULL DEFAULT {False()},
            {q("PalletStatus")} INT NOT NULL DEFAULT 0,
            {q("Weight")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {audit}");

        await CreateTableAsync(conn, "wcs_scanner", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NULL,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("WarehouseName")} {Text(128)} NULL,
            {q("LocationCode")} {Text(128)} NULL,
            {q("ScanValue")} {Text(128)} NULL,
            {q("RequestDestination")} {Text(128)} NULL,
            {q("ExecCommand")} {Text(64)} NULL,
            {q("HandleStatus")} INT NOT NULL DEFAULT 0,
            {q("Executor")} {Text(128)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_call_box", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NULL,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("WarehouseName")} {Text(128)} NULL,
            {q("LocationCode")} {Text(128)} NULL,
            {q("Ip")} {Text(64)} NULL,
            {q("Handler")} {Text(128)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_material_type", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("ParentId")} {BigInt()} NOT NULL DEFAULT 0,
            {q("ParentName")} {Text(128)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_material", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("TypeCode")} {Text(64)} NULL,
            {q("Specification")} {Text(128)} NULL,
            {q("Model")} {Text(128)} NULL,
            {q("PutawayStrategy")} {Text(64)} NULL,
            {q("UseFrequency")} {Text(8)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_strategy", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("MatchAbc")} {Bool()} NOT NULL DEFAULT {False()},
            {q("AisleStrategy")} {Text(64)} NULL,
            {q("XStrategy")} {Text(64)} NULL,
            {q("YStrategy")} {Text(64)} NULL,
            {q("ZStrategy")} {Text(64)} NULL,
            {q("IsBuiltIn")} {Bool()} NOT NULL DEFAULT {False()},
            {audit}");

        await CreateTableAsync(conn, "wcs_alarm_code", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("DeviceType")} {Text(64)} NULL,
            {q("Content")} {Text(512)} NOT NULL,
            {audit}");

        // ---- 任务模板 ----
        await CreateTableAsync(conn, "wcs_task_type", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("WarehouseName")} {Text(128)} NULL,
            {q("Priority")} INT NOT NULL DEFAULT 10,
            {q("IsBuiltIn")} {Bool()} NOT NULL DEFAULT {False()},
            {q("ColorTag")} {Text(32)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_executor_group", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Name")} {Text(128)} NOT NULL,
            {q("Description")} {Text(256)} NULL,
            {q("Icon")} {Text(64)} NULL,
            {q("Sort")} INT NOT NULL DEFAULT 0,
            {audit}");

        await CreateTableAsync(conn, "wcs_executor", $@"
            {D.AutoIncrementColumn("Id")},
            {q("GroupId")} {BigInt()} NOT NULL DEFAULT 0,
            {q("GroupName")} {Text(128)} NULL,
            {q("ClassName")} {Text(256)} NULL,
            {q("MethodName")} {Text(128)} NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("ExecutorType")} {Text(64)} NULL,
            {audit}");

        // ---- 任务监控 ----
        await CreateTableAsync(conn, "wcs_location_log", $@"
            {D.AutoIncrementColumn("Id")},
            {q("LocationId")} {BigInt()} NOT NULL DEFAULT 0,
            {q("LocationCode")} {Text(64)} NULL,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("Content")} {Text(1024)} NOT NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_station_log", $@"
            {D.AutoIncrementColumn("Id")},
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("StationCode")} {Text(64)} NULL,
            {q("Content")} {Text(1024)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_pallet_record", $@"
            {D.AutoIncrementColumn("Id")},
            {q("PalletCode")} {Text(64)} NOT NULL,
            {q("Content")} {Text(512)} NOT NULL,
            {q("Sequence")} INT NOT NULL DEFAULT 0,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("LocationCode")} {Text(64)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_task", $@"
            {D.AutoIncrementColumn("Id")},
            {q("TaskNo")} {Text(64)} NOT NULL,
            {q("WmsTaskNo")} {Text(64)} NULL,
            {q("TaskStatus")} INT NOT NULL DEFAULT 0,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("WarehouseName")} {Text(128)} NULL,
            {q("TaskTypeCode")} {Text(64)} NULL,
            {q("TaskTypeName")} {Text(128)} NULL,
            {q("PalletCode")} {Text(64)} NULL,
            {q("PalletTypeName")} {Text(64)} NULL,
            {q("FromLocation")} {Text(128)} NULL,
            {q("ToLocation")} {Text(128)} NULL,
            {q("VehicleName")} {Text(64)} NULL,
            {q("FinishedAt")} {DateTimeType()} NULL,
            {q("Remark")} {Text(512)} NULL,
            {q("IsHistory")} {Bool()} NOT NULL DEFAULT {False()},
            {audit}");

        await CreateTableAsync(conn, "wcs_device_return", $@"
            {D.AutoIncrementColumn("Id")},
            {q("DeviceTaskCode")} {Text(64)} NULL,
            {q("Status")} {Text(32)} NULL,
            {q("CurrentPosition")} {Text(128)} NULL,
            {q("ReturnType")} {Text(64)} NULL,
            {q("ReturnTime")} {DateTimeType()} NULL,
            {q("PayloadData")} {LongText()} NULL,
            {q("DeviceName")} {Text(64)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_interface_record", $@"
            {D.AutoIncrementColumn("Id")},
            {q("InterfaceName")} {Text(128)} NULL,
            {q("InterfacePath")} {Text(256)} NULL,
            {q("Sender")} {Text(64)} NULL,
            {q("Receiver")} {Text(64)} NULL,
            {q("SendTime")} {DateTimeType()} NULL,
            {q("EndTime")} {DateTimeType()} NULL,
            {q("SendCount")} INT NOT NULL DEFAULT 0,
            {q("SendStatus")} INT NOT NULL DEFAULT 0,
            {q("RequestBody")} {LongText()} NULL,
            {q("ResponseBody")} {LongText()} NULL,
            {q("SendResult")} {Text(256)} NULL,
            {audit}");

        // ---- 四向车 / AGV ----
        await CreateTableAsync(conn, "wcs_car_model", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Brand")} {Text(64)} NULL,
            {q("Model")} {Text(64)} NULL,
            {q("MaxSpeed")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("LoadCapacity")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("MinChargePower")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("IdleChargePower")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {audit}");

        await CreateTableAsync(conn, "wcs_hoist", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("DeviceModel")} {Text(64)} NULL,
            {q("DevicePosition")} {Text(64)} NULL,
            {q("DockPosition")} {Text(64)} NULL,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("WarehouseName")} {Text(128)} NULL,
            {q("CurrentStatus")} {Text(32)} NULL,
            {q("CurrentFloor")} INT NOT NULL DEFAULT 0,
            {q("TargetFloor")} INT NOT NULL DEFAULT 0,
            {q("RunDirection")} {Text(32)} NULL,
            {q("LoadStatus")} {Text(32)} NULL,
            {q("CurrentTaskId")} {Text(64)} NULL,
            {q("TotalRunHours")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {audit}");

        await CreateTableAsync(conn, "wcs_rcs_car_handle", $@"
            {D.AutoIncrementColumn("Id")},
            {q("CarCode")} {Text(64)} NULL,
            {q("HandleValue")} {Text(128)} NULL,
            {q("Status")} {Text(32)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_car", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("CarType")} {Text(64)} NULL,
            {q("IsOnline")} {Bool()} NOT NULL DEFAULT {False()},
            {q("CurrentPosition")} {Text(64)} NULL,
            {q("TargetPosition")} {Text(64)} NULL,
            {q("Battery")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("IsCharging")} {Bool()} NOT NULL DEFAULT {False()},
            {q("LoadStatus")} {Text(32)} NULL,
            {q("TaskStatus")} {Text(32)} NULL,
            {q("IsDisabled")} {Bool()} NOT NULL DEFAULT {False()},
            {audit}");

        await CreateTableAsync(conn, "wcs_charger", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("PositionId")} {Text(64)} NULL,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("CarType")} {Text(64)} NULL,
            {q("CurrentCar")} {Text(64)} NULL,
            {q("IsDisabled")} {Bool()} NOT NULL DEFAULT {False()},
            {audit}");

        // ---- 设备管理 ----
        await CreateTableAsync(conn, "wcs_device", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("DeviceType")} {Text(64)} NULL,
            {q("Protocol")} {Text(64)} NULL,
            {q("S7Type")} {Text(64)} NULL,
            {q("Host")} {Text(64)} NULL,
            {q("Port")} INT NOT NULL DEFAULT 0,
            {q("IsOnline")} {Bool()} NOT NULL DEFAULT {False()},
            {q("RunStatus")} {Text(32)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_device_property", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("Address")} {Text(64)} NULL,
            {q("Direction")} {Text(16)} NULL,
            {q("S7DataType")} {Text(32)} NULL,
            {q("ModbusDataType")} {Text(32)} NULL,
            {q("PlcDataType")} {Text(32)} NULL,
            {q("JavaDataType")} {Text(32)} NULL,
            {q("DeviceCode")} {Text(64)} NULL,
            {q("DeviceName")} {Text(128)} NULL,
            {q("Length")} INT NOT NULL DEFAULT 0,
            {q("ReadValue")} {Text(256)} NULL,
            {q("ReadTime")} {DateTimeType()} NULL,
            {q("WriteValue")} {Text(256)} NULL,
            {q("WriteTime")} {DateTimeType()} NULL,
            {audit}");

        // ---- 系统管理 ----
        await CreateTableAsync(conn, "wcs_department", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ParentId")} {BigInt()} NOT NULL DEFAULT 0,
            {q("Name")} {Text(128)} NOT NULL,
            {q("Ancestors")} {Text(512)} NULL,
            {q("Sort")} INT NOT NULL DEFAULT 0,
            {q("IsEnabled")} {Bool()} NOT NULL DEFAULT {True()},
            {audit}");

        await CreateTableAsync(conn, "wcs_post", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NOT NULL,
            {q("Name")} {Text(128)} NOT NULL,
            {q("Sort")} INT NOT NULL DEFAULT 0,
            {q("IsEnabled")} {Bool()} NOT NULL DEFAULT {True()},
            {audit}");

        await CreateTableAsync(conn, "wcs_dict_type", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Name")} {Text(128)} NOT NULL,
            {q("DictTypeCode")} {Text(128)} NOT NULL,
            {q("IsEnabled")} {Bool()} NOT NULL DEFAULT {True()},
            {q("Remark")} {Text(512)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_dict_data", $@"
            {D.AutoIncrementColumn("Id")},
            {q("DictTypeCode")} {Text(128)} NOT NULL,
            {q("Label")} {Text(128)} NOT NULL,
            {q("Value")} {Text(128)} NOT NULL,
            {q("ListClass")} {Text(32)} NULL,
            {q("Sort")} INT NOT NULL DEFAULT 0,
            {q("IsEnabled")} {Bool()} NOT NULL DEFAULT {True()},
            {audit}");

        await CreateTableAsync(conn, "wcs_param", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Name")} {Text(128)} NOT NULL,
            {q("KeyName")} {Text(128)} NOT NULL,
            {q("KeyValue")} {Text(512)} NULL,
            {q("IsBuiltIn")} {Bool()} NOT NULL DEFAULT {False()},
            {q("Remark")} {Text(512)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_notice", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Title")} {Text(256)} NOT NULL,
            {q("NoticeType")} {Text(32)} NULL,
            {q("Content")} {LongText()} NULL,
            {q("IsEnabled")} {Bool()} NOT NULL DEFAULT {True()},
            {q("OperatorName")} {Text(64)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wcs_login_log", $@"
            {D.AutoIncrementColumn("Id")},
            {q("UserName")} {Text(64)} NULL,
            {q("LoginIp")} {Text(64)} NULL,
            {q("LoginLocation")} {Text(128)} NULL,
            {q("Browser")} {Text(64)} NULL,
            {q("Os")} {Text(64)} NULL,
            {q("LoginStatus")} INT NOT NULL DEFAULT 1,
            {q("Message")} {Text(256)} NULL,
            {q("LoginTime")} {DateTimeType()} NULL,
            {q("IsLocked")} {Bool()} NOT NULL DEFAULT {False()},
            {audit}");

        await CreateTableAsync(conn, "wcs_oper_log", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Module")} {Text(64)} NULL,
            {q("OperType")} {Text(32)} NULL,
            {q("OperatorName")} {Text(64)} NULL,
            {q("OperIp")} {Text(64)} NULL,
            {q("OperStatus")} INT NOT NULL DEFAULT 1,
            {q("RequestBody")} {LongText()} NULL,
            {q("ResponseBody")} {LongText()} NULL,
            {q("OperTime")} {DateTimeType()} NULL,
            {audit}");
    }

    /// <summary>WMS 仓储业务表。</summary>
    private async Task CreateWmsTablesAsync(IDbConnection conn)
    {
        var q = (Func<string, string>)D.Quote;
        var audit = $@"
            {q("IsDeleted")} {Bool()} NOT NULL DEFAULT {False()},
            {q("CreatedAt")} {DateTimeType()} NOT NULL,
            {q("CreatedBy")} {Text(64)} NULL,
            {q("UpdatedAt")} {DateTimeType()} NULL,
            {q("UpdatedBy")} {Text(64)} NULL";

        await CreateTableAsync(conn, "wms_receipt", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ReceiptNo")} {Text(64)} NOT NULL,
            {q("BusinessNo")} {Text(64)} NULL,
            {q("ReceiptStatus")} {Text(32)} NULL,
            {q("ReceiptType")} {Text(32)} NULL,
            {q("Warehouse")} {Text(64)} NULL,
            {q("Vendor")} {Text(128)} NULL,
            {q("ReceiptDate")} {DateTimeType()} NULL,
            {q("Quantity")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("TotalAmount")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wms_shipment", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ShipmentNo")} {Text(64)} NOT NULL,
            {q("BusinessNo")} {Text(64)} NULL,
            {q("ShipmentStatus")} {Text(32)} NULL,
            {q("ShipmentType")} {Text(32)} NULL,
            {q("Warehouse")} {Text(64)} NULL,
            {q("Client")} {Text(128)} NULL,
            {q("ShipmentDate")} {DateTimeType()} NULL,
            {q("Quantity")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("TotalAmount")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wms_movement", $@"
            {D.AutoIncrementColumn("Id")},
            {q("MovementNo")} {Text(64)} NOT NULL,
            {q("MovementStatus")} {Text(32)} NULL,
            {q("SourceWarehouse")} {Text(64)} NULL,
            {q("TargetWarehouse")} {Text(64)} NULL,
            {q("MovementDate")} {DateTimeType()} NULL,
            {q("Quantity")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("TotalAmount")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wms_check", $@"
            {D.AutoIncrementColumn("Id")},
            {q("CheckNo")} {Text(64)} NOT NULL,
            {q("CheckStatus")} {Text(32)} NULL,
            {q("Warehouse")} {Text(64)} NULL,
            {q("CheckDate")} {DateTimeType()} NULL,
            {q("ProfitLossQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("TotalAmount")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("ActualAmount")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wms_inventory", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Warehouse")} {Text(64)} NULL,
            {q("ItemCode")} {Text(64)} NULL,
            {q("ItemName")} {Text(128)} NULL,
            {q("SpecCode")} {Text(64)} NULL,
            {q("SpecName")} {Text(128)} NULL,
            {q("Stock")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {audit}");

        await CreateTableAsync(conn, "wms_inventory_history", $@"
            {D.AutoIncrementColumn("Id")},
            {q("DocNo")} {Text(64)} NULL,
            {q("DocType")} {Text(32)} NULL,
            {q("ItemCode")} {Text(64)} NULL,
            {q("ItemName")} {Text(128)} NULL,
            {q("SpecCode")} {Text(64)} NULL,
            {q("SpecName")} {Text(128)} NULL,
            {q("Warehouse")} {Text(64)} NULL,
            {q("BeforeValue")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("AfterValue")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Quantity")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("OperTime")} {DateTimeType()} NOT NULL,
            {audit}");

        await CreateTableAsync(conn, "wms_warehouse", $@"
            {D.AutoIncrementColumn("Id")},
            {q("WarehouseName")} {Text(128)} NOT NULL,
            {q("WarehouseCode")} {Text(64)} NOT NULL,
            {q("Remark")} {Text(256)} NULL,
            {q("Sort")} INT NOT NULL DEFAULT 0,
            {audit}");

        await CreateTableAsync(conn, "wms_item", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ItemCode")} {Text(64)} NULL,
            {q("ItemName")} {Text(128)} NULL,
            {q("ItemBrand")} {Text(64)} NULL,
            {q("Amount")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Weight")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Dimension")} {Text(64)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wms_merchant", $@"
            {D.AutoIncrementColumn("Id")},
            {q("MerchantCode")} {Text(64)} NULL,
            {q("MerchantName")} {Text(128)} NULL,
            {q("MerchantType")} {Text(32)} NULL,
            {q("Level")} {Text(16)} NULL,
            {q("Contact")} {Text(64)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wms_item_category", $@"
            {D.AutoIncrementColumn("Id")},
            {q("CategoryCode")} {Text(64)} NULL,
            {q("CategoryName")} {Text(128)} NULL,
            {q("ParentId")} BIGINT NOT NULL DEFAULT 0,
            {q("Sort")} INT NOT NULL DEFAULT 0,
            {q("CategoryStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "wms_item_brand", $@"
            {D.AutoIncrementColumn("Id")},
            {q("BrandCode")} {Text(64)} NULL,
            {q("BrandName")} {Text(128)} NULL,
            {audit}");
    }

    /// <summary>MES 生产制造业务表。</summary>
    private async Task CreateMesTablesAsync(IDbConnection conn)
    {
        var q = (Func<string, string>)D.Quote;
        var audit = $@"
            {q("IsDeleted")} {Bool()} NOT NULL DEFAULT {False()},
            {q("CreatedAt")} {DateTimeType()} NOT NULL,
            {q("CreatedBy")} {Text(64)} NULL,
            {q("UpdatedAt")} {DateTimeType()} NULL,
            {q("UpdatedBy")} {Text(64)} NULL";

        // 基础数据
        await CreateTableAsync(conn, "mes_item", $@"
            {D.AutoIncrementColumn("Id")},
            {q("MaterialCode")} {Text(64)} NULL,
            {q("MaterialName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("Unit")} {Text(32)} NULL,
            {q("MaterialCategory")} {Text(64)} NULL,
            {q("MaterialType")} {Text(32)} NULL,
            {q("SafetyStock")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_item_type", $@"
            {D.AutoIncrementColumn("Id")},
            {q("CategoryCode")} {Text(64)} NULL,
            {q("CategoryName")} {Text(128)} NULL,
            {q("ParentId")} BIGINT NOT NULL DEFAULT 0,
            {q("MaterialType")} {Text(32)} NULL,
            {q("Sort")} INT NOT NULL DEFAULT 0,
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_unit_measure", $@"
            {D.AutoIncrementColumn("Id")},
            {q("UnitCode")} {Text(64)} NULL,
            {q("UnitName")} {Text(64)} NULL,
            {q("IsMainUnit")} {Bool()} NOT NULL DEFAULT {False()},
            {q("ConvertRate")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Status")} {Text(16)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_client", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ClientCode")} {Text(64)} NULL,
            {q("ClientName")} {Text(128)} NULL,
            {q("ClientShortName")} {Text(64)} NULL,
            {q("EnglishName")} {Text(128)} NULL,
            {q("ClientType")} {Text(32)} NULL,
            {q("ClientPhone")} {Text(64)} NULL,
            {q("Contact1")} {Text(64)} NULL,
            {q("Contact1Phone")} {Text(64)} NULL,
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_vendor", $@"
            {D.AutoIncrementColumn("Id")},
            {q("VendorCode")} {Text(64)} NULL,
            {q("VendorName")} {Text(128)} NULL,
            {q("VendorShortName")} {Text(64)} NULL,
            {q("EnglishName")} {Text(128)} NULL,
            {q("VendorLevel")} {Text(16)} NULL,
            {q("VendorScore")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("VendorPhone")} {Text(64)} NULL,
            {q("Status")} {Text(16)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_workstation", $@"
            {D.AutoIncrementColumn("Id")},
            {q("WorkstationCode")} {Text(64)} NULL,
            {q("WorkstationName")} {Text(128)} NULL,
            {q("WorkstationLocation")} {Text(128)} NULL,
            {q("Workshop")} {Text(64)} NULL,
            {q("Process")} {Text(64)} NULL,
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_auto_code", $@"
            {D.AutoIncrementColumn("Id")},
            {q("RuleCode")} {Text(64)} NULL,
            {q("RuleName")} {Text(128)} NULL,
            {q("RuleDesc")} {Text(256)} NULL,
            {q("MaxLength")} INT NOT NULL DEFAULT 0,
            {q("IsPadding")} {Bool()} NOT NULL DEFAULT {False()},
            {q("Status")} {Text(16)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_workshop", $@"
            {D.AutoIncrementColumn("Id")},
            {q("WorkshopCode")} {Text(64)} NULL,
            {q("WorkshopName")} {Text(128)} NULL,
            {q("AreaSize")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Manager")} {Text(64)} NULL,
            {q("Status")} {Text(16)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        // 仓库管理
        await CreateTableAsync(conn, "mes_wm_warehouse", $@"
            {D.AutoIncrementColumn("Id")},
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("WarehouseName")} {Text(128)} NULL,
            {q("WarehouseAddress")} {Text(256)} NULL,
            {q("AreaSize")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Manager")} {Text(64)} NULL,
            {q("Frozen")} {Bool()} NOT NULL DEFAULT {False()},
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_location", $@"
            {D.AutoIncrementColumn("Id")},
            {q("AreaCode")} {Text(64)} NULL,
            {q("AreaName")} {Text(128)} NULL,
            {q("WarehouseCode")} {Text(64)} NULL,
            {q("AreaSize")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Frozen")} {Bool()} NOT NULL DEFAULT {False()},
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_area", $@"
            {D.AutoIncrementColumn("Id")},
            {q("LocationCode")} {Text(64)} NULL,
            {q("LocationName")} {Text(128)} NULL,
            {q("AreaCode")} {Text(64)} NULL,
            {q("AreaSize")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("MaxLoad")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("PosX")} INT NOT NULL DEFAULT 0,
            {q("PosY")} INT NOT NULL DEFAULT 0,
            {q("PosZ")} INT NOT NULL DEFAULT 0,
            {q("Status")} {Text(16)} NULL,
            {q("Frozen")} {Bool()} NOT NULL DEFAULT {False()},
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_material_stock", $@"
            {D.AutoIncrementColumn("Id")},
            {q("MaterialCode")} {Text(64)} NULL,
            {q("MaterialName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("StockQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Unit")} {Text(32)} NULL,
            {q("BatchNo")} {Text(64)} NULL,
            {q("Warehouse")} {Text(64)} NULL,
            {q("Area")} {Text(64)} NULL,
            {q("Location")} {Text(64)} NULL,
            {q("StockInDate")} {DateTimeType()} NULL,
            {q("Frozen")} {Bool()} NOT NULL DEFAULT {False()},
            {audit}");

        await CreateTableAsync(conn, "mes_wm_item_receipt", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ReceiptNo")} {Text(64)} NULL,
            {q("ReceiptName")} {Text(128)} NULL,
            {q("PurchaseOrderNo")} {Text(64)} NULL,
            {q("VendorName")} {Text(128)} NULL,
            {q("ReceiptDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_arrival_notice", $@"
            {D.AutoIncrementColumn("Id")},
            {q("NoticeNo")} {Text(64)} NULL,
            {q("NoticeName")} {Text(128)} NULL,
            {q("PurchaseOrderNo")} {Text(64)} NULL,
            {q("VendorName")} {Text(128)} NULL,
            {q("Contact")} {Text(64)} NULL,
            {q("ContactPhone")} {Text(64)} NULL,
            {q("ArrivalDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_return_vendor", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ReturnNo")} {Text(64)} NULL,
            {q("ReturnName")} {Text(128)} NULL,
            {q("PurchaseOrderNo")} {Text(64)} NULL,
            {q("VendorCode")} {Text(64)} NULL,
            {q("VendorName")} {Text(128)} NULL,
            {q("ReturnDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_product_issue", $@"
            {D.AutoIncrementColumn("Id")},
            {q("IssueNo")} {Text(64)} NULL,
            {q("IssueName")} {Text(128)} NULL,
            {q("WorkOrderNo")} {Text(64)} NULL,
            {q("Workstation")} {Text(64)} NULL,
            {q("ClientCode")} {Text(64)} NULL,
            {q("ClientName")} {Text(128)} NULL,
            {q("RequiredTime")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_return_issue", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ReturnIssueNo")} {Text(64)} NULL,
            {q("ReturnIssueName")} {Text(128)} NULL,
            {q("ReturnIssueType")} {Text(32)} NULL,
            {q("WorkOrderNo")} {Text(64)} NULL,
            {q("Workstation")} {Text(64)} NULL,
            {q("ReturnIssueDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_product_receipt", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ReceiptNo")} {Text(64)} NULL,
            {q("ReceiptName")} {Text(128)} NULL,
            {q("WorkOrderNo")} {Text(64)} NULL,
            {q("ProductMaterialCode")} {Text(64)} NULL,
            {q("ProductMaterialName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("MeasureUnit")} {Text(32)} NULL,
            {q("ReceiptDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_sales_notice", $@"
            {D.AutoIncrementColumn("Id")},
            {q("NoticeNo")} {Text(64)} NULL,
            {q("NoticeName")} {Text(128)} NULL,
            {q("SalesOrderNo")} {Text(64)} NULL,
            {q("ClientName")} {Text(128)} NULL,
            {q("ShipDate")} {DateTimeType()} NULL,
            {q("Receiver")} {Text(64)} NULL,
            {q("ContactPhone")} {Text(64)} NULL,
            {q("ReceiverAddress")} {Text(256)} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_product_sales", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ShipmentNo")} {Text(64)} NULL,
            {q("ShipmentName")} {Text(128)} NULL,
            {q("SalesNoticeNo")} {Text(64)} NULL,
            {q("SalesOrderNo")} {Text(64)} NULL,
            {q("ClientCode")} {Text(64)} NULL,
            {q("ClientName")} {Text(128)} NULL,
            {q("Receiver")} {Text(64)} NULL,
            {q("ContactPhone")} {Text(64)} NULL,
            {q("ReceiverAddress")} {Text(256)} NULL,
            {q("Carrier")} {Text(64)} NULL,
            {q("TransportNo")} {Text(64)} NULL,
            {q("ShipmentDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_return_sales", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ReturnNo")} {Text(64)} NULL,
            {q("ReturnName")} {Text(128)} NULL,
            {q("SalesOrderNo")} {Text(64)} NULL,
            {q("ClientCode")} {Text(64)} NULL,
            {q("ClientName")} {Text(128)} NULL,
            {q("ReturnReason")} {Text(256)} NULL,
            {q("ReturnDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_transfer", $@"
            {D.AutoIncrementColumn("Id")},
            {q("TransferNo")} {Text(64)} NULL,
            {q("TransferName")} {Text(128)} NULL,
            {q("TransferType")} {Text(32)} NULL,
            {q("IsDelivery")} {Bool()} NOT NULL DEFAULT {False()},
            {q("TransferDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_packages", $@"
            {D.AutoIncrementColumn("Id")},
            {q("PackageNo")} {Text(64)} NULL,
            {q("PackageDate")} {DateTimeType()} NULL,
            {q("SalesOrderNo")} {Text(64)} NULL,
            {q("InvoiceNo")} {Text(64)} NULL,
            {q("ClientCode")} {Text(64)} NULL,
            {q("ClientName")} {Text(128)} NULL,
            {q("BoxLength")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("BoxWidth")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("BoxHeight")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("DimensionUnit")} {Text(16)} NULL,
            {q("NetWeight")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("GrossWeight")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("WeightUnit")} {Text(16)} NULL,
            {q("Inspector")} {Text(64)} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_barcode", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Barcode")} {Text(128)} NULL,
            {q("BarcodeFormat")} {Text(32)} NULL,
            {q("BusinessType")} {Text(32)} NULL,
            {q("BarcodeContent")} {Text(256)} NULL,
            {q("BusinessCode")} {Text(64)} NULL,
            {q("BusinessName")} {Text(128)} NULL,
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_sn", $@"
            {D.AutoIncrementColumn("Id")},
            {q("MaterialCode")} {Text(64)} NULL,
            {q("MaterialName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("Unit")} {Text(32)} NULL,
            {q("BatchNo")} {Text(64)} NULL,
            {q("SnCount")} INT NOT NULL DEFAULT 0,
            {q("GenerateTime")} {DateTimeType()} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_outsource_issue", $@"
            {D.AutoIncrementColumn("Id")},
            {q("DeliverNo")} {Text(64)} NULL,
            {q("DeliverName")} {Text(128)} NULL,
            {q("WorkOrderNo")} {Text(64)} NULL,
            {q("VendorName")} {Text(128)} NULL,
            {q("DeliverDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_outsource_receipt", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ReceiptNo")} {Text(64)} NULL,
            {q("ReceiptName")} {Text(128)} NULL,
            {q("OutsourceOrderNo")} {Text(64)} NULL,
            {q("VendorName")} {Text(128)} NULL,
            {q("ReceiptDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_misc_receipt", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ReceiptNo")} {Text(64)} NULL,
            {q("ReceiptName")} {Text(128)} NULL,
            {q("MiscType")} {Text(32)} NULL,
            {q("SourceDocType")} {Text(32)} NULL,
            {q("SourceDocNo")} {Text(64)} NULL,
            {q("ReceiptDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_misc_issue", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ShipmentNo")} {Text(64)} NULL,
            {q("ShipmentName")} {Text(128)} NULL,
            {q("BusinessType")} {Text(32)} NULL,
            {q("SourceDocType")} {Text(32)} NULL,
            {q("SourceDocNo")} {Text(64)} NULL,
            {q("ShipmentDate")} {DateTimeType()} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_stock_taking_plan", $@"
            {D.AutoIncrementColumn("Id")},
            {q("PlanCode")} {Text(64)} NULL,
            {q("PlanName")} {Text(128)} NULL,
            {q("StockTakingType")} {Text(32)} NULL,
            {q("StartTime")} {DateTimeType()} NULL,
            {q("EndTime")} {DateTimeType()} NULL,
            {q("IsBlind")} {Bool()} NOT NULL DEFAULT {False()},
            {q("FreezeStock")} {Bool()} NOT NULL DEFAULT {False()},
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_stock_taking_task", $@"
            {D.AutoIncrementColumn("Id")},
            {q("TaskCode")} {Text(64)} NULL,
            {q("TaskName")} {Text(128)} NULL,
            {q("StockTakingType")} {Text(32)} NULL,
            {q("StockTakingPlan")} {Text(64)} NULL,
            {q("StockTakingDate")} {DateTimeType()} NULL,
            {q("StockTakingBy")} {Text(64)} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_wm_barcode_config", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NULL,
            {q("BarcodeFormat")} {Text(32)} NULL,
            {q("BusinessType")} {Text(32)} NULL,
            {q("ContentFormat")} {Text(256)} NULL,
            {q("ContentSample")} {Text(256)} NULL,
            {q("DefaultPrintTemplate")} {Text(64)} NULL,
            {q("AutoGenerate")} {Bool()} NOT NULL DEFAULT {False()},
            {q("Status")} {Text(16)} NULL,
            {audit}");

        // 设备管理
        await CreateTableAsync(conn, "mes_dv_machinery", $@"
            {D.AutoIncrementColumn("Id")},
            {q("DeviceCode")} {Text(64)} NULL,
            {q("DeviceName")} {Text(128)} NULL,
            {q("Brand")} {Text(64)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("DeviceType")} {Text(32)} NULL,
            {q("Workshop")} {Text(64)} NULL,
            {q("DeviceStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_dv_machinery_type", $@"
            {D.AutoIncrementColumn("Id")},
            {q("DeviceTypeCode")} {Text(64)} NULL,
            {q("DeviceTypeName")} {Text(128)} NULL,
            {q("ParentId")} BIGINT NOT NULL DEFAULT 0,
            {q("Status")} {Text(16)} NULL,
            {q("Sort")} INT NOT NULL DEFAULT 0,
            {audit}");

        await CreateTableAsync(conn, "mes_dv_subject", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ProjectCode")} {Text(64)} NULL,
            {q("ProjectName")} {Text(128)} NULL,
            {q("ProjectType")} {Text(32)} NULL,
            {q("ProjectContent")} {Text(256)} NULL,
            {q("Standard")} {Text(256)} NULL,
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_dv_checkplan", $@"
            {D.AutoIncrementColumn("Id")},
            {q("PlanCode")} {Text(64)} NULL,
            {q("PlanName")} {Text(128)} NULL,
            {q("PlanType")} {Text(32)} NULL,
            {q("CycleCount")} INT NOT NULL DEFAULT 0,
            {q("CycleType")} {Text(16)} NULL,
            {q("StartDate")} {DateTimeType()} NULL,
            {q("EndDate")} {DateTimeType()} NULL,
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_dv_check_record", $@"
            {D.AutoIncrementColumn("Id")},
            {q("DeviceCode")} {Text(64)} NULL,
            {q("DeviceName")} {Text(128)} NULL,
            {q("Brand")} {Text(64)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("PlanCode")} {Text(64)} NULL,
            {q("PlanName")} {Text(128)} NULL,
            {q("CheckTime")} {DateTimeType()} NULL,
            {q("CheckBy")} {Text(64)} NULL,
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_dv_mainten_record", $@"
            {D.AutoIncrementColumn("Id")},
            {q("DeviceCode")} {Text(64)} NULL,
            {q("DeviceName")} {Text(128)} NULL,
            {q("Brand")} {Text(64)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("PlanName")} {Text(128)} NULL,
            {q("MaintainTime")} {DateTimeType()} NULL,
            {q("MaintainBy")} {Text(64)} NULL,
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_dv_repair", $@"
            {D.AutoIncrementColumn("Id")},
            {q("RepairNo")} {Text(64)} NULL,
            {q("RepairName")} {Text(128)} NULL,
            {q("DeviceCode")} {Text(64)} NULL,
            {q("DeviceName")} {Text(128)} NULL,
            {q("RepairReportDate")} {DateTimeType()} NULL,
            {q("RepairDoneDate")} {DateTimeType()} NULL,
            {q("AcceptDate")} {DateTimeType()} NULL,
            {q("RepairResult")} {Text(32)} NULL,
            {q("RepairBy")} {Text(64)} NULL,
            {q("AcceptBy")} {Text(64)} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        // 工具管理
        await CreateTableAsync(conn, "mes_tm_tool", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ToolCode")} {Text(64)} NULL,
            {q("ToolName")} {Text(128)} NULL,
            {q("Brand")} {Text(64)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("ToolType")} {Text(32)} NULL,
            {q("StockQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("AvailableQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("MaintainType")} {Text(32)} NULL,
            {q("NextMaintain")} {DateTimeType()} NULL,
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_tm_tool_type", $@"
            {D.AutoIncrementColumn("Id")},
            {q("TypeCode")} {Text(64)} NULL,
            {q("TypeName")} {Text(128)} NULL,
            {q("IsCodeManaged")} {Bool()} NOT NULL DEFAULT {False()},
            {q("MaintainType")} {Text(32)} NULL,
            {q("MaintainCycle")} {Text(32)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        // 生产管理
        await CreateTableAsync(conn, "mes_pro_work_order", $@"
            {D.AutoIncrementColumn("Id")},
            {q("WorkOrderCode")} {Text(64)} NULL,
            {q("WorkOrderName")} {Text(128)} NULL,
            {q("WorkOrderType")} {Text(32)} NULL,
            {q("WorkOrderSource")} {Text(32)} NULL,
            {q("SourceDocNo")} {Text(64)} NULL,
            {q("ProductCode")} {Text(64)} NULL,
            {q("ProductName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("Unit")} {Text(32)} NULL,
            {q("WorkOrderQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("ProducedQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("ClientCode")} {Text(64)} NULL,
            {q("ClientName")} {Text(128)} NULL,
            {q("RequiredDate")} {DateTimeType()} NULL,
            {q("WorkOrderStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_pro_process", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ProcessCode")} {Text(64)} NULL,
            {q("ProcessName")} {Text(128)} NULL,
            {q("Status")} {Text(16)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_pro_route", $@"
            {D.AutoIncrementColumn("Id")},
            {q("RouteCode")} {Text(64)} NULL,
            {q("RouteName")} {Text(128)} NULL,
            {q("RouteDesc")} {Text(256)} NULL,
            {q("Status")} {Text(16)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_pro_task", $@"
            {D.AutoIncrementColumn("Id")},
            {q("WorkOrderCode")} {Text(64)} NULL,
            {q("WorkOrderName")} {Text(128)} NULL,
            {q("WorkOrderSource")} {Text(32)} NULL,
            {q("SourceDocNo")} {Text(64)} NULL,
            {q("ProductCode")} {Text(64)} NULL,
            {q("ProductName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("Unit")} {Text(32)} NULL,
            {q("WorkOrderQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("AdjustedQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("ProducedQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("ClientCode")} {Text(64)} NULL,
            {q("ClientName")} {Text(128)} NULL,
            {q("RequiredDate")} {DateTimeType()} NULL,
            {q("ScheduleStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_pro_feedback", $@"
            {D.AutoIncrementColumn("Id")},
            {q("FeedbackNo")} {Text(64)} NULL,
            {q("FeedbackType")} {Text(32)} NULL,
            {q("Workstation")} {Text(64)} NULL,
            {q("Process")} {Text(64)} NULL,
            {q("WorkOrderCode")} {Text(64)} NULL,
            {q("ProductMaterialCode")} {Text(64)} NULL,
            {q("ProductMaterialName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("Unit")} {Text(32)} NULL,
            {q("FeedbackQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("FeedbackBy")} {Text(64)} NULL,
            {q("FeedbackTime")} {DateTimeType()} NULL,
            {q("AuditBy")} {Text(64)} NULL,
            {q("Status")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_pro_card", $@"
            {D.AutoIncrementColumn("Id")},
            {q("CardCode")} {Text(64)} NULL,
            {q("WorkOrderNo")} {Text(64)} NULL,
            {q("WorkOrderName")} {Text(128)} NULL,
            {q("BatchNo")} {Text(64)} NULL,
            {q("ProductMaterialCode")} {Text(64)} NULL,
            {q("ProductMaterialName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("Unit")} {Text(32)} NULL,
            {q("CardQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_pro_andon", $@"
            {D.AutoIncrementColumn("Id")},
            {q("WorkstationCode")} {Text(64)} NULL,
            {q("WorkstationName")} {Text(128)} NULL,
            {q("WorkOrderCode")} {Text(64)} NULL,
            {q("ProcessName")} {Text(128)} NULL,
            {q("Initiator")} {Text(64)} NULL,
            {q("InitiateTime")} {DateTimeType()} NULL,
            {q("CallReason")} {Text(256)} NULL,
            {q("Level")} {Text(16)} NULL,
            {q("HandleTime")} {DateTimeType()} NULL,
            {q("Handler")} {Text(64)} NULL,
            {q("HandleStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_pro_workrecord", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Code")} {Text(64)} NULL,
            {q("User")} {Text(64)} NULL,
            {q("WorkstationCode")} {Text(64)} NULL,
            {q("WorkstationName")} {Text(128)} NULL,
            {q("OperType")} {Text(32)} NULL,
            {audit}");

        // 质量管理
        await CreateTableAsync(conn, "mes_qc_defect", $@"
            {D.AutoIncrementColumn("Id")},
            {q("DefectCode")} {Text(64)} NULL,
            {q("DefectDesc")} {Text(256)} NULL,
            {q("IndicatorType")} {Text(32)} NULL,
            {q("DefectLevel")} {Text(16)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_qc_indicator", $@"
            {D.AutoIncrementColumn("Id")},
            {q("IndicatorCode")} {Text(64)} NULL,
            {q("IndicatorName")} {Text(128)} NULL,
            {q("IndicatorType")} {Text(32)} NULL,
            {q("CheckTool")} {Text(64)} NULL,
            {q("ResultValueType")} {Text(32)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_qc_template", $@"
            {D.AutoIncrementColumn("Id")},
            {q("PlanCode")} {Text(64)} NULL,
            {q("PlanName")} {Text(128)} NULL,
            {q("CheckCategory")} {Text(32)} NULL,
            {q("Status")} {Text(16)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_qc_pending_inspect", $@"
            {D.AutoIncrementColumn("Id")},
            {q("SourceDocType")} {Text(32)} NULL,
            {q("SourceDocNo")} {Text(64)} NULL,
            {q("InspectType")} {Text(32)} NULL,
            {q("MaterialCode")} {Text(64)} NULL,
            {q("MaterialName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("PendingQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("Unit")} {Text(32)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_qc_iqc", $@"
            {D.AutoIncrementColumn("Id")},
            {q("IqcNo")} {Text(64)} NULL,
            {q("IqcName")} {Text(128)} NULL,
            {q("VendorShortName")} {Text(64)} NULL,
            {q("VendorBatchNo")} {Text(64)} NULL,
            {q("ProductMaterialCode")} {Text(64)} NULL,
            {q("ProductMaterialName")} {Text(128)} NULL,
            {q("ReceiveQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("CheckQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("UnqualifiedQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("CheckResult")} {Text(32)} NULL,
            {q("IncomingDate")} {DateTimeType()} NULL,
            {q("CheckDate")} {DateTimeType()} NULL,
            {q("CheckBy")} {Text(64)} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_qc_ipqc", $@"
            {D.AutoIncrementColumn("Id")},
            {q("InspectNo")} {Text(64)} NULL,
            {q("InspectName")} {Text(128)} NULL,
            {q("InspectType")} {Text(32)} NULL,
            {q("WorkOrderNo")} {Text(64)} NULL,
            {q("ProductMaterialCode")} {Text(64)} NULL,
            {q("ProductMaterialName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("Unit")} {Text(32)} NULL,
            {q("CheckQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("CheckResult")} {Text(32)} NULL,
            {q("CheckDate")} {DateTimeType()} NULL,
            {q("CheckBy")} {Text(64)} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_qc_rqc", $@"
            {D.AutoIncrementColumn("Id")},
            {q("InspectNo")} {Text(64)} NULL,
            {q("InspectName")} {Text(128)} NULL,
            {q("SourceDocType")} {Text(32)} NULL,
            {q("SourceDocCode")} {Text(64)} NULL,
            {q("ProductMaterialCode")} {Text(64)} NULL,
            {q("ProductMaterialName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("Unit")} {Text(32)} NULL,
            {q("BatchNo")} {Text(64)} NULL,
            {q("CheckResult")} {Text(32)} NULL,
            {q("CheckDate")} {DateTimeType()} NULL,
            {q("CheckBy")} {Text(64)} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_qc_oqc", $@"
            {D.AutoIncrementColumn("Id")},
            {q("InspectNo")} {Text(64)} NULL,
            {q("InspectName")} {Text(128)} NULL,
            {q("ClientName")} {Text(128)} NULL,
            {q("BatchNo")} {Text(64)} NULL,
            {q("ProductMaterialCode")} {Text(64)} NULL,
            {q("ProductMaterialName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("Unit")} {Text(32)} NULL,
            {q("ShipQuantity")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("CheckQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("UnqualifiedQty")} DECIMAL(18,2) NOT NULL DEFAULT 0,
            {q("CheckResult")} {Text(32)} NULL,
            {q("OutputDate")} {DateTimeType()} NULL,
            {q("CheckDate")} {DateTimeType()} NULL,
            {q("CheckBy")} {Text(64)} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_qc_batch_trace", $@"
            {D.AutoIncrementColumn("Id")},
            {q("BatchNo")} {Text(64)} NULL,
            {q("ProductMaterialCode")} {Text(64)} NULL,
            {q("ProductMaterialName")} {Text(128)} NULL,
            {q("SpecModel")} {Text(128)} NULL,
            {q("Unit")} {Text(32)} NULL,
            {q("VendorCode")} {Text(64)} NULL,
            {q("VendorName")} {Text(128)} NULL,
            {q("ClientCode")} {Text(64)} NULL,
            {q("ClientName")} {Text(128)} NULL,
            {q("SalesOrderNo")} {Text(64)} NULL,
            {q("PurchaseOrderNo")} {Text(64)} NULL,
            {audit}");

        // 排班管理
        await CreateTableAsync(conn, "mes_cal_team", $@"
            {D.AutoIncrementColumn("Id")},
            {q("TeamCode")} {Text(64)} NULL,
            {q("TeamName")} {Text(128)} NULL,
            {q("TeamType")} {Text(32)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_cal_plan", $@"
            {D.AutoIncrementColumn("Id")},
            {q("PlanCode")} {Text(64)} NULL,
            {q("PlanName")} {Text(128)} NULL,
            {q("TeamType")} {Text(32)} NULL,
            {q("StartDate")} {DateTimeType()} NULL,
            {q("EndDate")} {DateTimeType()} NULL,
            {q("ShiftMode")} {Text(32)} NULL,
            {q("RotationMode")} {Text(32)} NULL,
            {q("DocStatus")} {Text(16)} NULL,
            {audit}");

        await CreateTableAsync(conn, "mes_cal_holiday", $@"
            {D.AutoIncrementColumn("Id")},
            {q("HolidayDate")} {DateTimeType()} NULL,
            {q("HolidayName")} {Text(128)} NULL,
            {q("Remark")} {Text(256)} NULL,
            {audit}");
    }

    /// <summary>IoT 物联网业务表。</summary>
    private async Task CreateIotTablesAsync(IDbConnection conn)
    {
        var q = (Func<string, string>)D.Quote;
        var audit = $@"
            {q("IsDeleted")} {Bool()} NOT NULL DEFAULT {False()},
            {q("CreatedAt")} {DateTimeType()} NOT NULL,
            {q("CreatedBy")} {Text(64)} NULL,
            {q("UpdatedAt")} {DateTimeType()} NULL,
            {q("UpdatedBy")} {Text(64)} NULL";

        await CreateTableAsync(conn, "iot_product_category", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Name")} {Text(128)} NULL,
            {q("ParentId")} BIGINT NOT NULL DEFAULT 0,
            {q("Sort")} INT NOT NULL DEFAULT 0,
            {q("Status")} {Text(16)} NULL,
            {q("Description")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "iot_product", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ProductName")} {Text(128)} NULL,
            {q("ProductKey")} {Text(64)} NULL,
            {q("CategoryCode")} {Text(64)} NULL,
            {q("Description")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "iot_thing_model", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ProductKey")} {Text(64)} NULL,
            {q("FunctionType")} {Text(32)} NULL,
            {q("FunctionName")} {Text(128)} NULL,
            {q("Identifier")} {Text(64)} NULL,
            {q("DataType")} {Text(32)} NULL,
            {q("DataDefinition")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "iot_device_group", $@"
            {D.AutoIncrementColumn("Id")},
            {q("GroupId")} {Text(64)} NULL,
            {q("GroupName")} {Text(128)} NULL,
            {q("GroupStatus")} {Text(16)} NULL,
            {q("GroupDesc")} {Text(256)} NULL,
            {q("DeviceCount")} INT NOT NULL DEFAULT 0,
            {audit}");

        await CreateTableAsync(conn, "iot_device", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ProductKey")} {Text(64)} NULL,
            {q("DeviceName")} {Text(128)} NULL,
            {q("RemarkName")} {Text(128)} NULL,
            {q("DeviceType")} {Text(32)} NULL,
            {q("DeviceStatus")} {Text(16)} NULL,
            {q("DeviceGroup")} {Text(64)} NULL,
            {audit}");

        await CreateTableAsync(conn, "iot_plugin_config", $@"
            {D.AutoIncrementColumn("Id")},
            {q("PluginName")} {Text(128)} NULL,
            {q("Status")} {Text(16)} NULL,
            {q("Description")} {Text(256)} NULL,
            {audit}");

        await CreateTableAsync(conn, "iot_data_bridge", $@"
            {D.AutoIncrementColumn("Id")},
            {q("BridgeCode")} {Text(64)} NULL,
            {q("BridgeName")} {Text(128)} NULL,
            {q("BridgeDesc")} {Text(256)} NULL,
            {q("BridgeStatus")} {Text(16)} NULL,
            {q("BridgeDirection")} {Text(16)} NULL,
            {q("BridgeType")} {Text(32)} NULL,
            {audit}");

        await CreateTableAsync(conn, "iot_scene", $@"
            {D.AutoIncrementColumn("Id")},
            {q("SceneName")} {Text(128)} NULL,
            {q("Description")} {Text(256)} NULL,
            {q("Status")} {Text(16)} NULL,
            {audit}");
    }

    /// <summary>
    /// WCS 演示数据：仓库 / 楼层 / 库区 / 巷道 / 库位 / 站台 / 托盘类型 / 任务类型 / 报警代码 / 设备 / 车辆。
    /// <para>
    /// 为什么要给演示数据：一套空白的 WCS 界面上线后，用户看到的是「全是 0 的统计卡片 + 空表格」，
    /// 既无法验证分页/筛选/导出，也无法判断「是功能坏了还是确实没数据」。
    /// 全部数据用先查后插写入，反复启动不会产生重复行。
    /// </para>
    /// </summary>
    private async Task SeedWcsDemoDataAsync(IDbConnection conn)
    {
        try
        {
            await SeedWcsWarehouseAsync(conn);
            await SeedWcsBasicAsync(conn);
            await SeedWcsTaskTemplateAsync(conn);
            await SeedWcsDeviceAsync(conn);
            await SeedWcsCarAsync(conn);
            await SeedWcsTaskDataAsync(conn);
            await SeedWcsSystemAsync(conn);
        }
        catch (Exception ex)
        {
            // 演示数据失败不能阻断启动：表结构已就绪，用户手工录入同样可用
            _logger?.LogWarning(ex, "WCS 演示数据写入失败（不影响启动）");
        }
    }

    private async Task SeedWcsWarehouseAsync(IDbConnection conn)
    {
        // 仓库（P1 / P4 / P6 / P9 与现场命名一致）
        (string Code, string Name, string Type)[] warehouses =
        {
            ("P1", "P1", "四向车仓库"),
            ("P4", "P4", "拆垛机仓库"),
            ("P6", "P6", "拆垛机仓库"),
            ("P9", "P9", "拆垛机仓库"),
        };

        foreach (var (code, name, type) in warehouses)
        {
            if (await WcsExistsAsync(conn, "wcs_warehouse", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_warehouse")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("WarehouseType")}, {D.Quote("PutawayStrategy")}, " +
                $"{D.Quote("TestMode")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Name, @Type, 'strategy1', {False()}, {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name, Type = type });
        }

        // 楼层：P1 三层
        for (var z = 1; z <= 3; z++)
        {
            var code = $"P1-{z}";
            if (await WcsExistsAsync(conn, "wcs_floor", "ZoneCode", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_floor")} " +
                $"({D.Quote("WarehouseCode")}, {D.Quote("WarehouseName")}, {D.Quote("ZoneCode")}, {D.Quote("FloorZ")}, " +
                $"{D.Quote("MaxRows")}, {D.Quote("MaxColumns")}, {D.Quote("FloorArea")}, {D.Quote("IsDisabled")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES ('P1', 'P1', @Code, @Z, 13, 8, 2, {False()}, {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Z = z });
        }

        // 库区
        (string Code, string Name, string Wh, string Type)[] zones =
        {
            ("P4", "P4", "P4", "拆垛机"),
            ("P1", "P1", "P1", "四向车"),
        };

        foreach (var (code, name, wh, type) in zones)
        {
            if (await WcsExistsAsync(conn, "wcs_zone", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_zone")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("WarehouseCode")}, {D.Quote("WarehouseName")}, " +
                $"{D.Quote("ZoneType")}, {D.Quote("AisleAssign")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Name, @Wh, @Wh, @Type, '0', {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name, Wh = wh, Type = type });
        }

        // 巷道
        for (var i = 1; i <= 3; i++)
        {
            var code = $"P4-{i}";
            if (await WcsExistsAsync(conn, "wcs_aisle", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_aisle")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("AisleType")}, {D.Quote("Width")}, " +
                $"{D.Quote("WarehouseCode")}, {D.Quote("WarehouseName")}, {D.Quote("ZoneCode")}, {D.Quote("ZoneName")}, " +
                $"{D.Quote("StockStatus")}, {D.Quote("TaskStatus")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Code, 'line', 29, 'P4', 'P4', 'P4', 'P4', 0, 0, {False()}, {D.NowSql}, 'admin')",
                new { Code = code });
        }

        // 库位：P1 每层每巷道生成少量库位（够验证分页即可，避免种子阶段插入上万行拖慢启动）
        var existingLocations = Convert.ToInt64(
            await conn.ExecuteScalarAsync<object>($"SELECT COUNT(1) FROM {D.Quote("wcs_location")}") ?? 0);

        if (existingLocations == 0)
        {
            var locationSql =
                $"INSERT INTO {D.Quote("wcs_location")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("UpperCode")}, {D.Quote("LowerCode")}, " +
                $"{D.Quote("WarehouseCode")}, {D.Quote("AisleCode")}, {D.Quote("AisleName")}, " +
                $"{D.Quote("X")}, {D.Quote("Y")}, {D.Quote("Z")}, {D.Quote("UseFrequency")}, " +
                $"{D.Quote("StockStatus")}, {D.Quote("TaskStatus")}, {D.Quote("IsDisabled")}, {D.Quote("LocationType")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Code, @Code, @Code, @Wh, @Aisle, @Aisle, @X, @Y, @Z, @Freq, 0, 0, {False()}, @LocType, " +
                $"{False()}, {D.NowSql}, 'admin')";

            var batch = new List<object>();
            for (var z = 1; z <= 3; z++)
            {
                for (var y = 1; y <= 4; y++)
                {
                    for (var x = 1; x <= 12; x++)
                    {
                        // 库位编码与现场格式一致：X-Y-Z（如 1-10-1）
                        var code = $"{x}-{y}-{z}";
                        batch.Add(new
                        {
                            Code = code,
                            Wh = "P1",
                            Aisle = $"P1-{y}",
                            X = x,
                            Y = y,
                            Z = z,
                            Freq = x % 3 == 0 ? "a" : x % 3 == 1 ? "b" : "c",
                            LocType = "fourway",
                        });
                    }
                }
            }

            foreach (var item in batch)
                await conn.ExecuteAsync(locationSql, item);
        }

        // 站台
        (string Code, string Name, string Type, string Wh)[] stations =
        {
            ("UNIT51", "UNIT51", "入库站台", "P1"),
            ("UNIT11", "UNIT11", "入库站台", "P1"),
            ("unit6", "unit6", "IN", "P1"),
            ("unit7", "unit7", "IN", "P1"),
            ("unit8", "unit8", "IN", "P1"),
            ("unit9", "unit9", "IN", "P1"),
            ("unit10", "unit10", "IN", "P1"),
            ("1-1-4", "unit14", "出库站台", "P4"),
            ("1-13-4", "unit44", "出库站台", "P4"),
            ("1-13-7", "unit51", "IN", "P1"),
        };

        foreach (var (code, name, type, wh) in stations)
        {
            if (await WcsExistsAsync(conn, "wcs_station", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_station")} " +
                $"({D.Quote("Code")}, {D.Quote("LowerCode")}, {D.Quote("GroupCode")}, {D.Quote("Name")}, {D.Quote("StationType")}, " +
                $"{D.Quote("WarehouseCode")}, {D.Quote("WarehouseName")}, {D.Quote("StockStatus")}, {D.Quote("TaskStatus")}, " +
                $"{D.Quote("IsDisabled")}, {D.Quote("PlcIp")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Code, @Code, @Name, @Type, @Wh, @Wh, 0, 0, {False()}, '192.168.2.210', {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name, Type = type, Wh = wh });
        }
    }

    private async Task SeedWcsBasicAsync(IDbConnection conn)
    {
        (string Code, string Name)[] palletTypes = { ("p4_big", "p4_big"), ("p4_small", "p4_small"), ("metal", "metal"), ("plastic", "plastic") };
        foreach (var (code, name) in palletTypes)
        {
            if (await WcsExistsAsync(conn, "wcs_pallet_type", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_pallet_type")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("PalletWeight")}, {D.Quote("LoadCapacity")}, " +
                $"{D.Quote("Length")}, {D.Quote("Width")}, {D.Quote("Height")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Name, 25, 800, 120, 100, 15, {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name });
        }

        (string Code, string Type)[] pallets =
        {
            ("P965022750", "p4_big"), ("P206177600", "metal"), ("P3PP113-268", "metal"),
            ("PCB0000002", "metal"), ("CTK6A9999999", "p4_small"), ("K850001158", "p4_big"),
        };

        foreach (var (code, type) in pallets)
        {
            if (await WcsExistsAsync(conn, "wcs_pallet", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_pallet")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("WarehouseCode")}, {D.Quote("CurrentPosition")}, " +
                $"{D.Quote("TypeCode")}, {D.Quote("TypeName")}, {D.Quote("HasGoods")}, {D.Quote("PalletStatus")}, {D.Quote("Weight")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Code, 'P1', 'unit11', @Type, @Type, {True()}, 0, 120, {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Type = type });
        }

        (string Code, string Name, string Loc, string Dest)[] scanners =
        {
            ("1", "1", "lg-1cs", "Coater-10#B-入库"),
            ("2", "2", "lg-1", "lg-1"),
            ("3", "3", "lg-1cs", "Coater-10#A-入库"),
        };

        foreach (var (code, name, loc, dest) in scanners)
        {
            if (await WcsExistsAsync(conn, "wcs_scanner", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_scanner")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("WarehouseCode")}, {D.Quote("WarehouseName")}, " +
                $"{D.Quote("LocationCode")}, {D.Quote("RequestDestination")}, {D.Quote("ExecCommand")}, {D.Quote("HandleStatus")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Name, 'lg-1c', 'LG1厂测试', @Loc, @Dest, '移动', 0, {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name, Loc = loc, Dest = dest });
        }

        (string Code, string Name, string Ip)[] callBoxes =
        {
            ("3002", "阳板CT下6号左辐", "192.168.10.79"),
            ("123123", "仓库呼叫器1", "192.168.10.254"),
            ("22222", "仓库呼叫器2", "192.168.10.253"),
            ("2002", "阳板CT下6号右辐", "192.168.10.80"),
            ("4010", "阳板RP上10号机", "192.168.10.72"),
            ("4011", "阳板RP上11号机", "192.168.10.73"),
        };

        foreach (var (code, name, ip) in callBoxes)
        {
            if (await WcsExistsAsync(conn, "wcs_call_box", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_call_box")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("WarehouseCode")}, {D.Quote("WarehouseName")}, " +
                $"{D.Quote("LocationCode")}, {D.Quote("Ip")}, {D.Quote("Handler")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Name, 'LG-7YJ', 'LG7厂阳板', @Code, @Ip, '目标巷道任务状态设置为0', {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name, Ip = ip });
        }

        if (!await WcsExistsAsync(conn, "wcs_material_type", "Code", "common"))
        {
            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_material_type")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("ParentId")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES ('common', '普通物料', 0, {False()}, {D.NowSql}, 'admin')");
        }

        (string Code, string Name, string Type, string Spec, string Model)[] materials =
        {
            ("item1", "物料1", "普通物料", "30*30*40", "model1"),
            ("item2", "物料2", "普通物料", "", ""),
            ("item3", "物料3", "普通物料", "20*20*30", "model3"),
        };

        foreach (var (code, name, type, spec, model) in materials)
        {
            if (await WcsExistsAsync(conn, "wcs_material", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_material")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("TypeCode")}, {D.Quote("Specification")}, {D.Quote("Model")}, " +
                $"{D.Quote("PutawayStrategy")}, {D.Quote("UseFrequency")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Name, 'common', @Spec, @Model, 'strategy1', 'a', {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name, Spec = spec, Model = model });
        }

        if (!await WcsExistsAsync(conn, "wcs_strategy", "Code", "strategy1"))
        {
            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_strategy")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("MatchAbc")}, {D.Quote("AisleStrategy")}, " +
                $"{D.Quote("XStrategy")}, {D.Quote("YStrategy")}, {D.Quote("ZStrategy")}, {D.Quote("IsBuiltIn")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES ('strategy1', '策略1', {True()}, '物料按次巷道均等', '递减', '递减', '递减', {True()}, {False()}, {D.NowSql}, 'admin')");
        }

        (string Code, string Type, string Content)[] alarms =
        {
            ("1", "拆垛机", "与SRC通讯异常报警"),
            ("2", "拆垛机", "紧急停止触发报警"),
            ("3", "拆垛机", "行走限位触发报警"),
            ("4", "拆垛机", "行走S120驱动轴ERROR"),
            ("5", "拆垛机", "正位置判断异常"),
            ("6", "拆垛机", "行走目标位置超软限位报警"),
            ("7", "拆垛机", "升降轴硬限位检测报警"),
            ("8", "拆垛机", "升降G20驱动轴ERROR"),
            ("9", "拆垛机", "升降正位置检测异常"),
            ("10", "拆垛机", "升降轴Step移动范围超限报警"),
            ("101", "提升机", "提升机上下限位异常"),
            ("102", "四向车", "四向车电量低"),
        };

        foreach (var (code, type, content) in alarms)
        {
            if (await WcsExistsAsync(conn, "wcs_alarm_code", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_alarm_code")} " +
                $"({D.Quote("Code")}, {D.Quote("DeviceType")}, {D.Quote("Content")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Type, @Content, {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Type = type, Content = content });
        }
    }

    private async Task SeedWcsTaskTemplateAsync(IDbConnection conn)
    {
        // 任务类型（与文档中 12 个内置类型一致，其中「入库 / 出库」在文档里归属 P4 仓库）
        (string Code, string Name, string Wh, string Color)[] taskTypes =
        {
            ("move", "四向车搬运托盘", "P1", "#E6A23C"),
            ("palletUp", "顶升托盘", "P1", "#E6A23C"),
            ("palletDown", "下降托盘", "P1", "#E6A23C"),
            ("charge", "去充电", "P1", "#E6A23C"),
            ("finishCharge", "结束充电", "P1", "#E6A23C"),
            ("car_move", "小车移动（跨层）", "P1", "#E6A23C"),
            ("testPath", "路径模拟", "P1", "#E6A23C"),
            ("car_move_test", "小车同层测试", "P1", "#E6A23C"),
            ("IN", "入库", "P4", "#E6A23C"),
            ("OUT", "出库", "P4", "#E6A23C"),
            ("car_move1", "小车移动", "P1", "#E6A23C"),
        };

        foreach (var (code, name, wh, color) in taskTypes)
        {
            if (await WcsExistsAsync(conn, "wcs_task_type", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_task_type")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("WarehouseCode")}, {D.Quote("WarehouseName")}, " +
                $"{D.Quote("Priority")}, {D.Quote("IsBuiltIn")}, {D.Quote("ColorTag")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Name, @Wh, @Wh, 10, {True()}, @Color, {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name, Wh = wh, Color = color });
        }

        // 执行器分组
        (string Name, string Icon)[] groups =
        {
            ("基本功能", "Cog"),
            ("货位处理", "PackageVariant"),
            ("四向车", "Car"),
            ("智库", "Warehouse"),
            ("智库提升机", "Elevator"),
            ("巷道", "RoadVariant"),
            ("提升机", "ArrowUpDown"),
        };

        var groupIds = new Dictionary<string, long>();
        for (var i = 0; i < groups.Length; i++)
        {
            var (name, icon) = groups[i];
            var existing = await conn.ExecuteScalarAsync<object>(
                $"SELECT {Top1}{D.Quote("Id")} FROM {D.Quote("wcs_executor_group")} WHERE {D.Quote("Name")} = @Name {Limit1}",
                new { Name = name });

            if (existing is not null)
            {
                groupIds[name] = Convert.ToInt64(existing);
                continue;
            }

            var raw = await conn.ExecuteScalarAsync<object>(
                $"INSERT INTO {D.Quote("wcs_executor_group")} " +
                $"({D.Quote("Name")}, {D.Quote("Description")}, {D.Quote("Icon")}, {D.Quote("Sort")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Name, @Name, @Icon, @Sort, {False()}, {D.NowSql}, 'admin'); {D.IdentitySelect}",
                new { Name = name, Icon = icon, Sort = i + 1 });

            groupIds[name] = raw is null ? 0 : Convert.ToInt64(raw);
        }

        (string Group, string Class, string Method, string Name, string Type)[] executors =
        {
            ("基本功能", "TaskMethods", "checkAllPathFinish", "判断pathInfo是否全部执行完毕", "成功条件"),
            ("基本功能", "WcsTask", "createPathInfo", "生成PathInfo", "执行函数"),
            ("基本功能", "TaskMethods", "finishTask", "任务结束", "成功回调"),
            ("基本功能", "HostWcsInterfaceService", "taskInfoStatus", "任务状态更新", "成功回调"),
            ("货位处理", "JobCellHandle", "fromCellHasInv", "判断起点货位有货", "执行条件"),
            ("货位处理", "JobCellHandle", "toCellEmpty", "判断终点货位空", "执行条件"),
            ("四向车", "OSA", "carHasPath", "判断小车是否有路径", "执行条件"),
            ("四向车", "OSA", "carMove", "下发小车移动任务", "执行函数"),
            ("智库", "OSA-拆垛机", "JXG_SC_handle_1", "canFinish-是否收到完成信号", "成功条件"),
            ("智库提升机", "OSA-拆垛机", "JXG_SC_handle_2", "canTask-拆垛机是否允许下任务", "执行条件"),
            ("提升机", "OSA-拆垛机", "JXG_SC_handle_3", "sendTask-下任务", "执行函数"),
            ("巷道", "RoadMethods", "lockAisle", "lockAisle-锁定巷道", "执行函数"),
        };

        foreach (var (group, cls, method, name, type) in executors)
        {
            var exists = await conn.ExecuteScalarAsync<object>(
                $"SELECT {Top1}{D.Quote("Id")} FROM {D.Quote("wcs_executor")} " +
                $"WHERE {D.Quote("ClassName")} = @Cls AND {D.Quote("MethodName")} = @Method AND {D.Quote("Name")} = @Name {Limit1}",
                new { Cls = cls, Method = method, Name = name });

            if (exists is not null) continue;

            var gid = groupIds.TryGetValue(group, out var id) ? id : 0;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_executor")} " +
                $"({D.Quote("GroupId")}, {D.Quote("GroupName")}, {D.Quote("ClassName")}, {D.Quote("MethodName")}, " +
                $"{D.Quote("Name")}, {D.Quote("ExecutorType")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Gid, @Group, @Cls, @Method, @Name, @Type, {False()}, {D.NowSql}, 'admin')",
                new { Gid = gid, Group = group, Cls = cls, Method = method, Name = name, Type = type });
        }
    }

    private async Task SeedWcsDeviceAsync(IDbConnection conn)
    {
        (string Code, string Name, string Type, string Protocol, string S7, string Host, int Port, bool Online)[] devices =
        {
            ("XJ_TSJ1", "提升机1", "提升机", "s7", "S1500", "192.168.2.181", 102, true),
            ("XJ_TSJ2", "提升机2", "提升机", "s7", "S1500", "192.168.2.171", 102, true),
            ("cm1", "miniLoad_1", "拆垛机", "s7", "S1500", "10.3.41.1", 102, false),
            ("cm2", "miniLoad_2", "拆垛机", "s7", "S1500", "10.3.41.2", 102, false),
            ("cm3", "miniLoad_3", "拆垛机", "s7", "S1500", "10.3.41.3", 102, false),
            ("P4-LINE1-WL-OUT", "P4物流巷道1出库站台", "输送线", "s7", "S1500", "192.168.2.10", 102, false),
            ("P4-LINE1-WL-IN", "P4物流巷道1入库站台", "输送线", "s7", "S1500", "192.168.2.10", 102, false),
            ("gzz", "工作站", "站台", "s7", "S1200", "192.168.3.213", 102, false),
            ("tsj", "提升机", "提升机", "modbus tcp", "无", "192.168.3.214", 502, false),
        };

        foreach (var (code, name, type, protocol, s7, host, port, online) in devices)
        {
            if (await WcsExistsAsync(conn, "wcs_device", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_device")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("DeviceType")}, {D.Quote("Protocol")}, {D.Quote("S7Type")}, " +
                $"{D.Quote("Host")}, {D.Quote("Port")}, {D.Quote("IsOnline")}, {D.Quote("RunStatus")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Name, @Type, @Protocol, @S7, @Host, @Port, @Online, '空闲', {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name, Type = type, Protocol = protocol, S7 = s7, Host = host, Port = port, Online = online });
        }

        (string Code, string Name, string Device, string Addr, string Dir, string DataType)[] props =
        {
            ("P1", "提升机当前层", "XJ_TSJ1", "DB1.DBW0", "R", "Int"),
            ("P2", "提升机目标层", "XJ_TSJ1", "DB1.DBW2", "RW", "Int"),
            ("P3", "运行方向", "XJ_TSJ1", "DB1.DBW4", "R", "Int"),
            ("P4", "负载状态", "XJ_TSJ1", "DB1.DBX6.0", "R", "Bool"),
            ("P5", "拆垛机状态字", "cm1", "DB2.DBW0", "R", "Word"),
            ("P6", "拆垛机命令字", "cm1", "DB2.DBW2", "W", "Word"),
            ("P7", "输送线光电信号", "P4-LINE1-WL-IN", "DB3.DBX0.0", "R", "Bool"),
            ("P8", "站台占用信号", "gzz", "DB4.DBX0.0", "R", "Bool"),
        };

        foreach (var (code, name, device, addr, dir, dt) in props)
        {
            if (await WcsExistsAsync(conn, "wcs_device_property", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_device_property")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("Address")}, {D.Quote("Direction")}, " +
                $"{D.Quote("S7DataType")}, {D.Quote("ModbusDataType")}, {D.Quote("PlcDataType")}, {D.Quote("JavaDataType")}, " +
                $"{D.Quote("DeviceCode")}, {D.Quote("DeviceName")}, {D.Quote("Length")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Name, @Addr, @Dir, @Dt, @Dt, @Dt, @Dt, @Device, @Device, 1, {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name, Addr = addr, Dir = dir, Dt = dt, Device = device });
        }
    }

    private async Task SeedWcsCarAsync(IDbConnection conn)
    {
        if (!await WcsExistsAsync(conn, "wcs_car_model", "Model", "000"))
        {
            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_car_model")} " +
                $"({D.Quote("Brand")}, {D.Quote("Model")}, {D.Quote("MaxSpeed")}, {D.Quote("LoadCapacity")}, " +
                $"{D.Quote("MinChargePower")}, {D.Quote("IdleChargePower")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES ('智库', '000', 1.5, 1500, 30, 70, {False()}, {D.NowSql}, 'admin')");
        }

        (string Code, string Name, string Pos, string Dock, string Status, bool Avail)[] hoists =
        {
            ("XJ_TSJ1", "迅捷提升机1", "2-12-1", "2-12-2", "空闲", true),
            ("XJ_TSJ2", "迅捷提升机2", "2-3-1", "2-3-2", "维护中", false),
        };

        foreach (var (code, name, pos, dock, status, avail) in hoists)
        {
            if (await WcsExistsAsync(conn, "wcs_hoist", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_hoist")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("DeviceModel")}, {D.Quote("DevicePosition")}, " +
                $"{D.Quote("DockPosition")}, {D.Quote("WarehouseCode")}, {D.Quote("WarehouseName")}, {D.Quote("CurrentStatus")}, " +
                $"{D.Quote("CurrentFloor")}, {D.Quote("TargetFloor")}, {D.Quote("RunDirection")}, {D.Quote("LoadStatus")}, " +
                $"{D.Quote("TotalRunHours")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Name, 'OSA-提升机', @Pos, @Dock, 'P1', 'P1仓库', @Status, 1, 1, '停止', '空载', 128.5, " +
                $"{False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name, Pos = pos, Dock = dock, Status = status });
        }

        (string Code, string Pos, decimal Battery, bool Charging, string Load, string Task)[] cars =
        {
            ("5042", "1-10-1", 90, false, "满载", "空闲"),
            ("5043", "2-13-1", 81, true, "空载", "空闲"),
            ("5044", "2-11-1", 54, false, "空载", "空闲"),
            ("5045", "2-13-5", 38, true, "空载", "空闲"),
            ("5046", "1-13-4", 75, false, "空载", "空闲"),
        };

        foreach (var (code, pos, battery, charging, load, task) in cars)
        {
            if (await WcsExistsAsync(conn, "wcs_car", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_car")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("CarType")}, {D.Quote("IsOnline")}, " +
                $"{D.Quote("CurrentPosition")}, {D.Quote("TargetPosition")}, {D.Quote("Battery")}, {D.Quote("IsCharging")}, " +
                $"{D.Quote("LoadStatus")}, {D.Quote("TaskStatus")}, {D.Quote("IsDisabled")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Code, '000', {True()}, @Pos, @Pos, @Battery, @Charging, @Load, @Task, {False()}, " +
                $"{False()}, {D.NowSql}, 'admin')",
                new { Code = code, Pos = pos, Battery = battery, Charging = charging, Load = load, Task = task });
        }

        if (!await WcsExistsAsync(conn, "wcs_charger", "Code", "CH-01"))
        {
            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_charger")} " +
                $"({D.Quote("Code")}, {D.Quote("PositionId")}, {D.Quote("WarehouseCode")}, {D.Quote("CarType")}, " +
                $"{D.Quote("CurrentCar")}, {D.Quote("IsDisabled")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES ('CH-01', '2-13-5', 'P1', '000', '5045', {False()}, {False()}, {D.NowSql}, 'admin')");
        }
    }

    private async Task SeedWcsTaskDataAsync(IDbConnection conn)
    {
        var existingTasks = Convert.ToInt64(
            await conn.ExecuteScalarAsync<object>($"SELECT COUNT(1) FROM {D.Quote("wcs_task")}") ?? 0);

        if (existingTasks == 0)
        {
            var taskSql =
                $"INSERT INTO {D.Quote("wcs_task")} " +
                $"({D.Quote("TaskNo")}, {D.Quote("WmsTaskNo")}, {D.Quote("TaskStatus")}, {D.Quote("WarehouseCode")}, " +
                $"{D.Quote("WarehouseName")}, {D.Quote("TaskTypeCode")}, {D.Quote("TaskTypeName")}, {D.Quote("PalletCode")}, " +
                $"{D.Quote("PalletTypeName")}, {D.Quote("FromLocation")}, {D.Quote("ToLocation")}, {D.Quote("VehicleName")}, " +
                $"{D.Quote("FinishedAt")}, {D.Quote("Remark")}, {D.Quote("IsHistory")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@TaskNo, @WmsTaskNo, @Status, 'P1', 'P1', @TypeCode, @TypeName, @Pallet, @PalletType, " +
                $"@From, @To, @Vehicle, @Finished, @Remark, @History, {False()}, @CreatedAt, 'admin')";

            // 活动任务（WCS 任务页）
            (string No, int Status, string TypeCode, string TypeName, string From, string To, string Remark)[] active =
            {
                ("2609150001", 1, "move", "四向车搬运托盘", "1-10-1", "1-12-1", "检测库位状态【执行中】"),
                ("2609150002", 1, "move", "四向车搬运托盘", "2-11-1", "2-13-1", "检测库位状态【执行中】"),
                ("2609150003", 0, "IN", "入库", "", "1-13-4", "等待下发"),
                ("2609150004", 1, "charge", "去充电", "1-13-4", "2-13-5", "小车进入充电桩"),
            };

            var index = 0;
            foreach (var (no, status, typeCode, typeName, from, to, remark) in active)
            {
                await conn.ExecuteAsync(taskSql, new
                {
                    TaskNo = no,
                    WmsTaskNo = (string?)null,
                    Status = status,
                    TypeCode = typeCode,
                    TypeName = typeName,
                    Pallet = (string?)null,
                    PalletType = (string?)null,
                    From = from,
                    To = to,
                    Vehicle = "5042",
                    Finished = (DateTime?)null,
                    Remark = remark,
                    History = false,
                    // 时间递减，保证列表默认按 Id 倒序时顺序稳定
                    CreatedAt = DateTime.Now.AddMinutes(-index++ * 7),
                });
            }

            // 历史任务
            (string No, int Status, string TypeCode, string TypeName, string From, string To, string Remark)[] history =
            {
                ("2608270010", 1, "move", "四向车搬运托盘", "2-11-1", "1-13-4", "检测库位状态【执行中】"),
                ("2608270009", 1, "move", "四向车搬运托盘", "2-11-1", "2-10-1", "检测库位状态【执行中】"),
                ("2608270008", 1, "move", "四向车搬运托盘", "2-10-1", "2-9-1", "检测库位状态【执行中】"),
                ("2608270007", 2, "car_move1", "小车移动", "", "2-11-1", "任务执行完毕"),
                ("2608270006", 2, "car_move1", "小车移动", "", "1-13-4", "任务执行完毕"),
                ("2608270005", 2, "car_move", "小车移动（跨层）", "1-13-3", "1-12-3", "任务执行完毕"),
                ("2608270004", 1, "car_move", "小车移动（跨层）", "1-13-3", "1-13-2", "行驶到目标点"),
                ("2608270003", 1, "car_move1", "小车移动", "", "2-11-1", "进入提升机"),
                ("2608270002", 1, "charge", "去充电", "", "2-13-5", "小车进入充电桩"),
                ("2608270001", 1, "car_move1", "小车移动", "", "1-13-4", "行驶到目标点"),
            };

            index = 0;
            foreach (var (no, status, typeCode, typeName, from, to, remark) in history)
            {
                await conn.ExecuteAsync(taskSql, new
                {
                    TaskNo = no,
                    WmsTaskNo = (string?)null,
                    Status = status,
                    TypeCode = typeCode,
                    TypeName = typeName,
                    Pallet = (string?)null,
                    PalletType = "p4_big",
                    From = from,
                    To = to,
                    Vehicle = "5044",
                    Finished = status == 2 ? DateTime.Now.AddDays(-1).AddMinutes(-index) : (DateTime?)null,
                    Remark = remark,
                    History = true,
                    CreatedAt = DateTime.Now.AddDays(-1).AddMinutes(-index++),
                });
            }
        }

        // 库位日志
        var existingLocLogs = Convert.ToInt64(
            await conn.ExecuteScalarAsync<object>($"SELECT COUNT(1) FROM {D.Quote("wcs_location_log")}") ?? 0);

        if (existingLocLogs == 0)
        {
            var logs = new[]
            {
                "[充电]小车5046充电占用库位2-13-5",
                "[充电]小车5046结束充电压释放库位2-13-5",
                "[充电]小车5044充电占用库位2-11-1",
                "[充电]小车5044结束充电压释放库位2-11-1",
                "[上架]托盘P965022750占用库位1-10-1",
                "[下架]托盘P965022750释放库位1-10-1",
                "[充电]小车5042充电占用库位1-10-1",
                "[充电]小车5042结束充电压释放库位1-10-1",
            };

            for (var i = 0; i < logs.Length; i++)
            {
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wcs_location_log")} " +
                    $"({D.Quote("LocationId")}, {D.Quote("LocationCode")}, {D.Quote("WarehouseCode")}, {D.Quote("Content")}, " +
                    $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (0, @Code, 'P1', @Content, {False()}, @At, 'admin')",
                    new
                    {
                        Code = i % 4 < 2 ? "2-13-5" : "2-13-1",
                        Content = logs[i],
                        At = DateTime.Now.AddMinutes(-(logs.Length - i) * 11),
                    });
            }
        }

        // 站台日志
        var existingStationLogs = Convert.ToInt64(
            await conn.ExecuteScalarAsync<object>($"SELECT COUNT(1) FROM {D.Quote("wcs_station_log")}") ?? 0);

        if (existingStationLogs == 0)
        {
            var stationCodes = new[] { "unit12", "unit60", "unit59", "unit68", "unit44", "unit47", "unit51", "unit54", "unit58", "unit64" };

            for (var i = 0; i < stationCodes.Length; i++)
            {
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wcs_station_log")} " +
                    $"({D.Quote("WarehouseCode")}, {D.Quote("StationCode")}, {D.Quote("Content")}, " +
                    $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Wh, @Code, @Content, {False()}, @At, 'admin')",
                    new
                    {
                        Wh = i < 3 ? "P1" : "P4",
                        Code = stationCodes[i],
                        Content = "站台{}读取异常",
                        At = DateTime.Now.AddDays(-1).AddMinutes(-i * 37),
                    });
            }
        }

        // 托盘流转记录（时间线）
        var existingRecords = Convert.ToInt64(
            await conn.ExecuteScalarAsync<object>($"SELECT COUNT(1) FROM {D.Quote("wcs_pallet_record")}") ?? 0);

        if (existingRecords == 0)
        {
            for (var i = 0; i < 12; i++)
            {
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wcs_pallet_record")} " +
                    $"({D.Quote("PalletCode")}, {D.Quote("Content")}, {D.Quote("Sequence")}, {D.Quote("WarehouseCode")}, " +
                    $"{D.Quote("LocationCode")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES ('P965022750', @Content, @Seq, 'P1', @Loc, {False()}, @At, 'admin')",
                    new
                    {
                        Content = i % 3 == 0 ? "入库上架完成" : i % 3 == 1 ? "移库至新货位" : "出库下架完成",
                        Seq = i + 1,
                        Loc = $"{i + 1}-{(i % 12) + 1}-1",
                        At = DateTime.Now.AddHours(-(12 - i)),
                    });
            }
        }

        // 设备回传
        var existingReturns = Convert.ToInt64(
            await conn.ExecuteScalarAsync<object>($"SELECT COUNT(1) FROM {D.Quote("wcs_device_return")}") ?? 0);

        if (existingReturns == 0)
        {
            for (var i = 0; i < 10; i++)
            {
                var taskCode = (8270011 - i).ToString();
                var payload = "{\"eventType\":\"TASK_PHASE\",\"pathState\":1,\"statusCode\":0,\"taskId\":" + taskCode + ",\"taskState\":1}";

                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wcs_device_return")} " +
                    $"({D.Quote("DeviceTaskCode")}, {D.Quote("Status")}, {D.Quote("CurrentPosition")}, {D.Quote("ReturnType")}, " +
                    $"{D.Quote("ReturnTime")}, {D.Quote("PayloadData")}, {D.Quote("DeviceName")}, " +
                    $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Code, 'COMPLETED', '', 'TASK_PHASE', @At, @Payload, @Device, {False()}, @At, 'admin')",
                    new
                    {
                        Code = taskCode,
                        At = DateTime.Now.AddMinutes(-(10 - i) * 9),
                        Payload = payload,
                        Device = i % 2 == 0 ? "5044" : "5046",
                    });
            }
        }

        // 接口记录
        var existingIfaces = Convert.ToInt64(
            await conn.ExecuteScalarAsync<object>($"SELECT COUNT(1) FROM {D.Quote("wcs_interface_record")}") ?? 0);

        if (existingIfaces == 0)
        {
            for (var i = 0; i < 8; i++)
            {
                var sentAt = DateTime.Now.AddMinutes(-(8 - i) * 13);
                var request = "{\"header\":{\"warehouse\":\"P1\"},\"body\":{\"taskNo\":\"260915000" + (i + 1) +
                              "\",\"taskType\":\"move\",\"from\":\"1-10-1\",\"to\":\"1-12-1\"}}";
                var response = "{\"code\":200,\"msg\":\"success\",\"data\":{\"accepted\":true}}";

                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wcs_interface_record")} " +
                    $"({D.Quote("InterfaceName")}, {D.Quote("InterfacePath")}, {D.Quote("Sender")}, {D.Quote("Receiver")}, " +
                    $"{D.Quote("SendTime")}, {D.Quote("EndTime")}, {D.Quote("SendCount")}, {D.Quote("SendStatus")}, " +
                    $"{D.Quote("RequestBody")}, {D.Quote("ResponseBody")}, {D.Quote("SendResult")}, " +
                    $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES ('接口日志-入库', '/api/wcs/task/create', 'WMS', 'WCS', @SentAt, @EndAt, 1, 1, " +
                    $"@Request, @Response, '发送成功', {False()}, @SentAt, 'admin')",
                    new { SentAt = sentAt, EndAt = sentAt.AddMilliseconds(320), Request = request, Response = response });
            }
        }
    }

    private async Task SeedWcsSystemAsync(IDbConnection conn)
    {
        // 部门（货主）树
        var companyId = await EnsureWcsDepartmentAsync(conn, 0, "公司", 0);
        var njId = await EnsureWcsDepartmentAsync(conn, companyId, "南京总公司", 1);

        foreach (var (name, sort) in new[] { ("研发部门", 1), ("市场部门", 2), ("测试部门", 3), ("财务部门", 4), ("运维部门", 5) })
            await EnsureWcsDepartmentAsync(conn, njId, name, sort);

        var bjId = await EnsureWcsDepartmentAsync(conn, companyId, "北京分公司", 2);
        await EnsureWcsDepartmentAsync(conn, bjId, "市场部门", 1);
        await EnsureWcsDepartmentAsync(conn, bjId, "财务部门", 2);
        await EnsureWcsDepartmentAsync(conn, bjId, "研发部", 3);

        var szId = await EnsureWcsDepartmentAsync(conn, companyId, "深圳智普生", 3);
        await EnsureWcsDepartmentAsync(conn, szId, "PL", 1);
        await EnsureWcsDepartmentAsync(conn, szId, "ME", 2);
        await EnsureWcsDepartmentAsync(conn, szId, "N_MD", 3);

        // 岗位
        (string Code, string Name, int Sort)[] posts =
        {
            ("ceo", "董事长", 1),
            ("se", "项目经理", 2),
            ("hr", "人力资源", 3),
            ("user", "普通员工", 7),
        };

        foreach (var (code, name, sort) in posts)
        {
            if (await WcsExistsAsync(conn, "wcs_post", "Code", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_post")} " +
                $"({D.Quote("Code")}, {D.Quote("Name")}, {D.Quote("Sort")}, {D.Quote("IsEnabled")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Code, @Name, @Sort, {True()}, {False()}, {D.NowSql}, 'admin')",
                new { Code = code, Name = name, Sort = sort });
        }

        // 字典类型 + 明细
        (string Name, string Code, string Remark)[] dicts =
        {
            ("用户性别", "sys_user_sex", "用户性别列表"),
            ("菜单状态", "sys_show_hide", "菜单状态列表"),
            ("系统开关", "sys_normal_disable", "系统开关列表"),
            ("任务状态", "sys_job_status", "任务状态列表"),
            ("任务分组", "sys_job_group", "任务分组列表"),
            ("系统是否", "sys_yes_no", "系统是否列表"),
            ("通知类型", "sys_notice_type", "通知类型列表"),
            ("通知状态", "sys_notice_status", "通知状态列表"),
            ("操作类型", "sys_oper_type", "操作类型列表"),
            ("系统状态", "sys_common_status", "登录状态列表"),
        };

        for (var i = 0; i < dicts.Length; i++)
        {
            var (name, code, remark) = dicts[i];
            if (await WcsExistsAsync(conn, "wcs_dict_type", "DictTypeCode", code)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_dict_type")} " +
                $"({D.Quote("Name")}, {D.Quote("DictTypeCode")}, {D.Quote("IsEnabled")}, {D.Quote("Remark")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Name, @Code, {True()}, @Remark, {False()}, {D.NowSql}, 'admin')",
                new { Name = name, Code = code, Remark = remark });
        }

        (string TypeCode, string Label, string Value, string Class, int Sort)[] dictData =
        {
            ("sys_user_sex", "男", "0", "default", 1),
            ("sys_user_sex", "女", "1", "default", 2),
            ("sys_user_sex", "未知", "2", "default", 3),
            ("sys_show_hide", "显示", "0", "success", 1),
            ("sys_show_hide", "隐藏", "1", "danger", 2),
            ("sys_normal_disable", "正常", "0", "success", 1),
            ("sys_normal_disable", "停用", "1", "danger", 2),
            ("sys_job_status", "正常", "0", "success", 1),
            ("sys_job_status", "暂停", "1", "danger", 2),
            ("sys_job_group", "默认", "DEFAULT", "default", 1),
            ("sys_job_group", "系统", "SYSTEM", "default", 2),
            ("sys_yes_no", "是", "Y", "success", 1),
            ("sys_yes_no", "否", "N", "danger", 2),
            ("sys_notice_type", "通知", "1", "warning", 1),
            ("sys_notice_type", "公告", "2", "success", 2),
            ("sys_notice_status", "正常", "0", "success", 1),
            ("sys_notice_status", "关闭", "1", "danger", 2),
            ("sys_oper_type", "新增", "1", "info", 1),
            ("sys_oper_type", "修改", "2", "info", 2),
            ("sys_oper_type", "删除", "3", "danger", 3),
            ("sys_oper_type", "导出", "4", "warning", 4),
            ("sys_oper_type", "生成代码", "5", "warning", 5),
            ("sys_oper_type", "清空", "6", "danger", 6),
            ("sys_common_status", "成功", "0", "success", 1),
            ("sys_common_status", "失败", "1", "danger", 2),
        };

        foreach (var (typeCode, label, value, cls, sort) in dictData)
        {
            var exists = await conn.ExecuteScalarAsync<object>(
                $"SELECT {Top1}{D.Quote("Id")} FROM {D.Quote("wcs_dict_data")} " +
                $"WHERE {D.Quote("DictTypeCode")} = @T AND {D.Quote("Value")} = @V {Limit1}",
                new { T = typeCode, V = value });

            if (exists is not null) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_dict_data")} " +
                $"({D.Quote("DictTypeCode")}, {D.Quote("Label")}, {D.Quote("Value")}, {D.Quote("ListClass")}, " +
                $"{D.Quote("Sort")}, {D.Quote("IsEnabled")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@T, @Label, @Value, @Cls, @Sort, {True()}, {False()}, {D.NowSql}, 'admin')",
                new { T = typeCode, Label = label, Value = value, Cls = cls, Sort = sort });
        }

        // 参数
        (string Name, string Key, string Value, string Remark)[] ps =
        {
            ("主框架页-默认皮肤样式名称", "sys.index.skinName", "skin-blue", "蓝色 skin-blue、绿色 skin-green"),
            ("用户管理-账号初始密码", "sys.user.initPassword", "123456", "初始化密码 123456"),
            ("主框架页-侧边栏主题", "sys.index.sideTheme", "theme-dark", "深色主题theme-dark，浅色主题theme-light"),
            ("账号自助-验证码开关", "sys.account.captchaEnabled", "false", "是否开启验证码功能"),
            ("账号自助-是否开启注册", "sys.account.registerUser", "false", "是否开启注册用户功能"),
            ("用户登录-黑名单列表", "sys.login.blackIPList", "", "设置登录IP黑名单列表"),
            ("最大重试次数", "maxRetryCount", "10", "登录最大可重试次数"),
            ("锁定时间", "lockTime", "1", "密码错误锁定时间"),
            ("最大空闲时间", "expireTime", "4320", "3天（默认30分钟）"),
            ("任务最大发送次数", "maxSendCount", "3", "最大发送次数"),
        };

        foreach (var (name, key, value, remark) in ps)
        {
            if (await WcsExistsAsync(conn, "wcs_param", "KeyName", key)) continue;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("wcs_param")} " +
                $"({D.Quote("Name")}, {D.Quote("KeyName")}, {D.Quote("KeyValue")}, {D.Quote("IsBuiltIn")}, {D.Quote("Remark")}, " +
                $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                $"VALUES (@Name, @Key, @Value, {True()}, @Remark, {False()}, {D.NowSql}, 'admin')",
                new { Name = name, Key = key, Value = value, Remark = remark });
        }

        // 通知公告
        var existingNotices = Convert.ToInt64(
            await conn.ExecuteScalarAsync<object>($"SELECT COUNT(1) FROM {D.Quote("wcs_notice")}") ?? 0);

        if (existingNotices == 0)
        {
            (string Title, string Type)[] notices =
            {
                ("123", "通知"),
                ("fasdfasdf", "通知"),
                ("系统升级公告：WCS 已迁移至 C# WPF 客户端", "公告"),
            };

            foreach (var (title, type) in notices)
            {
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wcs_notice")} " +
                    $"({D.Quote("Title")}, {D.Quote("NoticeType")}, {D.Quote("Content")}, {D.Quote("IsEnabled")}, " +
                    $"{D.Quote("OperatorName")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Title, @Type, @Title, {True()}, 'admin', {False()}, {D.NowSql}, 'admin')",
                    new { Title = title, Type = type });
            }
        }

        // 操作日志 / 登录日志
        var existingOperLogs = Convert.ToInt64(
            await conn.ExecuteScalarAsync<object>($"SELECT COUNT(1) FROM {D.Quote("wcs_oper_log")}") ?? 0);

        if (existingOperLogs == 0)
        {
            (string Module, string Type, int Status, string Body)[] operLogs =
            {
                ("层", "导出", 1, "导出仓库楼层数据"),
                ("仓库设置", "导出", 1, "导出仓库列表"),
                ("仓库设置", "修改", 1, "P1 仓库修改"),
                ("库位", "修改", 0, "库位 1-10-1 修改失败：编码重复"),
                ("任务", "新增", 1, "新建任务 2609150001"),
                ("批量新增库位", "新增", 0, "批量新增失败：巷道未绑定设备"),
                ("代码生成", "生成代码", 1, "生成 wcs_location 模块代码"),
                ("层", "新增", 1, "新增楼层 P1-3"),
                ("仓库设置", "修改", 1, "P4 仓库修改"),
                ("库位邻接关系, 存储四向车", "新增", 1, "维护库位邻接关系"),
            };

            for (var i = 0; i < operLogs.Length; i++)
            {
                var (module, type, status, body) = operLogs[i];

                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wcs_oper_log")} " +
                    $"({D.Quote("Module")}, {D.Quote("OperType")}, {D.Quote("OperatorName")}, {D.Quote("OperIp")}, " +
                    $"{D.Quote("OperStatus")}, {D.Quote("RequestBody")}, {D.Quote("ResponseBody")}, {D.Quote("OperTime")}, " +
                    $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Module, @Type, 'admin', '127.0.0.1', @Status, @Body, @Body, @At, {False()}, @At, 'admin')",
                    new
                    {
                        Module = module,
                        Type = type,
                        Status = status,
                        Body = body,
                        At = DateTime.Now.AddMinutes(-(operLogs.Length - i) * 47),
                    });
            }
        }

        var existingLoginLogs = Convert.ToInt64(
            await conn.ExecuteScalarAsync<object>($"SELECT COUNT(1) FROM {D.Quote("wcs_login_log")}") ?? 0);

        if (existingLoginLogs == 0)
        {
            var ips = new[]
            {
                "113.99.189.32", "222.222.129.18", "183.34.138.221", "112.97.184.85",
                "14.153.35.153", "222.90.58.129", "113.99.189.32", "106.61.200.89",
                "111.33.66.162", "58.215.214.98",
            };

            for (var i = 0; i < ips.Length; i++)
            {
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wcs_login_log")} " +
                    $"({D.Quote("UserName")}, {D.Quote("LoginIp")}, {D.Quote("LoginLocation")}, {D.Quote("Browser")}, " +
                    $"{D.Quote("Os")}, {D.Quote("LoginStatus")}, {D.Quote("Message")}, {D.Quote("LoginTime")}, {D.Quote("IsLocked")}, " +
                    $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES ('admin', @Ip, 'XX XX', 'Chrome 15', 'Windows 10', 1, '登录成功', @At, {False()}, {False()}, @At, 'admin')",
                    new { Ip = ips[i], At = DateTime.Now.AddHours(-(ips.Length - i) * 5) });
            }
        }
    }

    private async Task<long> EnsureWcsDepartmentAsync(IDbConnection conn, long parentId, string name, int sort)
    {
        var existing = await conn.ExecuteScalarAsync<object>(
            $"SELECT {Top1}{D.Quote("Id")} FROM {D.Quote("wcs_department")} " +
            $"WHERE {D.Quote("ParentId")} = @ParentId AND {D.Quote("Name")} = @Name {Limit1}",
            new { ParentId = parentId, Name = name });

        if (existing is not null) return Convert.ToInt64(existing);

        var raw = await conn.ExecuteScalarAsync<object>(
            $"INSERT INTO {D.Quote("wcs_department")} " +
            $"({D.Quote("ParentId")}, {D.Quote("Name")}, {D.Quote("Sort")}, {D.Quote("IsEnabled")}, " +
            $"{D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
            $"VALUES (@ParentId, @Name, @Sort, {True()}, {False()}, {D.NowSql}, 'admin'); {D.IdentitySelect}",
            new { ParentId = parentId, Name = name, Sort = sort });

        return raw is null ? 0 : Convert.ToInt64(raw);
    }

    /// <summary>WCS 种子数据的「先查后插」判定。</summary>
    private async Task<bool> WcsExistsAsync(IDbConnection conn, string table, string column, string value)
    {
        var count = await conn.ExecuteScalarAsync<object>(
            $"SELECT COUNT(1) FROM {D.Quote(table)} WHERE {D.Quote(column)} = @Value",
            new { Value = value });

        return count is not null && Convert.ToInt64(count) > 0;
    }

    /// <summary>
    /// WCS 菜单树（11 个一级分组 / 39 个功能页）。
    /// <para>
    /// 每个页面都带 <c>ResourceKey</c>（Menu.Wcs.*），语言切换时左侧菜单随之刷新；
    /// <c>WpfTypeName</c> 指向各 WCS 插件程序集里的视图类型，
    /// 由 <c>INavigationService.ResolveType</c> 跨插件 ALC 解析。
    /// </para>
    /// <para>
    /// 与其它菜单不同，这里显式 <c>IsPlugin = true</c>：菜单项确实来自插件贡献，
    /// 插件被停用后这些入口要一并隐藏，否则用户点进去只会看到空白页。
    /// </para>
    /// </summary>
    private async Task SeedWcsMenusAsync(IDbConnection conn, long adminRoleId)
    {
        var ids = new List<long>();

        // 顶层页面（不挂在分组下）
        var wcsHome = await EnsureMenuAsync(conn, 0, "首页", "Home", "Menu.Wcs.Home",
            "WhTechGP.Plugins.Wcs.Views.WcsHomeView", "ViewDashboard", 1, true);
        ids.Add(wcsHome);

        var stationMonitor = await EnsureMenuAsync(conn, 0, "站台监控", "Station Monitor", "Menu.Wcs.StationMonitor",
            "WhTechGP.Plugins.Wcs.Views.StationMonitorView", "MonitorEye", 2, true);
        ids.Add(stationMonitor);

        var locationMap = await EnsureMenuAsync(conn, 0, "库位一览", "Location Map", "Menu.Wcs.LocationMap",
            "WhTechGP.Plugins.Wcs.Views.LocationMapView", "Grid", 3, true);
        ids.Add(locationMap);

        // ---- 仓库设置（一级分组）----
        var whGroup = await EnsureMenuAsync(conn, 0, "仓库信息", "Warehouse", "Menu.Wcs.Warehouse",
            null, "Warehouse", 4, true);
        ids.Add(whGroup);

        var whInfo = await EnsureMenuAsync(conn, whGroup, "仓库设置", "Warehouse Settings", "Menu.Wcs.WarehouseInfo",
            "WhTechGP.Plugins.Wcs.Views.WarehouseInfoView", "Warehouse", 1, true);
        await EnsureMenuAsync(conn, whGroup, "楼层设置", "Floor Settings", "Menu.Wcs.Floor",
            "WhTechGP.Plugins.Wcs.Views.FloorView", "Layers", 2, true);
        var floor = await GetLastMenuIdAsync(conn, whGroup, "楼层设置");

        await EnsureMenuAsync(conn, whGroup, "库区设置", "Zone Settings", "Menu.Wcs.Zone",
            "WhTechGP.Plugins.Wcs.Views.ZoneView", "VectorSquare", 3, true);
        var zone = await GetLastMenuIdAsync(conn, whGroup, "库区设置");

        await EnsureMenuAsync(conn, whGroup, "巷道设置", "Aisle Settings", "Menu.Wcs.Aisle",
            "WhTechGP.Plugins.Wcs.Views.AisleView", "RoadVariant", 4, true);
        var aisle = await GetLastMenuIdAsync(conn, whGroup, "巷道设置");

        await EnsureMenuAsync(conn, whGroup, "库位设置", "Location Settings", "Menu.Wcs.Location",
            "WhTechGP.Plugins.Wcs.Views.LocationView", "GridLarge", 5, true);
        var location = await GetLastMenuIdAsync(conn, whGroup, "库位设置");

        await EnsureMenuAsync(conn, whGroup, "站台设置", "Station Settings", "Menu.Wcs.Station",
            "WhTechGP.Plugins.Wcs.Views.StationView", "DockWindow", 6, true);
        var station = await GetLastMenuIdAsync(conn, whGroup, "站台设置");

        ids.AddRange(new[] { whInfo, floor, zone, aisle, location, station });

        // ---- 基础信息（一级分组）----
        var basicGroup = await EnsureMenuAsync(conn, 0, "基础信息", "Basic Data", "Menu.Wcs.Basic",
            null, "DatabaseCog", 5, true);
        ids.Add(basicGroup);

        (string Name, string NameEn, string Key, string View, string Icon)[] basicPages =
        {
            ("托盘信息", "Pallets", "Menu.Wcs.Pallet", "PalletView", "PackageVariant"),
            ("托盘类型", "Pallet Types", "Menu.Wcs.PalletType", "PalletTypeView", "PackageVariantClosed"),
            ("扫码器", "Scanners", "Menu.Wcs.Scanner", "ScannerView", "BarcodeScan"),
            ("呼叫盒", "Call Boxes", "Menu.Wcs.CallBox", "CallBoxView", "BellRing"),
            ("物料信息", "Materials", "Menu.Wcs.Material", "MaterialView", "CubeOutline"),
            ("物料类型", "Material Types", "Menu.Wcs.MaterialType", "MaterialTypeView", "ShapeOutline"),
            ("策略配置", "Strategies", "Menu.Wcs.Strategy", "StrategyView", "Sitemap"),
            ("报警代码", "Alarm Codes", "Menu.Wcs.AlarmCode", "AlarmCodeView", "AlertOctagon"),
        };

        for (var i = 0; i < basicPages.Length; i++)
        {
            var p = basicPages[i];
            ids.Add(await EnsureMenuAsync(conn, basicGroup, p.Name, p.NameEn, p.Key,
                $"WhTechGP.Plugins.Wcs.Views.{p.View}", p.Icon, i + 1, true));
        }

        // ---- 任务模板（一级分组）----
        var templateGroup = await EnsureMenuAsync(conn, 0, "任务模板", "Task Templates", "Menu.Wcs.TaskTemplate",
            null, "ClipboardTextOutline", 6, true);
        ids.Add(templateGroup);

        var taskType = await EnsureMenuAsync(conn, templateGroup, "任务类型", "Task Types", "Menu.Wcs.TaskType",
            "WhTechGP.Plugins.Wcs.Views.TaskTypeView", "ClipboardList", 1, true);
        var executor = await EnsureMenuAsync(conn, templateGroup, "执行器", "Executors", "Menu.Wcs.Executor",
            "WhTechGP.Plugins.Wcs.Views.ExecutorView", "Robot", 2, true);
        ids.Add(taskType);
        ids.Add(executor);

        // ---- 任务监控（一级分组）----
        var monitorGroup = await EnsureMenuAsync(conn, 0, "任务监控", "Task Monitor", "Menu.Wcs.TaskMonitor",
            null, "ClipboardClockOutline", 7, true);
        ids.Add(monitorGroup);

        (string Name, string NameEn, string Key, string View, string Icon)[] monitorPages =
        {
            ("库位日志记录", "Location Logs", "Menu.Wcs.LocationLog", "LocationLogView", "TextBoxSearch"),
            ("站台日志", "Station Logs", "Menu.Wcs.StationLog", "StationLogView", "NoteText"),
            ("托盘记录", "Pallet Records", "Menu.Wcs.PalletRecord", "PalletRecordView", "History"),
            ("WCS任务", "WCS Tasks", "Menu.Wcs.WcsTask", "WcsTaskView", "AutoFix"),
            ("设备回传", "Device Returns", "Menu.Wcs.DeviceReturn", "DeviceReturnView", "ArrowUUpLeft"),
            ("历史任务", "Task History", "Menu.Wcs.HistoryTask", "HistoryTaskView", "ArchiveOutline"),
            ("接口记录", "Interface Records", "Menu.Wcs.InterfaceRecord", "InterfaceRecordView", "SwapHorizontal"),
        };

        for (var i = 0; i < monitorPages.Length; i++)
        {
            var p = monitorPages[i];
            ids.Add(await EnsureMenuAsync(conn, monitorGroup, p.Name, p.NameEn, p.Key,
                $"WhTechGP.Plugins.Wcs.Views.{p.View}", p.Icon, i + 1, true));
        }

        // ---- 四向车 / AGV（一级分组）----
        var carGroup = await EnsureMenuAsync(conn, 0, "四向车/AGV", "Shuttle / AGV", "Menu.Wcs.CarAgv",
            null, "Star", 8, true);
        ids.Add(carGroup);

        (string Name, string NameEn, string Key, string View, string Icon)[] carPages =
        {
            ("车型号", "Car Models", "Menu.Wcs.CarModel", "CarModelView", "CarInfo"),
            ("提升机", "Hoists", "Menu.Wcs.Hoist", "HoistView", "Elevator"),
            ("RcsCarHandle", "RcsCarHandle", "Menu.Wcs.RcsCarHandle", "RcsCarHandleView", "KeyChain"),
            ("四向车AGV", "Shuttle Cars", "Menu.Wcs.Car", "CarView", "Car"),
            ("充电桩", "Chargers", "Menu.Wcs.Charger", "ChargerView", "BatteryCharging"),
        };

        for (var i = 0; i < carPages.Length; i++)
        {
            var p = carPages[i];
            ids.Add(await EnsureMenuAsync(conn, carGroup, p.Name, p.NameEn, p.Key,
                $"WhTechGP.Plugins.Wcs.Views.{p.View}", p.Icon, i + 1, true));
        }

        // ---- 设备管理（一级分组）----
        var deviceGroup = await EnsureMenuAsync(conn, 0, "设备管理", "Devices", "Menu.Wcs.Device",
            null, "Cog", 9, true);
        ids.Add(deviceGroup);

        var deviceSetting = await EnsureMenuAsync(conn, deviceGroup, "设备设置", "Device Settings", "Menu.Wcs.DeviceSetting",
            "WhTechGP.Plugins.Wcs.Views.DeviceSettingView", "Cog", 1, true);
        var deviceProp = await EnsureMenuAsync(conn, deviceGroup, "设备属性", "Device Properties", "Menu.Wcs.DeviceProperty",
            "WhTechGP.Plugins.Wcs.Views.DevicePropertyView", "Tune", 2, true);
        ids.Add(deviceSetting);
        ids.Add(deviceProp);

        // ---- 系统管理（一级分组，WCS 版本）----
        var sysGroup = await EnsureMenuAsync(conn, 0, "系统管理", "System", "Menu.Wcs.System",
            null, "CogOutline", 10, true);
        ids.Add(sysGroup);

        // 用户 / 角色 / 菜单管理三页在本平台不于 WCS 分组内重复实现：
        //   · 角色权限、用户数据是平台级能力，宿主「系统管理」已有 Menu.RoleManagement 入口；
        //   · 用户管理视图（原 GP.Plugins.UserManagement）平台化时已从解决方案移除，
        //     若继续种这条菜单，点进去只会解析不到类型、留下一个空白页。
        // 同一套数据出现两个入口，权限判断最容易走岔，所以这里只种 WCS 自己的组织与运行数据页。

        (string Name, string NameEn, string Key, string View, string Icon)[] sysPages =
        {
            ("部门管理", "Departments", "Menu.Wcs.Department", "DepartmentView", "OfficeBuilding"),
            ("岗位管理", "Posts", "Menu.Wcs.Post", "PostView", "BadgeAccountHorizontal"),
            ("字典管理", "Dictionaries", "Menu.Wcs.Dict", "DictView", "BookOpenVariant"),
            ("参数设置", "Parameters", "Menu.Wcs.Param", "ParamView", "TuneVariant"),
            ("通知公告", "Notices", "Menu.Wcs.Notice", "NoticeView", "BullhornOutline"),
        };

        for (var i = 0; i < sysPages.Length; i++)
        {
            var p = sysPages[i];
            ids.Add(await EnsureMenuAsync(conn, sysGroup, p.Name, p.NameEn, p.Key,
                $"WhTechGP.Plugins.Wcs.Views.{p.View}", p.Icon, i + 1, true));
        }

        // ---- 日志管理（一级分组）----
        var logGroup = await EnsureMenuAsync(conn, 0, "日志管理", "Logs", "Menu.Wcs.Logs",
            null, "FileDocumentOutline", 11, true);
        ids.Add(logGroup);

        var operLog = await EnsureMenuAsync(conn, logGroup, "操作日志", "Operation Logs", "Menu.Wcs.OperLog",
            "WhTechGP.Plugins.Wcs.Views.OperLogView", "FileEditOutline", 1, true);
        var loginLog = await EnsureMenuAsync(conn, logGroup, "登录日志", "Login Logs", "Menu.Wcs.LoginLog",
            "WhTechGP.Plugins.Wcs.Views.LoginLogView", "LoginVariant", 2, true);
        ids.Add(operLog);
        ids.Add(loginLog);

        // 新装的 WCS 菜单默认全部授权给 admin 角色，避免「装好了却看不到入口」
        foreach (var menuId in ids.Where(id => id > 0))
            await EnsureRoleMenuAsync(conn, adminRoleId, menuId);
    }

    /// <summary>WMS 仓储菜单树。</summary>
    private async Task SeedWmsMenusAsync(IDbConnection conn, long adminRoleId)
    {
        var ids = new List<long>();

        var home = await EnsureMenuAsync(conn, 0, "WMS 首页", "WMS Home", "Menu.Wms.Home",
            "WhTechGP.Plugins.Wms.Views.WmsHomeView", "ViewDashboard", 1, true);
        ids.Add(home);

        // 入库 / 出库 / 移库 / 盘库（一级分组）
        var receipt = await EnsureMenuAsync(conn, 0, "入库管理", "Receipt", "Menu.Wms.Receipt",
            "WhTechGP.Plugins.Wms.Views.WmsReceiptView", "PackageDown", 2, true);
        ids.Add(receipt);

        var shipment = await EnsureMenuAsync(conn, 0, "出库管理", "Shipment", "Menu.Wms.Shipment",
            "WhTechGP.Plugins.Wms.Views.WmsShipmentView", "PackageUp", 3, true);
        ids.Add(shipment);

        var movement = await EnsureMenuAsync(conn, 0, "移库管理", "Movement", "Menu.Wms.Movement",
            "WhTechGP.Plugins.Wms.Views.WmsMovementView", "SwapHorizontal", 4, true);
        ids.Add(movement);

        var check = await EnsureMenuAsync(conn, 0, "盘库管理", "Stock Check", "Menu.Wms.Check",
            "WhTechGP.Plugins.Wms.Views.WmsCheckView", "ClipboardCheck", 5, true);
        ids.Add(check);

        // 库存管理（一级分组：库存统计 / 库存流水）
        var inventoryGroup = await EnsureMenuAsync(conn, 0, "库存管理", "Inventory", "Menu.Wms.Inventory",
            null, "Layers", 6, true);
        ids.Add(inventoryGroup);

        ids.Add(await EnsureMenuAsync(conn, inventoryGroup, "库存统计", "Inventory Statistics", "Menu.Wms.InventoryIndex",
            "WhTechGP.Plugins.Wms.Views.WmsInventoryView", "ChartBar", 1, true));
        ids.Add(await EnsureMenuAsync(conn, inventoryGroup, "库存流水", "Inventory History", "Menu.Wms.InventoryHistory",
            "WhTechGP.Plugins.Wms.Views.WmsInventoryHistoryView", "History", 2, true));

        // 基础数据（一级分组：仓库 / 商品 / 往来企业 / 商品分类 / 商品品牌）
        var mdGroup = await EnsureMenuAsync(conn, 0, "基础数据", "Master Data", "Menu.Wms.Md",
            null, "Database", 7, true);
        ids.Add(mdGroup);

        ids.Add(await EnsureMenuAsync(conn, mdGroup, "仓库管理", "Warehouses", "Menu.Wms.Warehouse",
            "WhTechGP.Plugins.Wms.Views.WmsWarehouseView", "Warehouse", 1, true));
        ids.Add(await EnsureMenuAsync(conn, mdGroup, "商品管理", "Items", "Menu.Wms.Item",
            "WhTechGP.Plugins.Wms.Views.WmsItemView", "CubeOutline", 2, true));
        ids.Add(await EnsureMenuAsync(conn, mdGroup, "往来企业", "Merchants", "Menu.Wms.Merchant",
            "WhTechGP.Plugins.Wms.Views.WmsMerchantView", "AccountTie", 3, true));
        ids.Add(await EnsureMenuAsync(conn, mdGroup, "商品分类", "Item Categories", "Menu.Wms.ItemCategory",
            "WhTechGP.Plugins.Wms.Views.WmsItemCategoryView", "ShapeOutline", 4, true));
        ids.Add(await EnsureMenuAsync(conn, mdGroup, "商品品牌", "Item Brands", "Menu.Wms.ItemBrand",
            "WhTechGP.Plugins.Wms.Views.WmsItemBrandView", "TagOutline", 5, true));

        foreach (var menuId in ids.Where(id => id > 0))
            await EnsureRoleMenuAsync(conn, adminRoleId, menuId);
    }

    /// <summary>MES 生产制造菜单树。</summary>
    private async Task SeedMesMenusAsync(IDbConnection conn, long adminRoleId)
    {
        var ids = new List<long>();

        var home = await EnsureMenuAsync(conn, 0, "MES 首页", "MES Home", "Menu.Mes.Home",
            "WhTechGP.Plugins.Mes.Views.MesHomeView", "ViewDashboard", 1, true);
        ids.Add(home);

        // 基础数据
        var mdGroup = await EnsureMenuAsync(conn, 0, "基础数据", "Master Data", "Menu.Mes.Md",
            null, "Database", 2, true);
        ids.Add(mdGroup);

        (string Name, string NameEn, string Key, string View, string Icon)[] mdPages =
        {
            ("物料产品管理", "Items", "Menu.Mes.Item", "MesItemView", "CubeOutline"),
            ("物料产品分类", "Item Types", "Menu.Mes.ItemType", "MesItemTypeView", "ShapeOutline"),
            ("计量单位", "Units", "Menu.Mes.UnitMeasure", "MesUnitMeasureView", "ScaleBalance"),
            ("客户管理", "Clients", "Menu.Mes.Client", "MesClientView", "AccountGroup"),
            ("供应商管理", "Vendors", "Menu.Mes.Vendor", "MesVendorView", "TruckOutline"),
            ("工作站设置", "Workstations", "Menu.Mes.Workstation", "MesWorkstationView", "MonitorScreenshot"),
            ("车间设置", "Workshops", "Menu.Mes.Workshop", "MesWorkshopView", "OfficeBuilding"),
            ("编码规则", "Auto Codes", "Menu.Mes.AutoCode", "MesAutoCodeView", "CodeTags"),
        };

        for (var i = 0; i < mdPages.Length; i++)
        {
            var p = mdPages[i];
            ids.Add(await EnsureMenuAsync(conn, mdGroup, p.Name, p.NameEn, p.Key,
                $"WhTechGP.Plugins.Mes.Views.{p.View}", p.Icon, i + 1, true));
        }

        // 仓库管理
        var wmGroup = await EnsureMenuAsync(conn, 0, "仓库管理", "Warehouse", "Menu.Mes.Wm",
            null, "Warehouse", 3, true);
        ids.Add(wmGroup);

        (string Name, string NameEn, string Key, string View, string Icon)[] wmPages =
        {
            ("仓库设置", "Warehouses", "Menu.Mes.Warehouse", "MesWarehouseView", "Warehouse"),
            ("库区设置", "Locations", "Menu.Mes.Location", "MesLocationView", "VectorSquare"),
            ("库位设置", "Areas", "Menu.Mes.Area", "MesAreaView", "GridLarge"),
            ("库存现有量", "Material Stock", "Menu.Mes.MaterialStock", "MesMaterialStockView", "Layers"),
            ("采购入库", "Item Receipt", "Menu.Mes.ItemReceipt", "MesItemReceiptView", "PackageDown"),
            ("到货通知", "Arrival Notice", "Menu.Mes.ArrivalNotice", "MesArrivalNoticeView", "BellOutline"),
            ("采购退货", "Return Vendor", "Menu.Mes.ReturnVendor", "MesReturnVendorView", "PackageUp"),
            ("生产领料", "Product Issue", "Menu.Mes.ProductIssue", "MesProductIssueView", "TrayArrowDown"),
            ("生产退料", "Return Issue", "Menu.Mes.ReturnIssue", "MesReturnIssueView", "TrayArrowUp"),
            ("产品入库", "Product Receipt", "Menu.Mes.ProductReceipt", "MesProductReceiptView", "PackageDown"),
            ("发货通知", "Sales Notice", "Menu.Mes.SalesNotice", "MesSalesNoticeView", "BellRing"),
            ("销售出库", "Product Sales", "Menu.Mes.ProductSales", "MesProductSalesView", "PackageUp"),
            ("销售退货", "Return Sales", "Menu.Mes.ReturnSales", "MesReturnSalesView", "PackageUp"),
            ("转移调拨", "Transfer", "Menu.Mes.Transfer", "MesTransferView", "SwapHorizontal"),
            ("装箱管理", "Packages", "Menu.Mes.Packages", "MesPackagesView", "PackageVariant"),
            ("赋能管理", "Barcode", "Menu.Mes.Barcode", "MesBarcodeView", "Barcode"),
            ("SN 码", "SN Codes", "Menu.Mes.Sn", "MesSnView", "BarcodeScan"),
            ("外协发料", "Outsource Issue", "Menu.Mes.OutsourceIssue", "MesOutsourceIssueView", "TrayArrowDown"),
            ("外协入库", "Outsource Receipt", "Menu.Mes.OutsourceReceipt", "MesOutsourceReceiptView", "PackageDown"),
            ("杂项入库", "Misc Receipt", "Menu.Mes.MiscReceipt", "MesMiscReceiptView", "PackageDown"),
            ("杂项出库", "Misc Issue", "Menu.Mes.MiscIssue", "MesMiscIssueView", "PackageUp"),
            ("盘点方案", "Stock Taking Plan", "Menu.Mes.StockTakingPlan", "MesStockTakingPlanView", "ClipboardText"),
            ("盘点任务", "Stock Taking Task", "Menu.Mes.StockTakingTask", "MesStockTakingTaskView", "ClipboardCheck"),
            ("条码配置", "Barcode Config", "Menu.Mes.BarcodeConfig", "MesBarcodeConfigView", "Barcode"),
        };

        for (var i = 0; i < wmPages.Length; i++)
        {
            var p = wmPages[i];
            ids.Add(await EnsureMenuAsync(conn, wmGroup, p.Name, p.NameEn, p.Key,
                $"WhTechGP.Plugins.Mes.Views.{p.View}", p.Icon, i + 1, true));
        }

        // 设备管理
        var dvGroup = await EnsureMenuAsync(conn, 0, "设备管理", "Devices", "Menu.Mes.Dv",
            null, "Cog", 4, true);
        ids.Add(dvGroup);

        (string Name, string NameEn, string Key, string View, string Icon)[] dvPages =
        {
            ("设备台账", "Machinery", "Menu.Mes.Machinery", "MesMachineryView", "Cog"),
            ("设备类型", "Machinery Types", "Menu.Mes.MachineryType", "MesMachineryTypeView", "ShapeOutline"),
            ("点检保养项目", "Check Subjects", "Menu.Mes.Subject", "MesSubjectView", "ClipboardList"),
            ("点检保养方案", "Check Plans", "Menu.Mes.CheckPlan", "MesCheckPlanView", "ClipboardText"),
            ("点检记录", "Check Records", "Menu.Mes.CheckRecord", "MesCheckRecordView", "NoteText"),
            ("保养记录", "Maintenance Records", "Menu.Mes.MaintenRecord", "MesMaintenRecordView", "Wrench"),
            ("维修单", "Repairs", "Menu.Mes.Repair", "MesRepairView", "HammerWrench"),
        };

        for (var i = 0; i < dvPages.Length; i++)
        {
            var p = dvPages[i];
            ids.Add(await EnsureMenuAsync(conn, dvGroup, p.Name, p.NameEn, p.Key,
                $"WhTechGP.Plugins.Mes.Views.{p.View}", p.Icon, i + 1, true));
        }

        // 工具管理
        var tmGroup = await EnsureMenuAsync(conn, 0, "工具管理", "Tools", "Menu.Mes.Tm",
            null, "Tools", 5, true);
        ids.Add(tmGroup);

        ids.Add(await EnsureMenuAsync(conn, tmGroup, "工装夹具台账", "Tools", "Menu.Mes.Tool",
            "WhTechGP.Plugins.Mes.Views.MesToolView", "Wrench", 1, true));
        ids.Add(await EnsureMenuAsync(conn, tmGroup, "工具类型设置", "Tool Types", "Menu.Mes.ToolType",
            "WhTechGP.Plugins.Mes.Views.MesToolTypeView", "ShapeOutline", 2, true));

        // 生产管理
        var proGroup = await EnsureMenuAsync(conn, 0, "生产管理", "Production", "Menu.Mes.Pro",
            null, "Factory", 6, true);
        ids.Add(proGroup);

        (string Name, string NameEn, string Key, string View, string Icon)[] proPages =
        {
            ("生产工单", "Work Orders", "Menu.Mes.WorkOrder", "MesWorkOrderView", "ClipboardText"),
            ("工序设置", "Processes", "Menu.Mes.Process", "MesProcessView", "SourceBranch"),
            ("工艺流程", "Routes", "Menu.Mes.Route", "MesRouteView", "Sitemap"),
            ("生产排产", "Production Tasks", "Menu.Mes.ProductionTask", "MesProductionTaskView", "CalendarClock"),
            ("生产报工", "Feedback", "Menu.Mes.Feedback", "MesFeedbackView", "ClipboardCheck"),
            ("工序流转", "Cards", "Menu.Mes.Card", "MesCardView", "CardMultiple"),
            ("安灯呼叫", "Andon", "Menu.Mes.Andon", "MesAndonView", "LightbulbOn"),
            ("工作记录", "Work Records", "Menu.Mes.WorkRecord", "MesWorkRecordView", "NoteText"),
        };

        for (var i = 0; i < proPages.Length; i++)
        {
            var p = proPages[i];
            ids.Add(await EnsureMenuAsync(conn, proGroup, p.Name, p.NameEn, p.Key,
                $"WhTechGP.Plugins.Mes.Views.{p.View}", p.Icon, i + 1, true));
        }

        // 质量管理
        var qcGroup = await EnsureMenuAsync(conn, 0, "质量管理", "Quality", "Menu.Mes.Qc",
            null, "ShieldCheck", 7, true);
        ids.Add(qcGroup);

        (string Name, string NameEn, string Key, string View, string Icon)[] qcPages =
        {
            ("常见缺陷", "Defects", "Menu.Mes.Defect", "MesDefectView", "AlertCircle"),
            ("检测项设置", "Indicators", "Menu.Mes.Indicator", "MesIndicatorView", "Tune"),
            ("质检方案", "QC Templates", "Menu.Mes.QcTemplate", "MesQcTemplateView", "ClipboardText"),
            ("待检任务", "Pending Inspect", "Menu.Mes.PendingInspect", "MesPendingInspectView", "ClipboardClock"),
            ("来料检验", "IQC", "Menu.Mes.Iqc", "MesIqcView", "ShieldCheck"),
            ("过程检验", "IPQC", "Menu.Mes.Ipqc", "MesIpqcView", "ShieldSearch"),
            ("退料检验", "RQC", "Menu.Mes.Rqc", "MesRqcView", "ShieldRemove"),
            ("出货检验", "OQC", "Menu.Mes.Oqc", "MesOqcView", "ShieldCheck"),
            ("批次追溯", "Batch Trace", "Menu.Mes.BatchTrace", "MesBatchTraceView", "History"),
        };

        for (var i = 0; i < qcPages.Length; i++)
        {
            var p = qcPages[i];
            ids.Add(await EnsureMenuAsync(conn, qcGroup, p.Name, p.NameEn, p.Key,
                $"WhTechGP.Plugins.Mes.Views.{p.View}", p.Icon, i + 1, true));
        }

        // 排班管理
        var calGroup = await EnsureMenuAsync(conn, 0, "排班管理", "Scheduling", "Menu.Mes.Cal",
            null, "CalendarMonth", 8, true);
        ids.Add(calGroup);

        ids.Add(await EnsureMenuAsync(conn, calGroup, "班组设置", "Teams", "Menu.Mes.Team",
            "WhTechGP.Plugins.Mes.Views.MesTeamView", "AccountGroup", 1, true));
        ids.Add(await EnsureMenuAsync(conn, calGroup, "排班计划", "Plans", "Menu.Mes.CalPlan",
            "WhTechGP.Plugins.Mes.Views.MesCalPlanView", "CalendarClock", 2, true));
        ids.Add(await EnsureMenuAsync(conn, calGroup, "节假日设置", "Holidays", "Menu.Mes.Holiday",
            "WhTechGP.Plugins.Mes.Views.MesHolidayView", "CalendarStar", 3, true));

        foreach (var menuId in ids.Where(id => id > 0))
            await EnsureRoleMenuAsync(conn, adminRoleId, menuId);
    }

    /// <summary>IoT 物联网菜单树。</summary>
    private async Task SeedIotMenusAsync(IDbConnection conn, long adminRoleId)
    {
        var ids = new List<long>();

        var home = await EnsureMenuAsync(conn, 0, "IoT 首页", "IoT Home", "Menu.Iot.Home",
            "WhTechGP.Plugins.Iot.Views.IotHomeView", "ViewDashboard", 1, true);
        ids.Add(home);

        // 设备接入
        var deviceGroup = await EnsureMenuAsync(conn, 0, "设备接入", "Device Access", "Menu.Iot.Device",
            null, "AccessPoint", 2, true);
        ids.Add(deviceGroup);

        (string Name, string NameEn, string Key, string View, string Icon)[] devicePages =
        {
            ("产品分类", "Product Categories", "Menu.Iot.ProductCategory", "IotProductCategoryView", "ShapeOutline"),
            ("产品管理", "Products", "Menu.Iot.Product", "IotProductView", "CubeOutline"),
            ("产品物模型", "Thing Models", "Menu.Iot.ThingModel", "IotThingModelView", "ChartTree"),
            ("设备分组", "Device Groups", "Menu.Iot.DeviceGroup", "IotDeviceGroupView", "AccountGroup"),
            ("设备管理", "Devices", "Menu.Iot.DeviceMgmt", "IotDeviceView", "AccessPoint"),
        };

        for (var i = 0; i < devicePages.Length; i++)
        {
            var p = devicePages[i];
            ids.Add(await EnsureMenuAsync(conn, deviceGroup, p.Name, p.NameEn, p.Key,
                $"WhTechGP.Plugins.Iot.Views.{p.View}", p.Icon, i + 1, true));
        }

        // 规则引擎
        var ruleGroup = await EnsureMenuAsync(conn, 0, "规则引擎", "Rule Engine", "Menu.Iot.Rule",
            null, "Sitemap", 3, true);
        ids.Add(ruleGroup);

        ids.Add(await EnsureMenuAsync(conn, ruleGroup, "数据桥梁", "Data Bridges", "Menu.Iot.DataBridge",
            "WhTechGP.Plugins.Iot.Views.IotDataBridgeView", "SwapHorizontal", 1, true));
        ids.Add(await EnsureMenuAsync(conn, ruleGroup, "场景联动", "Scenes", "Menu.Iot.Scene",
            "WhTechGP.Plugins.Iot.Views.IotSceneView", "LightningBolt", 2, true));

        // 运维管理
        var opsGroup = await EnsureMenuAsync(conn, 0, "运维管理", "Operations", "Menu.Iot.Operations",
            null, "Wrench", 4, true);
        ids.Add(opsGroup);

        ids.Add(await EnsureMenuAsync(conn, opsGroup, "插件管理", "Plugins", "Menu.Iot.PluginConfig",
            "WhTechGP.Plugins.Iot.Views.IotPluginConfigView", "Puzzle", 1, true));

        foreach (var menuId in ids.Where(id => id > 0))
            await EnsureRoleMenuAsync(conn, adminRoleId, menuId);
    }

    /// <summary>按父级 + 名称反查菜单 Id（种子脚本里用于收集要授权的菜单）。</summary>
    private async Task<long> GetLastMenuIdAsync(IDbConnection conn, long parentId, string name)
    {
        var raw = await conn.ExecuteScalarAsync<object>(
            $"SELECT {Top1}{D.Quote("Id")} FROM {D.Quote("menus")} " +
            $"WHERE {D.Quote("Name")} = @Name AND {D.Quote("ParentId")} = @ParentId {Limit1}",
            new { Name = name, ParentId = parentId });

        return raw is null ? 0 : Convert.ToInt64(raw);
    }

    private async Task SeedWmsDemoDataAsync(IDbConnection conn)
    {
        try
        {
            // 仓库
            (string Code, string Name)[] warehouses =
            {
                ("WH001", "深圳仓"), ("WH002", "广州仓"), ("WH003", "上海仓"),
            };
            foreach (var (code, name) in warehouses)
            {
                if (await WcsExistsAsync(conn, "wms_warehouse", "WarehouseCode", code)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wms_warehouse")} ({D.Quote("WarehouseCode")}, {D.Quote("WarehouseName")}, {D.Quote("Sort")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Code, @Name, 1, {False()}, {D.NowSql}, 'admin')",
                    new { Code = code, Name = name });
            }

            // 商品品牌
            foreach (var brand in new[] { "小米", "华为", "苹果", "三星" })
            {
                if (await WcsExistsAsync(conn, "wms_item_brand", "BrandName", brand)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wms_item_brand")} ({D.Quote("BrandCode")}, {D.Quote("BrandName")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Code, @Name, {False()}, {D.NowSql}, 'admin')",
                    new { Code = "BR-" + brand, Name = brand });
            }

            // 入库单
            for (var i = 1; i <= 5; i++)
            {
                var no = $"RK20260901000{i}";
                if (await WcsExistsAsync(conn, "wms_receipt", "ReceiptNo", no)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wms_receipt")} ({D.Quote("ReceiptNo")}, {D.Quote("ReceiptStatus")}, {D.Quote("ReceiptType")}, {D.Quote("Warehouse")}, {D.Quote("Vendor")}, {D.Quote("ReceiptDate")}, {D.Quote("Quantity")}, {D.Quote("TotalAmount")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@No, '已审核', '采购入库', '深圳仓', '苏州启明供应链有限公司', {D.NowSql}, 100, 89900, {False()}, {D.NowSql}, 'admin')",
                    new { No = no });
            }

            // 出库单
            for (var i = 1; i <= 5; i++)
            {
                var no = $"CK20260901000{i}";
                if (await WcsExistsAsync(conn, "wms_shipment", "ShipmentNo", no)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wms_shipment")} ({D.Quote("ShipmentNo")}, {D.Quote("ShipmentStatus")}, {D.Quote("ShipmentType")}, {D.Quote("Warehouse")}, {D.Quote("Client")}, {D.Quote("ShipmentDate")}, {D.Quote("Quantity")}, {D.Quote("TotalAmount")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@No, '已审核', '销售出库', '深圳仓', '深圳华强电子', {D.NowSql}, 50, 49950, {False()}, {D.NowSql}, 'admin')",
                    new { No = no });
            }

            // 库存
            (string ItemCode, string ItemName, decimal Stock)[] inventory =
            {
                ("SPU-REDMI-N13", "Redmi Note 13", 500),
                ("SPU-HUAWEI-P60", "华为 P60", 300),
                ("SPU-IPHONE-15", "iPhone 15", 200),
            };
            foreach (var (itemCode, itemName, stock) in inventory)
            {
                if (await WcsExistsAsync(conn, "wms_inventory", "ItemCode", itemCode)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("wms_inventory")} ({D.Quote("Warehouse")}, {D.Quote("ItemCode")}, {D.Quote("ItemName")}, {D.Quote("Stock")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES ('深圳仓', @ItemCode, @ItemName, @Stock, {False()}, {D.NowSql}, 'admin')",
                    new { ItemCode = itemCode, ItemName = itemName, Stock = stock });
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "WMS 演示数据写入失败（不影响启动）");
        }
    }

    private async Task SeedMesDemoDataAsync(IDbConnection conn)
    {
        try
        {
            // 物料
            (string Code, string Name)[] items =
            {
                ("ITEM001", "原料A"), ("ITEM002", "原料B"), ("ITEM003", "成品A"),
            };
            foreach (var (code, name) in items)
            {
                if (await WcsExistsAsync(conn, "mes_item", "MaterialCode", code)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("mes_item")} ({D.Quote("MaterialCode")}, {D.Quote("MaterialName")}, {D.Quote("SpecModel")}, {D.Quote("Unit")}, {D.Quote("MaterialType")}, {D.Quote("Status")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Code, @Name, '标准', '个', '物料', '启用', {False()}, {D.NowSql}, 'admin')",
                    new { Code = code, Name = name });
            }

            // 客户
            foreach (var (code, name) in new[] { ("C001", "深圳华强电子"), ("C002", "广州南方科技") })
            {
                if (await WcsExistsAsync(conn, "mes_client", "ClientCode", code)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("mes_client")} ({D.Quote("ClientCode")}, {D.Quote("ClientName")}, {D.Quote("ClientShortName")}, {D.Quote("ClientType")}, {D.Quote("Status")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Code, @Name, @Name, '客户', '启用', {False()}, {D.NowSql}, 'admin')",
                    new { Code = code, Name = name });
            }

            // 供应商
            foreach (var (code, name) in new[] { ("V001", "苏州启明供应链"), ("V002", "上海精工制造") })
            {
                if (await WcsExistsAsync(conn, "mes_vendor", "VendorCode", code)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("mes_vendor")} ({D.Quote("VendorCode")}, {D.Quote("VendorName")}, {D.Quote("VendorShortName")}, {D.Quote("VendorLevel")}, {D.Quote("Status")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Code, @Name, @Name, 'A', '启用', {False()}, {D.NowSql}, 'admin')",
                    new { Code = code, Name = name });
            }

            // 设备台账
            foreach (var (code, name) in new[] { ("M00001", "数控车床"), ("M00002", "注塑机") })
            {
                if (await WcsExistsAsync(conn, "mes_dv_machinery", "DeviceCode", code)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("mes_dv_machinery")} ({D.Quote("DeviceCode")}, {D.Quote("DeviceName")}, {D.Quote("Brand")}, {D.Quote("SpecModel")}, {D.Quote("DeviceType")}, {D.Quote("DeviceStatus")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Code, @Name, '通用', '标准', '加工设备', '运行', {False()}, {D.NowSql}, 'admin')",
                    new { Code = code, Name = name });
            }

            // 生产工单
            for (var i = 1; i <= 3; i++)
            {
                var no = $"WO20260901000{i}";
                if (await WcsExistsAsync(conn, "mes_pro_work_order", "WorkOrderCode", no)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("mes_pro_work_order")} ({D.Quote("WorkOrderCode")}, {D.Quote("WorkOrderName")}, {D.Quote("WorkOrderType")}, {D.Quote("ProductName")}, {D.Quote("Unit")}, {D.Quote("WorkOrderQty")}, {D.Quote("WorkOrderStatus")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@No, '生产工单{i}', '标准工单', '成品A', '个', 100, '已下达', {False()}, {D.NowSql}, 'admin')",
                    new { No = no });
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "MES 演示数据写入失败（不影响启动）");
        }
    }

    private async Task SeedIotDemoDataAsync(IDbConnection conn)
    {
        try
        {
            // 产品
            foreach (var (name, key) in new[] { ("智能温湿度传感器", "prod-th-sensor"), ("智能网关", "prod-gateway") })
            {
                if (await WcsExistsAsync(conn, "iot_product", "ProductKey", key)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("iot_product")} ({D.Quote("ProductName")}, {D.Quote("ProductKey")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Name, @Key, {False()}, {D.NowSql}, 'admin')",
                    new { Name = name, Key = key });
            }

            // 设备分组
            foreach (var (id, name) in new[] { ("GRP001", "车间一"), ("GRP002", "车间二") })
            {
                if (await WcsExistsAsync(conn, "iot_device_group", "GroupId", id)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("iot_device_group")} ({D.Quote("GroupId")}, {D.Quote("GroupName")}, {D.Quote("GroupStatus")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES (@Id, @Name, '启用', {False()}, {D.NowSql}, 'admin')",
                    new { Id = id, Name = name });
            }

            // 设备
            for (var i = 1; i <= 3; i++)
            {
                var name = $"传感器-{i:D3}";
                if (await WcsExistsAsync(conn, "iot_device", "DeviceName", name)) continue;
                await conn.ExecuteAsync(
                    $"INSERT INTO {D.Quote("iot_device")} ({D.Quote("ProductKey")}, {D.Quote("DeviceName")}, {D.Quote("RemarkName")}, {D.Quote("DeviceType")}, {D.Quote("DeviceStatus")}, {D.Quote("DeviceGroup")}, {D.Quote("IsDeleted")}, {D.Quote("CreatedAt")}, {D.Quote("CreatedBy")}) " +
                    $"VALUES ('prod-th-sensor', @Name, @Name, '传感器', '在线', 'GRP001', {False()}, {D.NowSql}, 'admin')",
                    new { Name = name });
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "IoT 演示数据写入失败（不影响启动）");
        }
    }
}
