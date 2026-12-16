using Chobay.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Controllers;

public record CategoryDto(int Id, string Name);

[ApiController]
[Route("api/categories")]
public class CategoriesController(ChobayDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<CategoryDto>>> GetAll()
        => await db.Categories
            .OrderBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id, c.Name))
            .ToListAsync();
}
