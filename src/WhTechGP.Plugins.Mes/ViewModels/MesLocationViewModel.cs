using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesLocation。</summary>
public partial class MesLocationViewModel : WcsCrudViewModel<MesLocation>
{
    public MesLocationViewModel(
        IRepository<MesLocation> repository,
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
            new WcsFieldDefinition("AreaCode", MesKeys.Field.AreaCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("AreaName", MesKeys.Field.AreaName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("WarehouseCode", MesKeys.Field.WarehouseCode, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("AreaSize", MesKeys.Field.AreaSize, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Frozen", MesKeys.Field.Frozen, WcsEditorKind.Boolean).WithWidth(90),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.Location;

    protected override string? OrderBy => $"{Q("AreaCode")} ASC";
}