using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesReturnSales。</summary>
public partial class MesReturnSalesViewModel : WcsCrudViewModel<MesReturnSales>
{
    public MesReturnSalesViewModel(
        IRepository<MesReturnSales> repository,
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
            new WcsFieldDefinition("ReturnNo", MesKeys.Field.ReturnNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("ReturnName", MesKeys.Field.ReturnName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SalesOrderNo", MesKeys.Field.SalesOrderNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ClientCode", MesKeys.Field.ClientCode, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ClientName", MesKeys.Field.ClientName, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ReturnReason", MesKeys.Field.ReturnReason, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ReturnDate", MesKeys.Field.ReturnDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.ReturnSales;

    protected override string? OrderBy => $"{Q("ReturnNo")} ASC";
}