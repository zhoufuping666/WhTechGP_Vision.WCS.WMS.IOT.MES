using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesBatchTrace。</summary>
public partial class MesBatchTraceViewModel : WcsCrudViewModel<MesBatchTrace>
{
    public MesBatchTraceViewModel(
        IRepository<MesBatchTrace> repository,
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
            new WcsFieldDefinition("BatchNo", MesKeys.Field.BatchNo, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("ProductMaterialCode", MesKeys.Field.ProductMaterialCode, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ProductMaterialName", MesKeys.Field.ProductMaterialName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Unit", MesKeys.Field.Unit, WcsEditorKind.Text).WithWidth(90),
            new WcsFieldDefinition("VendorCode", MesKeys.Field.VendorCode, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("VendorName", MesKeys.Field.VendorName, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ClientCode", MesKeys.Field.ClientCode, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ClientName", MesKeys.Field.ClientName, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("SalesOrderNo", MesKeys.Field.SalesOrderNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("PurchaseOrderNo", MesKeys.Field.PurchaseOrderNo, WcsEditorKind.Text).WithWidth(150),
        };
    }

    protected override string TitleKey => MesKeys.Page.BatchTrace;

    protected override bool CanAdd => false;
    protected override bool CanEdit => false;
    protected override bool CanDelete => false;

    protected override string? OrderBy => $"{Q("BatchNo")} ASC";
}