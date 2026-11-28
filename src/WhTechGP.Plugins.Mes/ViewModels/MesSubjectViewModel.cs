using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesSubject。</summary>
public partial class MesSubjectViewModel : WcsCrudViewModel<MesSubject>
{
    public MesSubjectViewModel(
        IRepository<MesSubject> repository,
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
            new WcsFieldDefinition("ProjectCode", MesKeys.Field.ProjectCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("ProjectName", MesKeys.Field.ProjectName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("ProjectType", MesKeys.Field.ProjectType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("ProjectContent", MesKeys.Field.ProjectContent, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("Standard", MesKeys.Field.Standard, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
        };
    }

    protected override string TitleKey => MesKeys.Page.Subject;

    protected override string? OrderBy => $"{Q("ProjectCode")} ASC";
}