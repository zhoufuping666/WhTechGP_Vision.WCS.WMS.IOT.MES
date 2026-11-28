using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Iot;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Iot.ViewModels;

/// <summary>IotScene。</summary>
public partial class IotSceneViewModel : WcsCrudViewModel<IotScene>
{
    public IotSceneViewModel(
        IRepository<IotScene> repository,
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
            new WcsFieldDefinition("SceneName", IotKeys.Field.SceneName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("Description", IotKeys.Field.Description, WcsEditorKind.Multiline).Wide(),
            new WcsFieldDefinition("Status", IotKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => IotKeys.Page.Scene;

    protected override string? OrderBy => $"{Q("SceneName")} ASC";
}