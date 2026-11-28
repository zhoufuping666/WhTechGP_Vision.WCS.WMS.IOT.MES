using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesCheckRecord。</summary>
public partial class MesCheckRecordViewModel : WcsCrudViewModel<MesCheckRecord>
{
    public MesCheckRecordViewModel(
        IRepository<MesCheckRecord> repository,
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
            new WcsFieldDefinition("DeviceCode", MesKeys.Field.DeviceCode, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("DeviceName", MesKeys.Field.DeviceName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("Brand", MesKeys.Field.Brand, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("PlanCode", MesKeys.Field.PlanCode, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("PlanName", MesKeys.Field.PlanName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("CheckTime", MesKeys.Field.CheckTime, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("CheckBy", MesKeys.Field.CheckBy, WcsEditorKind.Text).WithWidth(120),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.CheckRecord;

    protected override bool CanAdd => false;
    protected override bool CanEdit => false;
    protected override bool CanDelete => false;

    protected override string? OrderBy => $"{Q("CheckTime")} ASC";
}