using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Mes;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>MesArea。</summary>
public partial class MesAreaViewModel : WcsCrudViewModel<MesArea>
{
    public MesAreaViewModel(
        IRepository<MesArea> repository,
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
            new WcsFieldDefinition("LocationCode", MesKeys.Field.LocationCode, WcsEditorKind.Text).Required().WithWidth(140),
            new WcsFieldDefinition("LocationName", MesKeys.Field.LocationName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("AreaCode", MesKeys.Field.AreaCode, WcsEditorKind.Text).WithWidth(140),
            new WcsFieldDefinition("AreaSize", MesKeys.Field.AreaSize, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("MaxLoad", MesKeys.Field.MaxLoad, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("PosX", MesKeys.Field.PosX, WcsEditorKind.Integer).WithWidth(80),
            new WcsFieldDefinition("PosY", MesKeys.Field.PosY, WcsEditorKind.Integer).WithWidth(80),
            new WcsFieldDefinition("PosZ", MesKeys.Field.PosZ, WcsEditorKind.Integer).WithWidth(80),
            new WcsFieldDefinition("Status", MesKeys.Field.Status, WcsEditorKind.Combo).WithWidth(90),
            new WcsFieldDefinition("Frozen", MesKeys.Field.Frozen, WcsEditorKind.Boolean).WithWidth(90),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => MesKeys.Page.Area;

    protected override string? OrderBy => $"{Q("LocationCode")} ASC";
}