using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Iot;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Iot.ViewModels;

/// <summary>IotDeviceGroup。</summary>
public partial class IotDeviceGroupViewModel : WcsCrudViewModel<IotDeviceGroup>
{
    public IotDeviceGroupViewModel(
        IRepository<IotDeviceGroup> repository,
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
            new WcsFieldDefinition("GroupId", IotKeys.Field.GroupId, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("GroupName", IotKeys.Field.GroupName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("GroupStatus", IotKeys.Field.GroupStatus, WcsEditorKind.Combo).WithWidth(110),
            new WcsFieldDefinition("GroupDesc", IotKeys.Field.GroupDesc, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("DeviceCount", IotKeys.Field.DeviceCount, WcsEditorKind.Integer).WithWidth(110),
        };
    }

    protected override string TitleKey => IotKeys.Page.DeviceGroup;

    protected override string? OrderBy => $"{Q("GroupId")} ASC";
}