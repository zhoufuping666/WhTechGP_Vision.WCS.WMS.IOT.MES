using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesTool。</summary>
public partial class MesToolViewModel : WcsCrudViewModel<MesTool>
{
    public MesToolViewModel(
        IRepository<MesTool> repository,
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
            new WcsFieldDefinition("ToolCode", MesKeys.Field.ToolCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("ToolName", MesKeys.Field.ToolName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("Brand", MesKeys.Field.Brand, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("ToolType", MesKeys.Field.ToolType, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("StockQty", MesKeys.Field.StockQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("AvailableQty", MesKeys.Field.AvailableQty, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("MaintainType", MesKeys.Field.MaintainType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("NextMaintain", MesKeys.Field.NextMaintain, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.Tool;

    protected override string? OrderBy => $"{Q("ToolCode")} ASC";
}