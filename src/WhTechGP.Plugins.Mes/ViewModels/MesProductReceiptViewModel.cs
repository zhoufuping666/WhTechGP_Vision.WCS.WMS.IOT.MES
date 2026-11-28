using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesProductReceipt。</summary>
public partial class MesProductReceiptViewModel : WcsCrudViewModel<MesProductReceipt>
{
    public MesProductReceiptViewModel(
        IRepository<MesProductReceipt> repository,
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
            new WcsFieldDefinition("ReceiptNo", MesKeys.Field.ReceiptNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("ReceiptName", MesKeys.Field.ReceiptName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("WorkOrderNo", MesKeys.Field.WorkOrderNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ProductMaterialCode", MesKeys.Field.ProductMaterialCode, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ProductMaterialName", MesKeys.Field.ProductMaterialName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("MeasureUnit", MesKeys.Field.MeasureUnit, WcsEditorKind.Text).WithWidth(100),
            new WcsFieldDefinition("ReceiptDate", MesKeys.Field.ReceiptDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.ProductReceipt;

    protected override string? OrderBy => $"{Q("ReceiptNo")} ASC";
}