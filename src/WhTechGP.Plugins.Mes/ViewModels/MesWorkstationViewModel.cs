using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesWorkstation。</summary>
public partial class MesWorkstationViewModel : WcsCrudViewModel<MesWorkstation>
{
    public MesWorkstationViewModel(
        IRepository<MesWorkstation> repository,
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
            new WcsFieldDefinition("WorkstationName", MesKeys.Field.WorkstationName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("WorkstationLocation", MesKeys.Field.WorkstationLocation, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Workshop", MesKeys.Field.Workshop, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Process", MesKeys.Field.Process, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.Workstation;

    protected override string? OrderBy => $"{Q("WorkstationCode")} ASC";
}