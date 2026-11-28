using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesTransfer。</summary>
public partial class MesTransferViewModel : WcsCrudViewModel<MesTransfer>
{
    public MesTransferViewModel(
        IRepository<MesTransfer> repository,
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
            new WcsFieldDefinition("TransferNo", MesKeys.Field.TransferNo, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("TransferName", MesKeys.Field.TransferName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("TransferType", MesKeys.Field.TransferType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("IsDelivery", MesKeys.Field.IsDelivery, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("TransferDate", MesKeys.Field.TransferDate, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("DocStatus", MesKeys.Field.DocStatus, WcsEditorKind.Combo).WithWidth(100),
        };
    }

    protected override string TitleKey => MesKeys.Page.Transfer;

    protected override string? OrderBy => $"{Q("TransferNo")} ASC";
}