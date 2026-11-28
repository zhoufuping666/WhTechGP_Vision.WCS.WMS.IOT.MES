using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;

namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>下拉候选数据源抽象（新增/编辑弹窗里的「仓库 / 库区 / 巷道 / 库位 …」下拉）。</summary>
public interface IWcsLookupService
{
    /// <summary>取指定类型下拉的全部候选。</summary>
    Task<IReadOnlyList<WcsOption>> GetOptionsAsync(WcsLookupKind kind, CancellationToken cancellationToken = default);

    /// <summary>清空缓存（主数据被修改后调用）。</summary>
    void Invalidate();
}

/// <summary>
/// 基于仓储的候选加载实现。
/// <para>
/// 候选数据（仓库/库区/巷道…）在一次会话中几乎不变，而 WCS 的列表页打开频率很高，
/// 所以这里做了短时缓存，避免每开一次弹窗就打一次库。
/// </para>
/// </summary>
public sealed class WcsLookupService : IWcsLookupService
{
    private readonly IRepository<WcsWarehouse> _warehouses;
    private readonly IRepository<WcsZone> _zones;
    private readonly IRepository<WcsAisle> _aisles;
    private readonly IRepository<WcsLocation> _locations;
    private readonly IRepository<WcsStation> _stations;
    private readonly IRepository<WcsPalletType> _palletTypes;
    private readonly IRepository<WcsMaterialType> _materialTypes;
    private readonly IRepository<WcsDevice> _devices;
    private readonly IRepository<WcsExecutorGroup> _executorGroups;
    private readonly IRepository<WcsCarModel> _carModels;
    private readonly IRepository<WcsCar> _cars;
    private readonly IRepository<WcsDictType> _dictTypes;

    private readonly Dictionary<WcsLookupKind, (DateTime At, IReadOnlyList<WcsOption> Items)> _cache = new();
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(30);
    private readonly object _sync = new();

    public WcsLookupService(
        IRepository<WcsWarehouse> warehouses,
        IRepository<WcsZone> zones,
        IRepository<WcsAisle> aisles,
        IRepository<WcsLocation> locations,
        IRepository<WcsStation> stations,
        IRepository<WcsPalletType> palletTypes,
        IRepository<WcsMaterialType> materialTypes,
        IRepository<WcsDevice> devices,
        IRepository<WcsExecutorGroup> executorGroups,
        IRepository<WcsCarModel> carModels,
        IRepository<WcsCar> cars,
        IRepository<WcsDictType> dictTypes)
    {
        _warehouses = warehouses;
        _zones = zones;
        _aisles = aisles;
        _locations = locations;
        _stations = stations;
        _palletTypes = palletTypes;
        _materialTypes = materialTypes;
        _devices = devices;
        _executorGroups = executorGroups;
        _carModels = carModels;
        _cars = cars;
        _dictTypes = dictTypes;
    }

    public void Invalidate()
    {
        lock (_sync) _cache.Clear();
    }

    public async Task<IReadOnlyList<WcsOption>> GetOptionsAsync(WcsLookupKind kind, CancellationToken cancellationToken = default)
    {
        if (kind == WcsLookupKind.None) return Array.Empty<WcsOption>();

        lock (_sync)
        {
            if (_cache.TryGetValue(kind, out var hit) && DateTime.Now - hit.At < CacheLifetime)
                return hit.Items;
        }

        IReadOnlyList<WcsOption> items;
        try
        {
            items = await LoadAsync(kind, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // 主数据表为空 / 库暂时不可达时，弹窗仍要能打开——退化成空候选而不是抛异常
            items = Array.Empty<WcsOption>();
        }

        lock (_sync) _cache[kind] = (DateTime.Now, items);
        return items;
    }

    private async Task<IReadOnlyList<WcsOption>> LoadAsync(WcsLookupKind kind, CancellationToken ct)
    {
        switch (kind)
        {
            case WcsLookupKind.Warehouse:
                return (await _warehouses.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new WcsOption(x.Code, $"{x.Code} {x.Name}".Trim()))
                    .ToList();

            case WcsLookupKind.Zone:
                return (await _zones.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new WcsOption(x.Code, $"{x.Code} {x.Name}".Trim()))
                    .ToList();

            case WcsLookupKind.Aisle:
                return (await _aisles.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new WcsOption(x.Code, $"{x.Code} {x.Name}".Trim()))
                    .ToList();

            case WcsLookupKind.Location:
                // 库位数量可达数万条，弹窗下拉只取前 500 条；精确选择走搜索框
                return (await _locations.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                    .Take(500)
                    .Select(x => new WcsOption(x.Code, x.Name.Length > 0 ? $"{x.Code} {x.Name}" : x.Code))
                    .ToList();

            case WcsLookupKind.Station:
                return (await _stations.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new WcsOption(x.Code, $"{x.Code} {x.Name}".Trim()))
                    .ToList();

            case WcsLookupKind.PalletType:
                return (await _palletTypes.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new WcsOption(x.Code, $"{x.Code} {x.Name}".Trim()))
                    .ToList();

            case WcsLookupKind.MaterialType:
                return (await _materialTypes.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new WcsOption(x.Code, $"{x.Code} {x.Name}".Trim()))
                    .ToList();

            case WcsLookupKind.Device:
                return (await _devices.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new WcsOption(x.Code, $"{x.Code} {x.Name}".Trim()))
                    .ToList();

            case WcsLookupKind.ExecutorGroup:
                return (await _executorGroups.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.Sort)
                    .Select(x => new WcsOption(x.Id.ToString(), x.Name))
                    .ToList();

            case WcsLookupKind.CarModel:
                return (await _carModels.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.Model, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new WcsOption(x.Model ?? string.Empty, $"{x.Brand} {x.Model}".Trim()))
                    .Where(x => x.Value.Length > 0)
                    .ToList();

            case WcsLookupKind.Car:
                return (await _cars.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new WcsOption(x.Code, x.Name.Length > 0 ? x.Name : x.Code))
                    .ToList();

            case WcsLookupKind.DictType:
                return (await _dictTypes.GetAllAsync(ct).ConfigureAwait(false))
                    .OrderBy(x => x.DictTypeCode, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new WcsOption(x.DictTypeCode, $"{x.Name} ({x.DictTypeCode})"))
                    .ToList();

            default:
                return Array.Empty<WcsOption>();
        }
    }
}
