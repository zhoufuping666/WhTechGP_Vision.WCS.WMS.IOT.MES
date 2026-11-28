using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Iot;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Iot.ViewModels;

/// <summary>IotProductCategory。</summary>
public partial class IotProductCategoryViewModel : WcsCrudViewModel<IotProductCategory>
{
    public IotProductCategoryViewModel(
        IRepository<IotProductCategory> repository,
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
            new WcsFieldDefinition("Name", IotKeys.Field.Name, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("ParentId", WcsKeys.Field.ParentId, WcsEditorKind.Integer).WithWidth(110),
            new WcsFieldDefinition("Sort", WcsKeys.Field.Sort, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("Status", IotKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
            new WcsFieldDefinition("Description", IotKeys.Field.Description, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => IotKeys.Page.ProductCategory;

    protected override string? OrderBy => $"{Q("Sort")} ASC";
}