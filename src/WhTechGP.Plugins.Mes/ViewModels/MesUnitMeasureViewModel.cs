using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesUnitMeasure。</summary>
public partial class MesUnitMeasureViewModel : WcsCrudViewModel<MesUnitMeasure>
{
    public MesUnitMeasureViewModel(
        IRepository<MesUnitMeasure> repository,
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
            new WcsFieldDefinition("UnitCode", MesKeys.Field.UnitCode, WcsEditorKind.Text).Required().WithWidth(120),
            new WcsFieldDefinition("UnitName", MesKeys.Field.UnitName, WcsEditorKind.Text).Required().WithWidth(150),
            new WcsFieldDefinition("IsMainUnit", MesKeys.Field.IsMainUnit, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("ConvertRate", MesKeys.Field.ConvertRate, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.UnitMeasure;

    protected override string? OrderBy => $"{Q("UnitCode")} ASC";
}