using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesStockTakingTask。</summary>
public partial class MesStockTakingTaskViewModel : WcsCrudViewModel<MesStockTakingTask>
{
    public MesStockTakingTaskViewModel(
        IRepository<MesStockTakingTask> repository,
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
            new WcsFieldDefinition("TaskCode", MesKeys.Field.TaskCode, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("TaskName", MesKeys.Field.TaskName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("StockTakingType", MesKeys.Field.StockTakingType, WcsEditorKind.Combo).WithWidth(130),
            new WcsFieldDefinition("StockTakingPlan", MesKeys.Field.StockTakingPlan, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("StockTakingDate", MesKeys.Field.StockTakingDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("StockTakingBy", MesKeys.Field.StockTakingBy, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.StockTakingTask;

    protected override string? OrderBy => $"{Q("TaskCode")} ASC";
}