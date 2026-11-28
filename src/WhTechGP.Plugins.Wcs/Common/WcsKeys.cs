namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>
/// WCS 通用文案的资源键常量。
/// <para>
/// 为什么用常量而不是直接写字符串：这些键在 8 份 resx 与 39 个页面的 XAML/VM 里反复出现，
/// 写错一个字母就会在界面上显示成「Key: Wcs.F.Code」这种裸键名。
/// 常量能在编译期挡住这类错误。
/// </para>
/// <para>
/// 键名规范：<c>Wcs.F.*</c> = 字段标签，<c>Wcs.A.*</c> = 动作按钮，<c>Wcs.P.*</c> = 页面标题，
/// <c>Wcs.M.*</c> = 提示语，<c>Wcs.V.*</c> = 枚举取值（状态、类型等）。
/// </para>
/// </summary>
public static class WcsKeys
{
    // ---------------------------------------------------------------- 动作按钮
    public static class Action
    {
        public const string Add = "Wcs.A.Add";
        public const string Edit = "Wcs.A.Edit";
        public const string Delete = "Wcs.A.Delete";
        public const string Search = "Wcs.A.Search";
        public const string Reset = "Wcs.A.Reset";
        public const string Export = "Wcs.A.Export";
        public const string Import = "Wcs.A.Import";
        public const string CopyNew = "Wcs.A.CopyNew";
        public const string Log = "Wcs.A.Log";
        public const string Detail = "Wcs.A.Detail";
        public const string RefreshCache = "Wcs.A.RefreshCache";
        public const string FlowDesign = "Wcs.A.FlowDesign";
        public const string BatchAddStacker = "Wcs.A.BatchAddStacker";
        public const string BatchAddFourWay = "Wcs.A.BatchAddFourWay";
        public const string BatchWrite = "Wcs.A.BatchWrite";
        public const string BatchRead = "Wcs.A.BatchRead";
        public const string AddGroup = "Wcs.A.AddGroup";
        public const string DeleteGroup = "Wcs.A.DeleteGroup";
        public const string Save = "Wcs.A.Save";
        public const string Cancel = "Wcs.A.Cancel";
        public const string Clear = "Wcs.A.Clear";
        public const string Unlock = "Wcs.A.Unlock";
        public const string Resend = "Wcs.A.Resend";
        public const string MovePosition = "Wcs.A.MovePosition";
        public const string Restore = "Wcs.A.Restore";
        public const string ExpandAll = "Wcs.A.ExpandAll";
        public const string CollapseAll = "Wcs.A.CollapseAll";
        public const string SelectFile = "Wcs.A.SelectFile";
        public const string DownloadTemplate = "Wcs.A.DownloadTemplate";
        public const string StartImport = "Wcs.A.StartImport";

        /// <summary>批量删除（工具栏红色按钮）。</summary>
        public const string BatchDelete = "Wcs.A.BatchDelete";

        /// <summary>表格最右列的列头「操作」。</summary>
        public const string Operate = "Wcs.A.Operate";

        /// <summary>工具栏右侧的「更多」下拉。</summary>
        public const string More = "Wcs.A.More";

        /// <summary>查询表单的展开 / 折叠。</summary>
        public const string ToggleQuery = "Wcs.A.ToggleQuery";
    }

