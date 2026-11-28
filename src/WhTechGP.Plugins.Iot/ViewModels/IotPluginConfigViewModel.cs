using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Iot;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Iot.ViewModels;

/// <summary>IotPluginConfig。</summary>
public partial class IotPluginConfigViewModel : WcsCrudViewModel<IotPluginConfig>
{
    public IotPluginConfigViewModel(
        IRepository<IotPluginConfig> repository,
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
            new WcsFieldDefinition("PluginName", IotKeys.Field.PluginName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("Status", IotKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
            new WcsFieldDefinition("Description", IotKeys.Field.Description, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => IotKeys.Page.PluginConfig;

    protected override string? OrderBy => $"{Q("PluginName")} ASC";
}