using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesToolType。</summary>
public partial class MesToolTypeViewModel : WcsCrudViewModel<MesToolType>
{
    public MesToolTypeViewModel(
        IRepository<MesToolType> repository,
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
            new WcsFieldDefinition("TypeCode", MesKeys.Field.TypeCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("TypeName", MesKeys.Field.TypeName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("IsCodeManaged", MesKeys.Field.IsCodeManaged, WcsEditorKind.Boolean).WithWidth(110),
            new WcsFieldDefinition("MaintainType", MesKeys.Field.MaintainType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("MaintainCycle", MesKeys.Field.MaintainCycle, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.ToolType;

    protected override string? OrderBy => $"{Q("TypeCode")} ASC";
}