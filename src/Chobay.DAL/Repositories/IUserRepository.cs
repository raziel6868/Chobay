using Chobay.Domain.Users;

namespace Chobay.DAL.Repositories;

public interface IUserRepository
{
    Task<User?> FindByIdAsync(int id);
    Task<User?> FindByEmailAsync(string normalizedEmail);
    Task<bool> EmailExistsAsync(string normalizedEmail);
    Task<Dictionary<int, string>> GetDisplayNamesAsync(IEnumerable<int> userIds);
    Task<List<User>> GetAllAsync();
    Task<int> CountAsync();
    Task<int> CountLockedAsync();
    Task AddAsync(User user);
    Task SaveChangesAsync();
}
