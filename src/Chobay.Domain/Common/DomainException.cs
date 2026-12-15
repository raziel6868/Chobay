namespace Chobay.Domain.Common;

/// <summary>
/// Lỗi vi phạm quy tắc nghiệp vụ. <see cref="Code"/> là mã ổn định (vd "order.invalid_transition")
/// để API map sang HTTP status và để test kiểm tra đúng lý do bị từ chối.
/// </summary>
public class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
