using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesTeam。</summary>
public partial class MesTeamViewModel : WcsCrudViewModel<MesTeam>
{
    public MesTeamViewModel(
        IRepository<MesTeam> repository,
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
            new WcsFieldDefinition("TeamCode", MesKeys.Field.TeamCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("TeamName", MesKeys.Field.TeamName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("TeamType", MesKeys.Field.TeamType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.Team;

    protected override string? OrderBy => $"{Q("TeamCode")} ASC";
}