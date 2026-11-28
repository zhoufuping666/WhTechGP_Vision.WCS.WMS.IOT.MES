using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesAutoCode。</summary>
public partial class MesAutoCodeViewModel : WcsCrudViewModel<MesAutoCode>
{
    public MesAutoCodeViewModel(
        IRepository<MesAutoCode> repository,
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
            new WcsFieldDefinition("RuleCode", MesKeys.Field.RuleCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("RuleName", MesKeys.Field.RuleName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("RuleDesc", MesKeys.Field.RuleDesc, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("MaxLength", MesKeys.Field.MaxLength, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("IsPadding", MesKeys.Field.IsPadding, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.AutoCode;

    protected override string? OrderBy => $"{Q("RuleCode")} ASC";
}