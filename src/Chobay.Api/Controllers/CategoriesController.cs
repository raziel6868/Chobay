using Chobay.BLL.DTOs;
using Chobay.BLL.Services;
using Microsoft.AspNetCore.Mvc;

namespace Chobay.Api.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController(ICategoryService categories) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<CategoryDto>>> GetAll()
        => await categories.GetAllAsync();
}