    // ---------------------------------------------------------------- 通用字段标签
    public static class Field
    {
        public const string Id = "Wcs.F.Id";
        public const string Code = "Wcs.F.Code";
        public const string Name = "Wcs.F.Name";
        public const string Type = "Wcs.F.Type";
        public const string Warehouse = "Wcs.F.Warehouse";
        public const string WarehouseCode = "Wcs.F.WarehouseCode";
        public const string WarehouseName = "Wcs.F.WarehouseName";
        public const string Zone = "Wcs.F.Zone";
        public const string ZoneCode = "Wcs.F.ZoneCode";
        public const string ZoneName = "Wcs.F.ZoneName";
        public const string Aisle = "Wcs.F.Aisle";
        public const string AisleCode = "Wcs.F.AisleCode";
        public const string AisleName = "Wcs.F.AisleName";
        public const string Station = "Wcs.F.Station";
        public const string StationCode = "Wcs.F.StationCode";
        public const string Location = "Wcs.F.Location";
        public const string LocationCode = "Wcs.F.LocationCode";
        public const string LocationId = "Wcs.F.LocationId";
        public const string Device = "Wcs.F.Device";
        public const string DeviceCode = "Wcs.F.DeviceCode";
        public const string DeviceName = "Wcs.F.DeviceName";
        public const string DeviceType = "Wcs.F.DeviceType";
        public const string StockStatus = "Wcs.F.StockStatus";
        public const string TaskStatus = "Wcs.F.TaskStatus";
        public const string Disabled = "Wcs.F.Disabled";
        public const string IsDeleted = "Wcs.F.IsDeleted";
        public const string CreatedBy = "Wcs.F.CreatedBy";
        public const string UpdatedBy = "Wcs.F.UpdatedBy";
        public const string CreatedAt = "Wcs.F.CreatedAt";
        public const string UpdatedAt = "Wcs.F.UpdatedAt";
        public const string Remark = "Wcs.F.Remark";
        public const string Content = "Wcs.F.Content";
        public const string Status = "Wcs.F.Status";
        public const string Sort = "Wcs.F.Sort";
        public const string Group = "Wcs.F.Group";
        public const string GroupId = "Wcs.F.GroupId";
        public const string GroupName = "Wcs.F.GroupName";
        public const string ParentId = "Wcs.F.ParentId";
        public const string ParentName = "Wcs.F.ParentName";
        public const string Priority = "Wcs.F.Priority";
        public const string Direction = "Wcs.F.Direction";
        public const string Length = "Wcs.F.Length";
        public const string Value = "Wcs.F.Value";
        public const string KeyName = "Wcs.F.KeyName";
        public const string KeyValue = "Wcs.F.KeyValue";
        public const string BuiltIn = "Wcs.F.BuiltIn";
        public const string Online = "Wcs.F.Online";
        public const string RunStatus = "Wcs.F.RunStatus";
        public const string Protocol = "Wcs.F.Protocol";
        public const string S7Type = "Wcs.F.S7Type";
        public const string Host = "Wcs.F.Host";
        public const string Port = "Wcs.F.Port";
        public const string Ip = "Wcs.F.Ip";
        public const string Address = "Wcs.F.Address";
        public const string Address1 = "Wcs.F.Address1";
        public const string Address2 = "Wcs.F.Address2";
        public const string Address3 = "Wcs.F.Address3";
        public const string PlcIp = "Wcs.F.PlcIp";
        public const string X = "Wcs.F.X";
        public const string Y = "Wcs.F.Y";
        public const string Z = "Wcs.F.Z";
        public const string UseFrequency = "Wcs.F.UseFrequency";
        public const string UpperCode = "Wcs.F.UpperCode";
        public const string LowerCode = "Wcs.F.LowerCode";
        public const string PreLocation = "Wcs.F.PreLocation";
        public const string Width = "Wcs.F.Width";
        public const string AisleAssign = "Wcs.F.AisleAssign";
        public const string FloorZ = "Wcs.F.FloorZ";
        public const string MaxRows = "Wcs.F.MaxRows";
        public const string MaxColumns = "Wcs.F.MaxColumns";
        public const string FloorArea = "Wcs.F.FloorArea";
        public const string PutawayStrategy = "Wcs.F.PutawayStrategy";
        public const string TestMode = "Wcs.F.TestMode";
        public const string BasePath = "Wcs.F.BasePath";
        public const string OrderNo = "Wcs.F.OrderNo";
        public const string Enabled = "Wcs.F.Enabled";
        public const string Locked = "Wcs.F.Locked";
        public const string Weight = "Wcs.F.Weight";
        public const string Capacity = "Wcs.F.Capacity";
        public const string Specification = "Wcs.F.Specification";
        public const string Model = "Wcs.F.Model";
        public const string Brand = "Wcs.F.Brand";
        public const string MaxSpeed = "Wcs.F.MaxSpeed";
        public const string LoadCapacity = "Wcs.F.LoadCapacity";
        public const string MinChargePower = "Wcs.F.MinChargePower";
        public const string IdleChargePower = "Wcs.F.IdleChargePower";
        public const string Battery = "Wcs.F.Battery";
        public const string Charging = "Wcs.F.Charging";
        public const string LoadStatus = "Wcs.F.LoadStatus";
        public const string CurrentPosition = "Wcs.F.CurrentPosition";
        public const string TargetPosition = "Wcs.F.TargetPosition";
        public const string CurrentStatus = "Wcs.F.CurrentStatus";
        public const string CurrentFloor = "Wcs.F.CurrentFloor";
        public const string TargetFloor = "Wcs.F.TargetFloor";
        public const string RunDirection = "Wcs.F.RunDirection";
        public const string CurrentTaskId = "Wcs.F.CurrentTaskId";
        public const string TotalRunHours = "Wcs.F.TotalRunHours";
        public const string PositionId = "Wcs.F.PositionId";
        public const string CarType = "Wcs.F.CarType";
        public const string CurrentCar = "Wcs.F.CurrentCar";
        public const string DockPosition = "Wcs.F.DockPosition";
        public const string DevicePosition = "Wcs.F.DevicePosition";
        public const string DeviceModel = "Wcs.F.DeviceModel";
        public const string CarCode = "Wcs.F.CarCode";
        public const string HandleValue = "Wcs.F.HandleValue";
        public const string TaskNo = "Wcs.F.TaskNo";
        public const string WmsTaskNo = "Wcs.F.WmsTaskNo";
        public const string TaskType = "Wcs.F.TaskType";
        public const string TaskTypeCode = "Wcs.F.TaskTypeCode";
        public const string PalletCode = "Wcs.F.PalletCode";
        public const string PalletType = "Wcs.F.PalletType";
        public const string PalletStatus = "Wcs.F.PalletStatus";
        public const string HasGoods = "Wcs.F.HasGoods";
        public const string ParentPallet = "Wcs.F.ParentPallet";
        public const string FromLocation = "Wcs.F.FromLocation";
        public const string ToLocation = "Wcs.F.ToLocation";
        public const string TransportInfo = "Wcs.F.TransportInfo";
        public const string Vehicle = "Wcs.F.Vehicle";
        public const string FinishedAt = "Wcs.F.FinishedAt";
        public const string DeviceTaskCode = "Wcs.F.DeviceTaskCode";
        public const string ReturnType = "Wcs.F.ReturnType";
        public const string ReturnTime = "Wcs.F.ReturnTime";
        public const string PayloadData = "Wcs.F.PayloadData";
        public const string InterfaceName = "Wcs.F.InterfaceName";
        public const string InterfacePath = "Wcs.F.InterfacePath";
        public const string Sender = "Wcs.F.Sender";
        public const string Receiver = "Wcs.F.Receiver";
        public const string SendTime = "Wcs.F.SendTime";
        public const string EndTime = "Wcs.F.EndTime";
        public const string SendCount = "Wcs.F.SendCount";
        public const string SendStatus = "Wcs.F.SendStatus";
        public const string SendResult = "Wcs.F.SendResult";
        public const string RequestBody = "Wcs.F.RequestBody";
        public const string ResponseBody = "Wcs.F.ResponseBody";
        public const string InterfaceInfo = "Wcs.F.InterfaceInfo";
        public const string ClassName = "Wcs.F.ClassName";
        public const string MethodName = "Wcs.F.MethodName";
        public const string ExecutorType = "Wcs.F.ExecutorType";
        public const string Executor = "Wcs.F.Executor";
        public const string Handler = "Wcs.F.Handler";
        public const string ExecCommand = "Wcs.F.ExecCommand";
        public const string HandleStatus = "Wcs.F.HandleStatus";
        public const string RequestDestination = "Wcs.F.RequestDestination";
        public const string ScanValue = "Wcs.F.ScanValue";
        public const string AlarmCode = "Wcs.F.AlarmCode";
        public const string AlarmContent = "Wcs.F.AlarmContent";
        public const string StrategyCode = "Wcs.F.StrategyCode";
        public const string MatchAbc = "Wcs.F.MatchAbc";
        public const string AisleStrategy = "Wcs.F.AisleStrategy";
        public const string XStrategy = "Wcs.F.XStrategy";
        public const string YStrategy = "Wcs.F.YStrategy";
        public const string ZStrategy = "Wcs.F.ZStrategy";
        public const string DictName = "Wcs.F.DictName";
        public const string DictTypeCode = "Wcs.F.DictTypeCode";
        public const string DictLabel = "Wcs.F.DictLabel";
        public const string DictValue = "Wcs.F.DictValue";
        public const string ListClass = "Wcs.F.ListClass";
        /// <summary>「字典数据」区块标题（字典管理下方明细区）。</summary>
        public const string DictData = "Wcs.F.DictData";
        public const string NoticeTitle = "Wcs.F.NoticeTitle";
        public const string NoticeType = "Wcs.F.NoticeType";
        public const string NoticeContent = "Wcs.F.NoticeContent";
        public const string OperatorName = "Wcs.F.OperatorName";
        public const string UserName = "Wcs.F.UserName";
        public const string LoginIp = "Wcs.F.LoginIp";
        public const string LoginLocation = "Wcs.F.LoginLocation";
        public const string Browser = "Wcs.F.Browser";
        public const string Os = "Wcs.F.Os";
        public const string LoginStatus = "Wcs.F.LoginStatus";
        public const string LoginTime = "Wcs.F.LoginTime";
        public const string Message = "Wcs.F.Message";
        public const string Module = "Wcs.F.Module";
        public const string OperType = "Wcs.F.OperType";
        public const string OperIp = "Wcs.F.OperIp";
        public const string OperStatus = "Wcs.F.OperStatus";
        public const string OperTime = "Wcs.F.OperTime";
        public const string Sequence = "Wcs.F.Sequence";
        public const string Ancestors = "Wcs.F.Ancestors";
        public const string PostCode = "Wcs.F.PostCode";
        public const string PalletWeight = "Wcs.F.PalletWeight";
        public const string PalletLength = "Wcs.F.PalletLength";
        public const string PalletWidth = "Wcs.F.PalletWidth";
        public const string PalletHeight = "Wcs.F.PalletHeight";
        public const string ReadValue = "Wcs.F.ReadValue";
        public const string ReadTime = "Wcs.F.ReadTime";
        public const string WriteValue = "Wcs.F.WriteValue";
        public const string WriteTime = "Wcs.F.WriteTime";
        public const string S7DataType = "Wcs.F.S7DataType";
        public const string ModbusDataType = "Wcs.F.ModbusDataType";
        public const string PlcDataType = "Wcs.F.PlcDataType";
        public const string JavaDataType = "Wcs.F.JavaDataType";
        public const string LocationType = "Wcs.F.LocationType";
        public const string Material = "Wcs.F.Material";
        public const string MaterialCode = "Wcs.F.MaterialCode";
        public const string MaterialType = "Wcs.F.MaterialType";
        public const string MaterialTypeCode = "Wcs.F.MaterialTypeCode";
        public const string PalletTypeName = "Wcs.F.PalletTypeName";
        public const string CodeFormat = "Wcs.F.CodeFormat";
        public const string ColorTag = "Wcs.F.ColorTag";
    }

