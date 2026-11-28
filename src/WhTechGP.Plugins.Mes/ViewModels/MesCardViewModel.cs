using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesCard。</summary>
public partial class MesCardViewModel : WcsCrudViewModel<MesCard>
{
    public MesCardViewModel(
        IRepository<MesCard> repository,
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
            new WcsFieldDefinition("CardCode", MesKeys.Field.CardCode, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("WorkOrderNo", MesKeys.Field.WorkOrderNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("WorkOrderName", MesKeys.Field.WorkOrderName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("BatchNo", MesKeys.Field.BatchNo, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ProductMaterialCode", MesKeys.Field.ProductMaterialCode, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ProductMaterialName", MesKeys.Field.ProductMaterialName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Unit", MesKeys.Field.Unit, WcsEditorKind.Text).WithWidth(90),
            new WcsFieldDefinition("CardQty", MesKeys.Field.CardQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.Card;

    protected override string? OrderBy => $"{Q("CardCode")} ASC";
}