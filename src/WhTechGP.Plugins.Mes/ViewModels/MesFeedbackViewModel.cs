using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesFeedback。</summary>
public partial class MesFeedbackViewModel : WcsCrudViewModel<MesFeedback>
{
    public MesFeedbackViewModel(
        IRepository<MesFeedback> repository,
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
            new WcsFieldDefinition("FeedbackNo", MesKeys.Field.FeedbackNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("FeedbackType", MesKeys.Field.FeedbackType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("Workstation", MesKeys.Field.Workstation, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Process", MesKeys.Field.Process, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("WorkOrderCode", MesKeys.Field.WorkOrderCode, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ProductMaterialCode", MesKeys.Field.ProductMaterialCode, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ProductMaterialName", MesKeys.Field.ProductMaterialName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Unit", MesKeys.Field.Unit, WcsEditorKind.Text).WithWidth(90),
            new WcsFieldDefinition("FeedbackQty", MesKeys.Field.FeedbackQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("FeedbackBy", MesKeys.Field.FeedbackBy, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("FeedbackTime", MesKeys.Field.FeedbackTime, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("AuditBy", MesKeys.Field.AuditBy, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.Feedback;

    protected override string? OrderBy => $"{Q("FeedbackNo")} ASC";
}