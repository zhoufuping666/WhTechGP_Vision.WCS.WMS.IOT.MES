using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesProductIssue。</summary>
public partial class MesProductIssueViewModel : WcsCrudViewModel<MesProductIssue>
{
    public MesProductIssueViewModel(
        IRepository<MesProductIssue> repository,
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
            new WcsFieldDefinition("IssueNo", MesKeys.Field.IssueNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("IssueName", MesKeys.Field.IssueName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("WorkOrderNo", MesKeys.Field.WorkOrderNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("Workstation", MesKeys.Field.Workstation, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ClientCode", MesKeys.Field.ClientCode, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ClientName", MesKeys.Field.ClientName, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("RequiredTime", MesKeys.Field.RequiredTime, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.ProductIssue;

    protected override string? OrderBy => $"{Q("IssueNo")} ASC";
}