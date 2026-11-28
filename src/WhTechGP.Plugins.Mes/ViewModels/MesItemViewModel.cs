using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesItem。</summary>
public partial class MesItemViewModel : WcsCrudViewModel<MesItem>
{
    public MesItemViewModel(
        IRepository<MesItem> repository,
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
            new WcsFieldDefinition("MaterialCode", MesKeys.Field.MaterialCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("MaterialName", MesKeys.Field.MaterialName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Unit", MesKeys.Field.Unit, WcsEditorKind.Text).WithWidth(90),
            new WcsFieldDefinition("MaterialCategory", MesKeys.Field.MaterialCategory, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("MaterialType", MesKeys.Field.MaterialType, WcsEditorKind.Combo).WithWidth(110),
            new WcsFieldDefinition("SafetyStock", MesKeys.Field.SafetyStock, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.Item;

    protected override string? OrderBy => $"{Q("MaterialCode")} ASC";
}