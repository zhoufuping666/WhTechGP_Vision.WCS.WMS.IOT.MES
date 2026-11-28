using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesAndon。</summary>
public partial class MesAndonViewModel : WcsCrudViewModel<MesAndon>
{
    public MesAndonViewModel(
        IRepository<MesAndon> repository,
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
            new WcsFieldDefinition("WorkstationCode", MesKeys.Field.WorkstationCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("WorkstationName", MesKeys.Field.WorkstationName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("WorkOrderCode", MesKeys.Field.WorkOrderCode, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ProcessName", MesKeys.Field.ProcessName, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Initiator", MesKeys.Field.Initiator, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("InitiateTime", MesKeys.Field.InitiateTime, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("CallReason", MesKeys.Field.CallReason, WcsEditorKind.Text).WithWidth(160),
            new WcsFieldDefinition("Level", MesKeys.Field.Level, WcsEditorKind.Combo).WithWidth(100),
            new WcsFieldDefinition("HandleTime", MesKeys.Field.HandleTime, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Handler", MesKeys.Field.Handler, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("HandleStatus", MesKeys.Field.HandleStatus, WcsEditorKind.Combo).WithWidth(110),
        };
    }

    protected override string TitleKey => MesKeys.Page.Andon;

    protected override string? OrderBy => $"{Q("InitiateTime")} ASC";
}