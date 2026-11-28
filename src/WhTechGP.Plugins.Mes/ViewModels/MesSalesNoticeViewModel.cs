using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesSalesNotice。</summary>
public partial class MesSalesNoticeViewModel : WcsCrudViewModel<MesSalesNotice>
{
    public MesSalesNoticeViewModel(
        IRepository<MesSalesNotice> repository,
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
            new WcsFieldDefinition("NoticeNo", MesKeys.Field.NoticeNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("NoticeName", MesKeys.Field.NoticeName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SalesOrderNo", MesKeys.Field.SalesOrderNo, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ClientName", MesKeys.Field.ClientName, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("ShipDate", MesKeys.Field.ShipDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Receiver", MesKeys.Field.Receiver, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("ContactPhone", MesKeys.Field.ContactPhone, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ReceiverAddress", MesKeys.Field.ReceiverAddress, WcsEditorKind.Text).WithWidth(180),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.SalesNotice;

    protected override string? OrderBy => $"{Q("NoticeNo")} ASC";
}