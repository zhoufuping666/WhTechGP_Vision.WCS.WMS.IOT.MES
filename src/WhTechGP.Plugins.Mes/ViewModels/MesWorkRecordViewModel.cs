using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesWorkRecord。</summary>
public partial class MesWorkRecordViewModel : WcsCrudViewModel<MesWorkRecord>
{
    public MesWorkRecordViewModel(
        IRepository<MesWorkRecord> repository,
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
            new WcsFieldDefinition("Code", MesKeys.Field.Code, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("User", MesKeys.Field.User, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("WorkstationCode", MesKeys.Field.WorkstationCode, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("WorkstationName", MesKeys.Field.WorkstationName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("OperType", MesKeys.Field.OperType, WcsEditorKind.Combo).WithWidth(120),
        };
    }

    protected override string TitleKey => MesKeys.Page.WorkRecord;

    protected override bool CanAdd => false;
    protected override bool CanEdit => false;
    protected override bool CanDelete => false;

    protected override string? OrderBy => $"{Q("Code")} ASC";
}