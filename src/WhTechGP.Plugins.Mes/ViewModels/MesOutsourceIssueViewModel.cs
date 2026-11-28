using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesOutsourceIssue。</summary>
public partial class MesOutsourceIssueViewModel : WcsCrudViewModel<MesOutsourceIssue>
{
    public MesOutsourceIssueViewModel(
        IRepository<MesOutsourceIssue> repository,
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
            new WcsFieldDefinition("DeliverNo", MesKeys.Field.DeliverNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("DeliverName", MesKeys.Field.DeliverName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("WorkOrderNo", MesKeys.Field.WorkOrderNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("VendorName", MesKeys.Field.VendorName, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("DeliverDate", MesKeys.Field.DeliverDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.OutsourceIssue;

    protected override string? OrderBy => $"{Q("DeliverNo")} ASC";
}