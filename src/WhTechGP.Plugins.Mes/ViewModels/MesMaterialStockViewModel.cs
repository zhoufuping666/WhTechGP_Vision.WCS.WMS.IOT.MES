using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesMaterialStock。</summary>
public partial class MesMaterialStockViewModel : WcsCrudViewModel<MesMaterialStock>
{
    public MesMaterialStockViewModel(
        IRepository<MesMaterialStock> repository,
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
            new WcsFieldDefinition("MaterialCode", MesKeys.Field.MaterialCode, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("MaterialName", MesKeys.Field.MaterialName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("StockQty", MesKeys.Field.StockQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Unit", MesKeys.Field.Unit, WcsEditorKind.Text).WithWidth(90),
            new WcsFieldDefinition("BatchNo", MesKeys.Field.BatchNo, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Warehouse", MesKeys.Field.Warehouse, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("Area", MesKeys.Field.Area, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("Location", MesKeys.Field.Location, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("StockInDate", MesKeys.Field.StockInDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Frozen", MesKeys.Field.Frozen, WcsEditorKind.Boolean).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.MaterialStock;

    protected override bool CanAdd => false;
    protected override bool CanEdit => false;
    protected override bool CanDelete => false;

    protected override string? OrderBy => $"{Q("MaterialCode")} ASC";
}