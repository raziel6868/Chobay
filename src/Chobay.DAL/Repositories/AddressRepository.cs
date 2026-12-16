using Chobay.Api.Data;
using Chobay.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Chobay.DAL.Repositories;

public class AddressRepository(ChobayDbContext db) : IAddressRepository
{
    public Task<List<Address>> GetByUserAsync(int userId)
        => db.Addresses
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .ToListAsync();

    public Task<Address?> FindOwnedAsync(int id, int userId)
        => db.Addresses
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == id && a.UserId == userId);

    public Task ClearDefaultAsync(int userId)
        => db.Addresses
            .Where(a => a.UserId == userId && a.IsDefault)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDefault, false));

    public Task AddAsync(Address address)
    {
        db.Addresses.Add(address);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync()
        => db.SaveChangesAsync();
}
