using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesBarcode。</summary>
public partial class MesBarcodeViewModel : WcsCrudViewModel<MesBarcode>
{
    public MesBarcodeViewModel(
        IRepository<MesBarcode> repository,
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
            new WcsFieldDefinition("Barcode", MesKeys.Field.Barcode, WcsEditorKind.Text).Required().WithWidth(160),
            new WcsFieldDefinition("BarcodeFormat", MesKeys.Field.BarcodeFormat, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("BusinessType", MesKeys.Field.BusinessType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("BarcodeContent", MesKeys.Field.BarcodeContent, WcsEditorKind.Text).WithWidth(160),
            new WcsFieldDefinition("BusinessCode", MesKeys.Field.BusinessCode, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("BusinessName", MesKeys.Field.BusinessName, WcsEditorKind.Text).WithWidth(160),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.Barcode;

    protected override string? OrderBy => $"{Q("Barcode")} ASC";
}