    // ---------------------------------------------------------------- 状态 / 枚举取值
    public static class Value
    {
        public const string None = "Wcs.V.None";
        public const string Has = "Wcs.V.Has";
        public const string Yes = "Wcs.V.Yes";
        public const string No = "Wcs.V.No";
        public const string BuiltIn = "Wcs.V.BuiltIn";
        public const string Custom = "Wcs.V.Custom";
        public const string Auto = "Wcs.V.Auto";
        public const string Manual = "Wcs.V.Manual";
        public const string Idle = "Wcs.V.Idle";
        public const string Running = "Wcs.V.Running";
        public const string Fault = "Wcs.V.Fault";
        public const string Offline = "Wcs.V.Offline";
        public const string Pending = "Wcs.V.Pending";
        public const string Executing = "Wcs.V.Executing";
        public const string Completed = "Wcs.V.Completed";
        public const string Exception = "Wcs.V.Exception";
        public const string Cancelled = "Wcs.V.Cancelled";
        public const string Success = "Wcs.V.Success";
        public const string Failed = "Wcs.V.Failed";
        public const string InStock = "Wcs.V.InStock";
        public const string OutStock = "Wcs.V.OutStock";
        public const string Locked = "Wcs.V.Locked";
        public const string Empty = "Wcs.V.Empty";
        public const string Full = "Wcs.V.Full";
        public const string Charging = "Wcs.V.Charging";
        public const string NotCharging = "Wcs.V.NotCharging";
        public const string Up = "Wcs.V.Up";
        public const string Down = "Wcs.V.Down";
        public const string Stop = "Wcs.V.Stop";
        public const string Enabled = "Wcs.V.Enabled";
        public const string Disabled = "Wcs.V.Disabled";
        public const string NotProcessed = "Wcs.V.NotProcessed";
        public const string Processed = "Wcs.V.Processed";
        public const string ReadOnly = "Wcs.V.ReadOnly";
        public const string WriteOnly = "Wcs.V.WriteOnly";
        public const string ReadWrite = "Wcs.V.ReadWrite";
        public const string Stacker = "Wcs.V.Stacker";
        public const string FourWay = "Wcs.V.FourWay";
        public const string Maintenance = "Wcs.V.Maintenance";
        public const string Notice = "Wcs.V.Notice";
        public const string Announcement = "Wcs.V.Announcement";
        public const string FrequencyA = "Wcs.V.FrequencyA";
        public const string FrequencyB = "Wcs.V.FrequencyB";
        public const string FrequencyC = "Wcs.V.FrequencyC";
        public const string StyleDefault = "Wcs.V.StyleDefault";
        public const string StylePrimary = "Wcs.V.StylePrimary";
        public const string StyleSuccess = "Wcs.V.StyleSuccess";
        public const string StyleWarning = "Wcs.V.StyleWarning";
        public const string StyleDanger = "Wcs.V.StyleDanger";

