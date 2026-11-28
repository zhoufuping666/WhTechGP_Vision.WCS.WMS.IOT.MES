using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesStockTakingPlan。</summary>
public partial class MesStockTakingPlanViewModel : WcsCrudViewModel<MesStockTakingPlan>
{
    public MesStockTakingPlanViewModel(
        IRepository<MesStockTakingPlan> repository,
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
            new WcsFieldDefinition("StockTakingType", MesKeys.Field.StockTakingType, WcsEditorKind.Combo).WithWidth(130),
            new WcsFieldDefinition("StartTime", MesKeys.Field.StartTime, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("EndTime", MesKeys.Field.EndTime, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("IsBlind", MesKeys.Field.IsBlind, WcsEditorKind.Boolean).WithWidth(90),
            new WcsFieldDefinition("FreezeStock", MesKeys.Field.FreezeStock, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.StockTakingPlan;

    protected override string? OrderBy => $"{Q("PlanCode")} ASC";
}