using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wms;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wms.ViewModels;

/// <summary>商品分类（扁平 CRUD，用 ParentId 表达层级）。</summary>
public partial class WmsItemCategoryViewModel : WcsCrudViewModel<WmsItemCategory>
{
    public WmsItemCategoryViewModel(
        IRepository<WmsItemCategory> repository,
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
            new WcsFieldDefinition("CategoryCode", WmsKeys.Field.CategoryCode).Required().WithWidth(130),
            new WcsFieldDefinition("CategoryName", WmsKeys.Field.CategoryName).Required().WithWidth(170),
            new WcsFieldDefinition("ParentId", WcsKeys.Field.ParentId, WcsEditorKind.Integer).WithWidth(110),
            new WcsFieldDefinition("Sort", WcsKeys.Field.Sort, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("CategoryStatus", WmsKeys.Field.CategoryStatus, WcsEditorKind.Combo)
                .WithOption("启用", "启用", WcsKeys.Value.Enabled).WithOption("停用", "停用", WcsKeys.Value.Disabled).WithWidth(100),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(150),
        };
    }

    protected override string TitleKey => WmsKeys.Page.ItemCategory;

    protected override string? OrderBy => $"{Q("ParentId")} ASC, {Q("Sort")} ASC";
}
