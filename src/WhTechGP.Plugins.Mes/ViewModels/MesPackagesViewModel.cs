using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesPackages。</summary>
public partial class MesPackagesViewModel : WcsCrudViewModel<MesPackages>
{
    public MesPackagesViewModel(
        IRepository<MesPackages> repository,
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
            new WcsFieldDefinition("PackageNo", MesKeys.Field.PackageNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("PackageDate", MesKeys.Field.PackageDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("SalesOrderNo", MesKeys.Field.SalesOrderNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("InvoiceNo", MesKeys.Field.InvoiceNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ClientCode", MesKeys.Field.ClientCode, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ClientName", MesKeys.Field.ClientName, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("BoxLength", MesKeys.Field.BoxLength, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("BoxWidth", MesKeys.Field.BoxWidth, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("BoxHeight", MesKeys.Field.BoxHeight, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("DimensionUnit", MesKeys.Field.DimensionUnit, WcsEditorKind.Text).WithWidth(100),
            new WcsFieldDefinition("NetWeight", MesKeys.Field.NetWeight, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("GrossWeight", MesKeys.Field.GrossWeight, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("WeightUnit", MesKeys.Field.WeightUnit, WcsEditorKind.Text).WithWidth(100),
            new WcsFieldDefinition("Inspector", MesKeys.Field.Inspector, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.Packages;

    protected override string? OrderBy => $"{Q("PackageNo")} ASC";
}