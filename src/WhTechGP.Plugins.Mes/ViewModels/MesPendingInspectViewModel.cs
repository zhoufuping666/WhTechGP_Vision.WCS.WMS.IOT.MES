using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesPendingInspect。</summary>
public partial class MesPendingInspectViewModel : WcsCrudViewModel<MesPendingInspect>
{
    public MesPendingInspectViewModel(
        IRepository<MesPendingInspect> repository,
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
            new WcsFieldDefinition("SourceDocType", MesKeys.Field.SourceDocType, WcsEditorKind.Combo).WithWidth(130),
            new WcsFieldDefinition("SourceDocNo", MesKeys.Field.SourceDocNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("InspectType", MesKeys.Field.InspectType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("MaterialCode", MesKeys.Field.MaterialCode, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("MaterialName", MesKeys.Field.MaterialName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("PendingQty", MesKeys.Field.PendingQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Unit", MesKeys.Field.Unit, WcsEditorKind.Text).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.PendingInspect;

    protected override string? OrderBy => $"{Q("SourceDocNo")} ASC";
}