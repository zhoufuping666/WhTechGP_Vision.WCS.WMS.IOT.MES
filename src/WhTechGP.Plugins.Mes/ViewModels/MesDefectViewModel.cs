using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesDefect。</summary>
public partial class MesDefectViewModel : WcsCrudViewModel<MesDefect>
{
    public MesDefectViewModel(
        IRepository<MesDefect> repository,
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
            new WcsFieldDefinition("DefectCode", MesKeys.Field.DefectCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("DefectDesc", MesKeys.Field.DefectDesc, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("IndicatorType", MesKeys.Field.IndicatorType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("DefectLevel", MesKeys.Field.DefectLevel, WcsEditorKind.Combo).WithWidth(110),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.Defect;

    protected override string? OrderBy => $"{Q("DefectCode")} ASC";
}