using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesProductionTask。</summary>
public partial class MesProductionTaskViewModel : WcsCrudViewModel<MesProductionTask>
{
    public MesProductionTaskViewModel(
        IRepository<MesProductionTask> repository,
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
            new WcsFieldDefinition("WorkOrderCode", MesKeys.Field.WorkOrderCode, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("WorkOrderName", MesKeys.Field.WorkOrderName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("WorkOrderSource", MesKeys.Field.WorkOrderSource, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("SourceDocNo", MesKeys.Field.SourceDocNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ProductCode", MesKeys.Field.ProductCode, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("ProductName", MesKeys.Field.ProductName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Unit", MesKeys.Field.Unit, WcsEditorKind.Text).WithWidth(90),
            new WcsFieldDefinition("WorkOrderQty", MesKeys.Field.WorkOrderQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("AdjustedQty", MesKeys.Field.AdjustedQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("ProducedQty", MesKeys.Field.ProducedQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("ClientCode", MesKeys.Field.ClientCode, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ClientName", MesKeys.Field.ClientName, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("RequiredDate", MesKeys.Field.RequiredDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("ScheduleStatus", MesKeys.Field.ScheduleStatus, WcsEditorKind.Combo).WithWidth(120),
        };
    }

    protected override string TitleKey => MesKeys.Page.ProductionTask;

    protected override string? OrderBy => $"{Q("WorkOrderCode")} ASC";
}