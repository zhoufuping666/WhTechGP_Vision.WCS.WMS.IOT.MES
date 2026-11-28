using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesIpqc。</summary>
public partial class MesIpqcViewModel : WcsCrudViewModel<MesIpqc>
{
    public MesIpqcViewModel(
        IRepository<MesIpqc> repository,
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
            new WcsFieldDefinition("InspectNo", MesKeys.Field.InspectNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("InspectName", MesKeys.Field.InspectName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("InspectType", MesKeys.Field.InspectType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("WorkOrderNo", MesKeys.Field.WorkOrderNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ProductMaterialCode", MesKeys.Field.ProductMaterialCode, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ProductMaterialName", MesKeys.Field.ProductMaterialName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Unit", MesKeys.Field.Unit, WcsEditorKind.Text).WithWidth(90),
            new WcsFieldDefinition("CheckQty", MesKeys.Field.CheckQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("CheckResult", MesKeys.Field.CheckResult, WcsEditorKind.Combo).WithWidth(110),
            new WcsFieldDefinition("CheckDate", MesKeys.Field.CheckDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("CheckBy", MesKeys.Field.CheckBy, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.Ipqc;

    protected override string? OrderBy => $"{Q("InspectNo")} ASC";
}