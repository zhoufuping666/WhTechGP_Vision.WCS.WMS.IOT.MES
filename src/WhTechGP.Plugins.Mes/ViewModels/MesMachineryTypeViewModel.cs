using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesMachineryType。</summary>
public partial class MesMachineryTypeViewModel : WcsCrudViewModel<MesMachineryType>
{
    public MesMachineryTypeViewModel(
        IRepository<MesMachineryType> repository,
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
            new WcsFieldDefinition("DeviceTypeCode", MesKeys.Field.DeviceTypeCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("DeviceTypeName", MesKeys.Field.DeviceTypeName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("ParentId", MesKeys.Field.ParentId, WcsEditorKind.Integer).WithWidth(110),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
            new WcsFieldDefinition("Sort", MesKeys.Field.Sort, WcsEditorKind.Integer).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.MachineryType;

    protected override string? OrderBy => $"{Q("ParentId")} ASC";
}