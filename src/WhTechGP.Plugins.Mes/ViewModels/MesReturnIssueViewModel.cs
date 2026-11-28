using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesReturnIssue。</summary>
public partial class MesReturnIssueViewModel : WcsCrudViewModel<MesReturnIssue>
{
    public MesReturnIssueViewModel(
        IRepository<MesReturnIssue> repository,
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
            new WcsFieldDefinition("ReturnIssueNo", MesKeys.Field.ReturnIssueNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("ReturnIssueName", MesKeys.Field.ReturnIssueName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("ReturnIssueType", MesKeys.Field.ReturnIssueType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("WorkOrderNo", MesKeys.Field.WorkOrderNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("Workstation", MesKeys.Field.Workstation, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ReturnIssueDate", MesKeys.Field.ReturnIssueDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.ReturnIssue;

    protected override string? OrderBy => $"{Q("ReturnIssueNo")} ASC";
}