using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesBarcodeConfig。</summary>
public partial class MesBarcodeConfigViewModel : WcsCrudViewModel<MesBarcodeConfig>
{
    public MesBarcodeConfigViewModel(
        IRepository<MesBarcodeConfig> repository,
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
            new WcsFieldDefinition("Code", MesKeys.Field.Code, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("BarcodeFormat", MesKeys.Field.BarcodeFormat, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("BusinessType", MesKeys.Field.BusinessType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("ContentFormat", MesKeys.Field.ContentFormat, WcsEditorKind.Text).WithWidth(160),
            new WcsFieldDefinition("ContentSample", MesKeys.Field.ContentSample, WcsEditorKind.Text).WithWidth(160),
            new WcsFieldDefinition("DefaultPrintTemplate", MesKeys.Field.DefaultPrintTemplate, WcsEditorKind.Text).WithWidth(160),
            new WcsFieldDefinition("AutoGenerate", MesKeys.Field.AutoGenerate, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.BarcodeConfig;

    protected override string? OrderBy => $"{Q("Code")} ASC";
}