using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesWarehouse。</summary>
public partial class MesWarehouseViewModel : WcsCrudViewModel<MesWarehouse>
{
    public MesWarehouseViewModel(
        IRepository<MesWarehouse> repository,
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
            new WcsFieldDefinition("WarehouseCode", MesKeys.Field.WarehouseCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("WarehouseName", MesKeys.Field.WarehouseName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("WarehouseAddress", MesKeys.Field.WarehouseAddress, WcsEditorKind.Text).WithWidth(160),
            new WcsFieldDefinition("AreaSize", MesKeys.Field.AreaSize, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Manager", MesKeys.Field.Manager, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("Frozen", MesKeys.Field.Frozen, WcsEditorKind.Boolean).WithWidth(90),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.Warehouse;

    protected override string? OrderBy => $"{Q("WarehouseCode")} ASC";
}