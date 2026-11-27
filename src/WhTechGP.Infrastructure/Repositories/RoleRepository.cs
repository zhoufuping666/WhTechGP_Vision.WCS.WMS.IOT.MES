using Dapper;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Data;

namespace WhTechGP.Infrastructure.Repositories;

public interface IRoleRepository : IRepository<Role>
{
    Task<IEnumerable<Role>> GetAllRolesAsync();
}

public class RoleRepository : Repository<Role>, IRoleRepository
{
    public RoleRepository(IUnitOfWork uow) : base(uow)
    {
    }

    public async Task<IEnumerable<Role>> GetAllRolesAsync()
    {
        return await _uow.Connection.QueryAsync<Role>(
            "SELECT * FROM roles ORDER BY Id ASC",
            transaction: _uow.Transaction);
    }
}
