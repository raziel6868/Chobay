using System.ComponentModel.DataAnnotations;
using Chobay.Api.Auth;
using Chobay.Api.Data;
using Chobay.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chobay.Api.Controllers;

public record AddressDto(int Id, string FullName, string Phone, string Line, string City, bool IsDefault, string Snapshot);

public record CreateAddressRequest(
    [Required, MaxLength(100)] string FullName,
    [Required, MaxLength(20)] string Phone,
    [Required, MaxLength(200)] string Line,
    [Required, MaxLength(100)] string City,
    bool IsDefault = false);

[ApiController]
[Authorize]
[Route("api/addresses")]
public class AddressesController(ChobayDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AddressDto>>> GetMine()
    {
        var userId = User.GetUserId();
        var list = await db.Addresses
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.Id)
            .ToListAsync();

        return list.Select(a => new AddressDto(a.Id, a.FullName, a.Phone, a.Line, a.City, a.IsDefault, a.ToSnapshot())).ToList();
    }

    [HttpPost]
    public async Task<ActionResult<AddressDto>> Create(CreateAddressRequest req)
    {
        var userId = User.GetUserId();
        if (req.IsDefault)
        {
            await db.Addresses
                .Where(a => a.UserId == userId && a.IsDefault)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDefault, false));
        }

        var addr = new Address
        {
            UserId = userId,
            FullName = req.FullName.Trim(),
            Phone = req.Phone.Trim(),
            Line = req.Line.Trim(),
            City = req.City.Trim(),
            IsDefault = req.IsDefault,
        };
        db.Addresses.Add(addr);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetMine), new AddressDto(addr.Id, addr.FullName, addr.Phone, addr.Line, addr.City, addr.IsDefault, addr.ToSnapshot()));
    }
}
