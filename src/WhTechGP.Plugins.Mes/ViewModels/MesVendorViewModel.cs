using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesVendor。</summary>
public partial class MesVendorViewModel : WcsCrudViewModel<MesVendor>
{
    public MesVendorViewModel(
        IRepository<MesVendor> repository,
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
            new WcsFieldDefinition("VendorCode", MesKeys.Field.VendorCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("VendorName", MesKeys.Field.VendorName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("VendorShortName", MesKeys.Field.VendorShortName, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("EnglishName", MesKeys.Field.EnglishName, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("VendorLevel", MesKeys.Field.VendorLevel, WcsEditorKind.Combo).WithWidth(110),
            new WcsFieldDefinition("VendorScore", MesKeys.Field.VendorScore, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("VendorPhone", MesKeys.Field.VendorPhone, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.Vendor;

    protected override string? OrderBy => $"{Q("VendorCode")} ASC";
}