        // ---- 业务单据状态 / 类型（WMS / MES 共用）----
        // 这批常量是为了修「下拉选项不随语言切换」：字段定义写成
        //   .WithOption("待审核", "待审核")            ← 两参，选项文字永远中文
        // 应该带上资源键：
        //   .WithOption("待审核", "待审核", Value.PendingReview)
        public const string PendingReview = "Wcs.V.PendingReview";
        public const string Reviewed = "Wcs.V.Reviewed";
        public const string PurchaseIn = "Wcs.V.PurchaseIn";
        public const string ReturnIn = "Wcs.V.ReturnIn";
        public const string OtherIn = "Wcs.V.OtherIn";
        public const string SalesOut = "Wcs.V.SalesOut";
        public const string IssueOut = "Wcs.V.IssueOut";
        public const string OtherOut = "Wcs.V.OtherOut";
        public const string Supplier = "Wcs.V.Supplier";
        public const string Customer = "Wcs.V.Customer";
        public const string Both = "Wcs.V.Both";
    }

    // ---------------------------------------------------------------- 提示语
    public static class Message
    {
        public const string Loading = "Wcs.M.Loading";
        public const string StatusReady = "Wcs.M.Ready";
        public const string LoadFailed = "Wcs.M.LoadFailed";
        public const string SaveFailed = "Wcs.M.SaveFailed";
        public const string Saved = "Wcs.M.Saved";
        public const string Added = "Wcs.M.Added";
        public const string Updated = "Wcs.M.Updated";
        public const string Deleted = "Wcs.M.Deleted";
        public const string DeleteFailed = "Wcs.M.DeleteFailed";
        public const string DeleteConfirmTitle = "Wcs.M.DeleteConfirmTitle";
        public const string DeleteConfirmBody = "Wcs.M.DeleteConfirmBody";
        public const string SelectFirst = "Wcs.M.SelectFirst";
        public const string SelectSingle = "Wcs.M.SelectSingle";
        public const string RequiredMissing = "Wcs.M.RequiredMissing";
        public const string DuplicateCode = "Wcs.M.DuplicateCode";
        public const string NoData = "Wcs.M.NoData";
        public const string CountFormat = "Wcs.M.CountFormat";
        public const string PageFormat = "Wcs.M.PageFormat";
        public const string BatchResultFormat = "Wcs.M.BatchResultFormat";
        public const string ExportDone = "Wcs.M.ExportDone";
        public const string ExportFailed = "Wcs.M.ExportFailed";
        public const string ImportDone = "Wcs.M.ImportDone";
        public const string ImportFailed = "Wcs.M.ImportFailed";
        public const string ImportHint = "Wcs.M.ImportHint";
        public const string ImportFormatError = "Wcs.M.ImportFormatError";
        public const string CacheRefreshed = "Wcs.M.CacheRefreshed";
        public const string BuiltInNotDeletable = "Wcs.M.BuiltInNotDeletable";
        public const string DetailTitle = "Wcs.M.DetailTitle";
        public const string AddTitleFormat = "Wcs.M.AddTitleFormat";
        public const string EditTitleFormat = "Wcs.M.EditTitleFormat";
        public const string LogTitle = "Wcs.M.LogTitle";
        public const string SearchHint = "Wcs.M.SearchHint";
        public const string FilterWarehouse = "Wcs.M.FilterWarehouse";
        public const string PageSizeFormat = "Wcs.M.PageSizeFormat";
        public const string ResendDone = "Wcs.M.ResendDone";
        public const string UnlockDone = "Wcs.M.UnlockDone";
        public const string ClearConfirmTitle = "Wcs.M.ClearConfirmTitle";
        public const string ClearConfirmBody = "Wcs.M.ClearConfirmBody";
        public const string Cleared = "Wcs.M.Cleared";
        public const string BuiltInCreateConfirm = "Wcs.M.BuiltInCreateConfirm";
        public const string AllGroups = "Wcs.M.AllGroups";
        public const string GroupNotEmpty = "Wcs.M.GroupNotEmpty";
        public const string NameRequired = "Wcs.M.NameRequired";
        public const string TaskTypeQuickHint = "Wcs.M.TaskTypeQuickHint";
        public const string BatchRangeHint = "Wcs.M.BatchRangeHint";
        public const string BatchPreviewFormat = "Wcs.M.BatchPreviewFormat";
        /// <summary>看板刷新提示（{0} = 时间）。首页看板不应复用列表的「共 N 条记录」文案。</summary>
        public const string DashboardRefreshed = "Wcs.M.DashboardRefreshed";
        public const string BatchTooMany = "Wcs.M.BatchTooMany";
        public const string RangeInvalid = "Wcs.M.RangeInvalid";
        public const string FlowDesignReadOnly = "Wcs.M.FlowDesignReadOnly";
        public const string ResendNoPath = "Wcs.M.ResendNoPath";
        public const string ResendQueued = "Wcs.M.ResendQueued";
        public const string PalletFilterHint = "Wcs.M.PalletFilterHint";
        public const string MovePositionConfirm = "Wcs.M.MovePositionConfirm";
        public const string MovePositionWarning = "Wcs.M.MovePositionWarning";
        public const string OriginalPosition = "Wcs.M.OriginalPosition";
        public const string AllDirections = "Wcs.M.AllDirections";
        public const string BatchWriteNone = "Wcs.M.BatchWriteNone";
        public const string BatchWriteConfirm = "Wcs.M.BatchWriteConfirm";
        public const string BatchWriteDone = "Wcs.M.BatchWriteDone";
        public const string BatchReadDone = "Wcs.M.BatchReadDone";

