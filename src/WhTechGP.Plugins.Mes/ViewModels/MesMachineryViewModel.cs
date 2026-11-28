using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesMachinery。</summary>
public partial class MesMachineryViewModel : WcsCrudViewModel<MesMachinery>
{
    public MesMachineryViewModel(
        IRepository<MesMachinery> repository,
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
            new WcsFieldDefinition("DeviceCode", MesKeys.Field.DeviceCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("DeviceName", MesKeys.Field.DeviceName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("Brand", MesKeys.Field.Brand, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("DeviceType", MesKeys.Field.DeviceType, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Workshop", MesKeys.Field.Workshop, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("DeviceStatus", MesKeys.Field.DeviceStatus, WcsEditorKind.Combo).WithWidth(110),
        };
    }

    protected override string TitleKey => MesKeys.Page.Machinery;

    protected override string? OrderBy => $"{Q("DeviceCode")} ASC";
}