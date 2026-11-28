using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesClient。</summary>
public partial class MesClientViewModel : WcsCrudViewModel<MesClient>
{
    public MesClientViewModel(
        IRepository<MesClient> repository,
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
            new WcsFieldDefinition("ClientCode", MesKeys.Field.ClientCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("ClientName", MesKeys.Field.ClientName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("ClientShortName", MesKeys.Field.ClientShortName, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("EnglishName", MesKeys.Field.EnglishName, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ClientType", MesKeys.Field.ClientType, WcsEditorKind.Combo).WithWidth(110),
            new WcsFieldDefinition("ClientPhone", MesKeys.Field.ClientPhone, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Contact1", MesKeys.Field.Contact1, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("Contact1Phone", MesKeys.Field.Contact1Phone, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.Client;

    protected override string? OrderBy => $"{Q("ClientCode")} ASC";
}