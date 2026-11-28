using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Iot;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Iot.ViewModels;

/// <summary>IotThingModel。</summary>
public partial class IotThingModelViewModel : WcsCrudViewModel<IotThingModel>
{
    public IotThingModelViewModel(
        IRepository<IotThingModel> repository,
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
            new WcsFieldDefinition("ProductKey", IotKeys.Field.ProductKey, WcsEditorKind.Text).Required().WithWidth(160),
            new WcsFieldDefinition("FunctionType", IotKeys.Field.FunctionType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("FunctionName", IotKeys.Field.FunctionName, WcsEditorKind.Text).Required().WithWidth(170),
            new WcsFieldDefinition("Identifier", IotKeys.Field.Identifier, WcsEditorKind.Text).WithWidth(150),
            new WcsFieldDefinition("DataType", IotKeys.Field.DataType, WcsEditorKind.Combo).WithWidth(120),
            new WcsFieldDefinition("DataDefinition", IotKeys.Field.DataDefinition, WcsEditorKind.Multiline).Wide(),
        };
    }

    protected override string TitleKey => IotKeys.Page.ThingModel;

    protected override string? OrderBy => $"{Q("Identifier")} ASC";
}