        /// <summary>批量删除：一条都没勾选。</summary>
        public const string BatchDeleteNone = "Wcs.M.BatchDeleteNone";

        /// <summary>批量删除：确认文案（带条数占位符）。</summary>
        public const string BatchDeleteConfirm = "Wcs.M.BatchDeleteConfirm";

        /// <summary>批量删除：完成文案（带条数占位符）。</summary>
        public const string BatchDeleted = "Wcs.M.BatchDeleted";
        public const string RootNode = "Wcs.M.RootNode";
        public const string DictDataTitle = "Wcs.M.DictDataTitle";
        /// <summary>字典明细区右上角的操作提示。</summary>
        public const string DictDataHint = "Wcs.M.DictDataHint";
        public const string NotLocked = "Wcs.M.NotLocked";
        public const string UnlockedBy = "Wcs.M.UnlockedBy";
    }

    // ---------------------------------------------------------------- 页面标题
    public static class Page
    {
        public const string Home = "Wcs.P.Home";
        public const string StationMonitor = "Wcs.P.StationMonitor";
        public const string LocationMap = "Wcs.P.LocationMap";
        public const string WarehouseInfo = "Wcs.P.WarehouseInfo";
        public const string Floor = "Wcs.P.Floor";
        public const string Zone = "Wcs.P.Zone";
        public const string Aisle = "Wcs.P.Aisle";
        public const string Location = "Wcs.P.Location";
        public const string Station = "Wcs.P.Station";
        public const string Pallet = "Wcs.P.Pallet";
        public const string PalletType = "Wcs.P.PalletType";
        public const string Scanner = "Wcs.P.Scanner";
        public const string CallBox = "Wcs.P.CallBox";
        public const string Material = "Wcs.P.Material";
        public const string MaterialType = "Wcs.P.MaterialType";
        public const string Strategy = "Wcs.P.Strategy";
        public const string AlarmCode = "Wcs.P.AlarmCode";
        public const string TaskType = "Wcs.P.TaskType";
        public const string Executor = "Wcs.P.Executor";
        public const string LocationLog = "Wcs.P.LocationLog";
        public const string StationLog = "Wcs.P.StationLog";
        public const string PalletRecord = "Wcs.P.PalletRecord";
        public const string WcsTask = "Wcs.P.WcsTask";
        public const string DeviceReturn = "Wcs.P.DeviceReturn";
        public const string HistoryTask = "Wcs.P.HistoryTask";
        public const string InterfaceRecord = "Wcs.P.InterfaceRecord";
        public const string CarModel = "Wcs.P.CarModel";
        public const string Hoist = "Wcs.P.Hoist";
        public const string RcsCarHandle = "Wcs.P.RcsCarHandle";
        public const string Car = "Wcs.P.Car";
        public const string Charger = "Wcs.P.Charger";
        public const string DeviceSetting = "Wcs.P.DeviceSetting";
        public const string DeviceProperty = "Wcs.P.DeviceProperty";
        public const string User = "Wcs.P.User";
        public const string Role = "Wcs.P.Role";
        public const string Menu = "Wcs.P.Menu";
        public const string Department = "Wcs.P.Department";
        public const string Post = "Wcs.P.Post";
        public const string Dict = "Wcs.P.Dict";
        public const string Param = "Wcs.P.Param";
        public const string Notice = "Wcs.P.Notice";
        public const string OperLog = "Wcs.P.OperLog";
        public const string LoginLog = "Wcs.P.LoginLog";
        public const string TaskTypeQuickAdd = "Wcs.P.TaskTypeQuickAdd";
        public const string ExecutorGroups = "Wcs.P.ExecutorGroups";
    }
}
