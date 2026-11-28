using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesWorkshop。</summary>
public partial class MesWorkshopViewModel : WcsCrudViewModel<MesWorkshop>
{
    public MesWorkshopViewModel(
        IRepository<MesWorkshop> repository,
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
            new WcsFieldDefinition("WorkshopCode", MesKeys.Field.WorkshopCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("WorkshopName", MesKeys.Field.WorkshopName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("AreaSize", MesKeys.Field.AreaSize, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Manager", MesKeys.Field.Manager, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.Workshop;

    protected override string? OrderBy => $"{Q("WorkshopCode")} ASC";
}