using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesRoute。</summary>
public partial class MesRouteViewModel : WcsCrudViewModel<MesRoute>
{
    public MesRouteViewModel(
        IRepository<MesRoute> repository,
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
            new WcsFieldDefinition("RouteCode", MesKeys.Field.RouteCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("RouteName", MesKeys.Field.RouteName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("RouteDesc", MesKeys.Field.RouteDesc, WcsEditorKind.Text).WithWidth(160),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.Route;

    protected override string? OrderBy => $"{Q("RouteCode")} ASC";
}