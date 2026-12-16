using Chobay.Domain.Orders;

namespace Chobay.DAL.Repositories;

public interface IPaymentRepository
{
    Task<Payment?> FindByIdempotencyKeyAsync(string key);
    Task<Payment?> FindLatestSucceededByOrderAsync(int orderId);
    Task AddAsync(Payment payment);
    Task SaveChangesAsync();
    bool IsUniqueConstraintViolation(Exception ex);
}
