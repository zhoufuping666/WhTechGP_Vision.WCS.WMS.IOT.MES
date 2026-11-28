using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesMiscIssue。</summary>
public partial class MesMiscIssueViewModel : WcsCrudViewModel<MesMiscIssue>
{
    public MesMiscIssueViewModel(
        IRepository<MesMiscIssue> repository,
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
            new WcsFieldDefinition("ShipmentNo", MesKeys.Field.ShipmentNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("ShipmentName", MesKeys.Field.ShipmentName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("BusinessType", MesKeys.Field.BusinessType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("SourceDocType", MesKeys.Field.SourceDocType, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("SourceDocNo", MesKeys.Field.SourceDocNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ShipmentDate", MesKeys.Field.ShipmentDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.MiscIssue;

    protected override string? OrderBy => $"{Q("ShipmentNo")} ASC";
}