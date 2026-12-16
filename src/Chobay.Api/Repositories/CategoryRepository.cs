using Chobay.Api.Data;
using Chobay.Domain.Listings;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Repositories;

public class CategoryRepository(ChobayDbContext db) : ICategoryRepository
{
    public Task<List<Category>> GetAllAsync()
        => db.Categories.AsNoTracking().OrderBy(c => c.Id).ToListAsync();

    public Task<bool> ExistsAsync(int id)
        => db.Categories.AnyAsync(c => c.Id == id);

    public Task<string?> GetNameByIdAsync(int id)
        => db.Categories.AsNoTracking().Where(c => c.Id == id).Select(c => c.Name).SingleOrDefaultAsync();

    public Task<Dictionary<int, string>> GetNameMapAsync()
        => db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);
}
