using Chobay.Api.DTOs;
using Chobay.Api.Repositories;
using Chobay.Domain.Users;

namespace Chobay.Api.Services;

public interface IAddressService
{
    Task<List<AddressDto>> GetMineAsync(int userId);
    Task<AddressDto> CreateAsync(int userId, CreateAddressRequest req);
}

public class AddressService(IAddressRepository addresses) : IAddressService
{
    public async Task<List<AddressDto>> GetMineAsync(int userId)
    {
        var list = await addresses.GetByUserAsync(userId);
        return list.Select(a => new AddressDto(a.Id, a.FullName, a.Phone, a.Line, a.City, a.IsDefault, a.ToSnapshot())).ToList();
    }

    public async Task<AddressDto> CreateAsync(int userId, CreateAddressRequest req)
    {
        if (req.IsDefault)
            await addresses.ClearDefaultAsync(userId);

        var addr = new Address
        {
            UserId = userId,
            FullName = req.FullName.Trim(),
            Phone = req.Phone.Trim(),
            Line = req.Line.Trim(),
            City = req.City.Trim(),
            IsDefault = req.IsDefault,
        };

        await addresses.AddAsync(addr);
        await addresses.SaveChangesAsync();

        return new AddressDto(addr.Id, addr.FullName, addr.Phone, addr.Line, addr.City, addr.IsDefault, addr.ToSnapshot());
    }
}
