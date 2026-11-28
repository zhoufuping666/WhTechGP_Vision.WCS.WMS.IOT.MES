using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesSn。</summary>
public partial class MesSnViewModel : WcsCrudViewModel<MesSn>
{
    public MesSnViewModel(
        IRepository<MesSn> repository,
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
            new WcsFieldDefinition("MaterialCode", MesKeys.Field.MaterialCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("MaterialName", MesKeys.Field.MaterialName, WcsEditorKind.Text).WithWidth(170),
            new WcsFieldDefinition("SpecModel", MesKeys.Field.SpecModel, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("Unit", MesKeys.Field.Unit, WcsEditorKind.Text).WithWidth(90),
            new WcsFieldDefinition("BatchNo", MesKeys.Field.BatchNo, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("SnCount", MesKeys.Field.SnCount, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("GenerateTime", MesKeys.Field.GenerateTime, WcsEditorKind.Text).WithWidth(140),
        };
    }

    protected override string TitleKey => MesKeys.Page.Sn;

    protected override string? OrderBy => $"{Q("MaterialCode")} ASC";
}