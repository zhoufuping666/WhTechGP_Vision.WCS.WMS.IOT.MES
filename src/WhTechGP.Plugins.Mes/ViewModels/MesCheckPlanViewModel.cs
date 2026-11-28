using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesCheckPlan。</summary>
public partial class MesCheckPlanViewModel : WcsCrudViewModel<MesCheckPlan>
{
    public MesCheckPlanViewModel(
        IRepository<MesCheckPlan> repository,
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
            new WcsFieldDefinition("PlanCode", MesKeys.Field.PlanCode, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("PlanName", MesKeys.Field.PlanName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("PlanType", MesKeys.Field.PlanType, WcsEditorKind.Combo).WithWidth(110),
            new WcsFieldDefinition("CycleCount", MesKeys.Field.CycleCount, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("CycleType", MesKeys.Field.CycleType, WcsEditorKind.Combo).WithWidth(110),
            new WcsFieldDefinition("StartDate", MesKeys.Field.StartDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("EndDate", MesKeys.Field.EndDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.CheckPlan;

    protected override string? OrderBy => $"{Q("PlanCode")} ASC";
}