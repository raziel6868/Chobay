using Chobay.Domain.Users;

namespace Chobay.Api.Repositories;

public interface IAddressRepository
{
    Task<List<Address>> GetByUserAsync(int userId);
    Task<Address?> FindOwnedAsync(int id, int userId);
    Task ClearDefaultAsync(int userId);
    Task AddAsync(Address address);
    Task SaveChangesAsync();
}
