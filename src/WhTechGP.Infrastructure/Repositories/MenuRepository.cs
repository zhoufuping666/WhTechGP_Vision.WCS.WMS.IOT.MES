using Dapper;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Data;

namespace WhTechGP.Infrastructure.Repositories;

public interface IMenuRepository : IRepository<Menu>
{
    Task<IEnumerable<Menu>> GetAllMenusAsync();
}

public class MenuRepository : Repository<Menu>, IMenuRepository
{
    public MenuRepository(IUnitOfWork uow) : base(uow)
    {
    }

    public async Task<IEnumerable<Menu>> GetAllMenusAsync()
    {
        return await _uow.Connection.QueryAsync<Menu>(
            "SELECT * FROM menus ORDER BY Sort ASC, Id ASC",
            transaction: _uow.Transaction);
    }
}
