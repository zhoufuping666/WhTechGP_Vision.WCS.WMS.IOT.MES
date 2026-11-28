using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Iot;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Iot.ViewModels;

/// <summary>IotProduct。</summary>
public partial class IotProductViewModel : WcsCrudViewModel<IotProduct>
{
    public IotProductViewModel(
        IRepository<IotProduct> repository,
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
            new WcsFieldDefinition("ProductName", IotKeys.Field.ProductName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("ProductKey", IotKeys.Field.ProductKey, WcsEditorKind.Text).Required().WithWidth(160),
            new WcsFieldDefinition("CategoryCode", IotKeys.Field.CategoryCode, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Description", IotKeys.Field.Description, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => IotKeys.Page.Product;

    protected override string? OrderBy => $"{Q("ProductKey")} ASC";
}