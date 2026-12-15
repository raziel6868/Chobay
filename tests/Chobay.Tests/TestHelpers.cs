using Chobay.Domain.Common;

namespace Chobay.Tests;

public static class TestTime
{
    /// <summary>Mốc "bây giờ" cố định cho mọi unit test: 16/12/2026 08:00 UTC.</summary>
    public static readonly DateTime Now = new(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc);
}

public static class DomainAssert
{
    /// <summary>Khẳng định hành động bị từ chối bằng DomainException với ĐÚNG mã lỗi.</summary>
    public static void Throws(string expectedCode, Action act)
    {
        var ex = Assert.Throws<DomainException>(act);
        Assert.Equal(expectedCode, ex.Code);
    }
}
