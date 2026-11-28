using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesRepair。</summary>
public partial class MesRepairViewModel : WcsCrudViewModel<MesRepair>
{
    public MesRepairViewModel(
        IRepository<MesRepair> repository,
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
            new WcsFieldDefinition("RepairNo", MesKeys.Field.RepairNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("RepairName", MesKeys.Field.RepairName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("DeviceCode", MesKeys.Field.DeviceCode, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("DeviceName", MesKeys.Field.DeviceName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("RepairReportDate", MesKeys.Field.RepairReportDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("RepairDoneDate", MesKeys.Field.RepairDoneDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("AcceptDate", MesKeys.Field.AcceptDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("RepairResult", MesKeys.Field.RepairResult, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("RepairBy", MesKeys.Field.RepairBy, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("AcceptBy", MesKeys.Field.AcceptBy, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.Repair;

    protected override string? OrderBy => $"{Q("RepairNo")} ASC";
}