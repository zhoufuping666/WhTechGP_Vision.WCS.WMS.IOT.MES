using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Iot;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Iot.ViewModels;

/// <summary>IotDevice。</summary>
public partial class IotDeviceViewModel : WcsCrudViewModel<IotDevice>
{
    public IotDeviceViewModel(
        IRepository<IotDevice> repository,
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        ILogService? logService = null,
        IWcsLookupService? lookups = null)
        : base(repository, serviceProvider, unitOfWork, languageService, logService, lookups)
    {
        Fields = new List<WcsFieldDefinition>
        {
            new WcsFieldDefinition("Id", WcsKeys.Field.Id, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(70),
            new WcsFieldDefinition("ProductKey", IotKeys.Field.ProductKey, WcsEditorKind.Text).Required().WithWidth(160),
            new WcsFieldDefinition("DeviceName", IotKeys.Field.DeviceName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("RemarkName", IotKeys.Field.RemarkName, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("DeviceType", IotKeys.Field.DeviceType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("DeviceStatus", IotKeys.Field.DeviceStatus, WcsEditorKind.Combo).WithWidth(110),
            new WcsFieldDefinition("DeviceGroup", IotKeys.Field.DeviceGroup, WcsEditorKind.Text).WithWidth(140),
        };
    }

    protected override string TitleKey => IotKeys.Page.Device;

    protected override string? OrderBy => $"{Q("DeviceName")} ASC";
}