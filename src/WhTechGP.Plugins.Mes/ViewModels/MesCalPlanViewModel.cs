using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesCalPlan。</summary>
public partial class MesCalPlanViewModel : WcsCrudViewModel<MesCalPlan>
{
    public MesCalPlanViewModel(
        IRepository<MesCalPlan> repository,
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
            new WcsFieldDefinition("TeamType", MesKeys.Field.TeamType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("StartDate", MesKeys.Field.StartDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("EndDate", MesKeys.Field.EndDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("ShiftMode", MesKeys.Field.ShiftMode, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("RotationMode", MesKeys.Field.RotationMode, WcsEditorKind.Combo).WithWidth(130),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.CalPlan;

    protected override string? OrderBy => $"{Q("PlanCode")} ASC";
}