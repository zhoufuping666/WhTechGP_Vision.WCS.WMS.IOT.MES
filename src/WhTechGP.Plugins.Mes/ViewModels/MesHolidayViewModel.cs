using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesHoliday。</summary>
public partial class MesHolidayViewModel : WcsCrudViewModel<MesHoliday>
{
    public MesHolidayViewModel(
        IRepository<MesHoliday> repository,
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
            new WcsFieldDefinition("HolidayDate", MesKeys.Field.HolidayDate, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("HolidayName", MesKeys.Field.HolidayName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.Holiday;

    protected override string? OrderBy => $"{Q("HolidayDate")} ASC";
}