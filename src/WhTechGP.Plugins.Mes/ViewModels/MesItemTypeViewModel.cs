using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesItemType。</summary>
public partial class MesItemTypeViewModel : WcsCrudViewModel<MesItemType>
{
    public MesItemTypeViewModel(
        IRepository<MesItemType> repository,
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
            new WcsFieldDefinition("CategoryCode", MesKeys.Field.CategoryCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("CategoryName", MesKeys.Field.CategoryName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("ParentId", MesKeys.Field.ParentId, WcsEditorKind.Integer).WithWidth(110),
            new WcsFieldDefinition("MaterialType", MesKeys.Field.MaterialType, WcsEditorKind.Text).WithWidth(110),
            new WcsFieldDefinition("Sort", MesKeys.Field.Sort, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.ItemType;

    protected override string? OrderBy => $"{Q("ParentId")} ASC";
}