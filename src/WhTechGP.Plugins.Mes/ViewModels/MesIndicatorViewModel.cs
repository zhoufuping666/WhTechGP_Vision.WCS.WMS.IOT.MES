using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesIndicator。</summary>
public partial class MesIndicatorViewModel : WcsCrudViewModel<MesIndicator>
{
    public MesIndicatorViewModel(
        IRepository<MesIndicator> repository,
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
            new WcsFieldDefinition("IndicatorCode", MesKeys.Field.IndicatorCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("IndicatorName", MesKeys.Field.IndicatorName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("IndicatorType", MesKeys.Field.IndicatorType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("CheckTool", MesKeys.Field.CheckTool, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ResultValueType", MesKeys.Field.ResultValueType, WcsEditorKind.Combo).WithWidth(130),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.Indicator;

    protected override string? OrderBy => $"{Q("IndicatorCode")} ASC";
}