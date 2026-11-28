using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Iot;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Iot.ViewModels;

/// <summary>IotDataBridge。</summary>
public partial class IotDataBridgeViewModel : WcsCrudViewModel<IotDataBridge>
{
    public IotDataBridgeViewModel(
        IRepository<IotDataBridge> repository,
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
            new WcsFieldDefinition("BridgeCode", IotKeys.Field.BridgeCode, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("BridgeName", IotKeys.Field.BridgeName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("BridgeDesc", IotKeys.Field.BridgeDesc, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("BridgeStatus", IotKeys.Field.BridgeStatus, WcsEditorKind.Combo).WithWidth(110),
            new WcsFieldDefinition("BridgeDirection", IotKeys.Field.BridgeDirection, WcsEditorKind.Combo).WithWidth(130),
            new WcsFieldDefinition("BridgeType", IotKeys.Field.BridgeType, WcsEditorKind.Combo).WithWidth(130),
        };
    }

    protected override string TitleKey => IotKeys.Page.DataBridge;

    protected override string? OrderBy => $"{Q("BridgeCode")} ASC";
}