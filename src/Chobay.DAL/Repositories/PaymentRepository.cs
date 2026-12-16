using Chobay.Api.Data;
using Chobay.Domain.Orders;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Chobay.DAL.Repositories;

public class PaymentRepository(ChobayDbContext db) : IPaymentRepository
{
    public Task<Payment?> FindByIdempotencyKeyAsync(string key)
        => db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.IdempotencyKey == key);

    public Task<Payment?> FindLatestSucceededByOrderAsync(int orderId)
        => db.Payments
            .AsNoTracking()
            .Where(p => p.OrderId == orderId && p.Status == PaymentStatus.Succeeded)
            .OrderByDescending(p => p.CreatedAtUtc)
            .FirstOrDefaultAsync();

    public Task AddAsync(Payment payment)
    {
        db.Payments.Add(payment);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync()
        => db.SaveChangesAsync();

    public bool IsUniqueConstraintViolation(Exception ex)
        => ex is SqlException { Number: 2601 or 2627 }
        || ex.InnerException is SqlException { Number: 2601 or 2627 };
}
