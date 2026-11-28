namespace WhTechGP.Plugins.Iot;

/// <summary>
/// IoT 物联网模块的资源键常量。
/// 通用字段（编码/名称/状态/备注/审计）复用 <see cref="WhTechGP.Plugins.Wcs.Common.WcsKeys"/>。
/// <para>键名规范：<c>Iot.F.*</c> = 字段标签，<c>Iot.P.*</c> = 页面标题，<c>Iot.D.*</c> = 看板标签。</para>
/// </summary>
public static class IotKeys
{
    public static class Page
    {
        public const string Home = "Iot.P.Home";
        public const string DataBridge = "Iot.P.DataBridge";
        public const string Device = "Iot.P.Device";
        public const string DeviceGroup = "Iot.P.DeviceGroup";
        public const string PluginConfig = "Iot.P.PluginConfig";
        public const string Product = "Iot.P.Product";
        public const string ProductCategory = "Iot.P.ProductCategory";
        public const string Scene = "Iot.P.Scene";
        public const string ThingModel = "Iot.P.ThingModel";
    }

    public static class Field
    {
        public const string BridgeCode = "Iot.F.BridgeCode";
        public const string BridgeDesc = "Iot.F.BridgeDesc";
        public const string BridgeDirection = "Iot.F.BridgeDirection";
        public const string BridgeName = "Iot.F.BridgeName";
        public const string BridgeStatus = "Iot.F.BridgeStatus";
        public const string BridgeType = "Iot.F.BridgeType";
        public const string CategoryCode = "Iot.F.CategoryCode";
        public const string DataDefinition = "Iot.F.DataDefinition";
        public const string DataType = "Iot.F.DataType";
        public const string Description = "Iot.F.Description";
        public const string DeviceCount = "Iot.F.DeviceCount";
        public const string DeviceGroup = "Iot.F.DeviceGroup";
        public const string DeviceName = "Iot.F.DeviceName";
        public const string DeviceStatus = "Iot.F.DeviceStatus";
        public const string DeviceType = "Iot.F.DeviceType";
        public const string FunctionName = "Iot.F.FunctionName";
        public const string FunctionType = "Iot.F.FunctionType";
        public const string GroupDesc = "Iot.F.GroupDesc";
        public const string GroupId = "Iot.F.GroupId";
        public const string GroupName = "Iot.F.GroupName";
        public const string GroupStatus = "Iot.F.GroupStatus";
        public const string Identifier = "Iot.F.Identifier";
        public const string Name = "Iot.F.Name";
        public const string PluginName = "Iot.F.PluginName";
        public const string ProductKey = "Iot.F.ProductKey";
        public const string ProductName = "Iot.F.ProductName";
        public const string RemarkName = "Iot.F.RemarkName";
        public const string SceneName = "Iot.F.SceneName";
        public const string Status = "Iot.F.Status";
    }

    public static class Dashboard
    {
        public const string ProductCount = "Iot.D.ProductCount";
        public const string DeviceCount = "Iot.D.DeviceCount";
        public const string DeviceGroupCount = "Iot.D.DeviceGroupCount";
        public const string SceneCount = "Iot.D.SceneCount";
    }
}