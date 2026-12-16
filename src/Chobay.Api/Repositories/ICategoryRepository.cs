using Chobay.Domain.Listings;

namespace Chobay.Api.Repositories;

public interface ICategoryRepository
{
    Task<List<Category>> GetAllAsync();
    Task<bool> ExistsAsync(int id);
    Task<string?> GetNameByIdAsync(int id);
    Task<Dictionary<int, string>> GetNameMapAsync();
}
