using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesIqc。</summary>
public partial class MesIqcViewModel : WcsCrudViewModel<MesIqc>
{
    public MesIqcViewModel(
        IRepository<MesIqc> repository,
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
            new WcsFieldDefinition("IqcNo", MesKeys.Field.IqcNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("IqcName", MesKeys.Field.IqcName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("VendorShortName", MesKeys.Field.VendorShortName, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("VendorBatchNo", MesKeys.Field.VendorBatchNo, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("ProductMaterialCode", MesKeys.Field.ProductMaterialCode, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ProductMaterialName", MesKeys.Field.ProductMaterialName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("ReceiveQty", MesKeys.Field.ReceiveQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("CheckQty", MesKeys.Field.CheckQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("UnqualifiedQty", MesKeys.Field.UnqualifiedQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("CheckResult", MesKeys.Field.CheckResult, WcsEditorKind.Combo).WithWidth(110),
            new WcsFieldDefinition("IncomingDate", MesKeys.Field.IncomingDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("CheckDate", MesKeys.Field.CheckDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("CheckBy", MesKeys.Field.CheckBy, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.Iqc;

    protected override string? OrderBy => $"{Q("IqcNo")} ASC";
}