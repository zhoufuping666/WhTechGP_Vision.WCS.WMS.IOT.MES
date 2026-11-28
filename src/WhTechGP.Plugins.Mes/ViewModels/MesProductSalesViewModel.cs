using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesProductSales。</summary>
public partial class MesProductSalesViewModel : WcsCrudViewModel<MesProductSales>
{
    public MesProductSalesViewModel(
        IRepository<MesProductSales> repository,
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
            new WcsFieldDefinition("ShipmentNo", MesKeys.Field.ShipmentNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("ShipmentName", MesKeys.Field.ShipmentName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SalesNoticeNo", MesKeys.Field.SalesNoticeNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("SalesOrderNo", MesKeys.Field.SalesOrderNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ClientCode", MesKeys.Field.ClientCode, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ClientName", MesKeys.Field.ClientName, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("Receiver", MesKeys.Field.Receiver, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("ContactPhone", MesKeys.Field.ContactPhone, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ReceiverAddress", MesKeys.Field.ReceiverAddress, WcsEditorKind.Text).WithWidth(180),
            new WcsFieldDefinition("Carrier", MesKeys.Field.Carrier, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("TransportNo", MesKeys.Field.TransportNo, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ShipmentDate", MesKeys.Field.ShipmentDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.ProductSales;

    protected override string? OrderBy => $"{Q("ShipmentNo")} ASC";
}