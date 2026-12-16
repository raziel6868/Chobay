using Chobay.Api.DTOs;
using Chobay.Api.Repositories;

namespace Chobay.Api.Services;

public interface ICategoryService
{
    Task<List<CategoryDto>> GetAllAsync();
}

public class CategoryService(ICategoryRepository categories) : ICategoryService
{
    public async Task<List<CategoryDto>> GetAllAsync()
    {
        var list = await categories.GetAllAsync();
        return list.Select(c => new CategoryDto(c.Id, c.Name)).ToList();
    }
}
