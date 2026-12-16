using Chobay.Api.Data;
using Chobay.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Repositories;

public class UserRepository(ChobayDbContext db) : IUserRepository
{
    public Task<User?> FindByIdAsync(int id)
        => db.Users.FindAsync(id).AsTask();

    public Task<User?> FindByEmailAsync(string normalizedEmail)
        => db.Users.SingleOrDefaultAsync(u => u.Email == normalizedEmail);

    public Task<bool> EmailExistsAsync(string normalizedEmail)
        => db.Users.AnyAsync(u => u.Email == normalizedEmail);

    public Task<bool> IsLockedAsync(int id, CancellationToken ct = default)
        => db.Users
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => u.IsLocked)
            .SingleOrDefaultAsync(ct);

    public async Task<Dictionary<int, string>> GetDisplayNamesAsync(IEnumerable<int> userIds)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0) return [];

        return await db.Users
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName);
    }

    public Task<List<User>> GetAllAsync()
        => db.Users.AsNoTracking().OrderBy(u => u.Id).ToListAsync();

    public Task<int> CountAsync()
        => db.Users.CountAsync();

    public Task<int> CountLockedAsync()
        => db.Users.CountAsync(u => u.IsLocked);

    public Task AddAsync(User user)
    {
        db.Users.Add(user);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync()
        => db.SaveChangesAsync();
}
