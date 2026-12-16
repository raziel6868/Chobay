using Chobay.Domain.Common;

namespace Chobay.Domain.Listings;

// ============================================================================
// LÁT 1 – NGƯỜI 1 (Người bán & Sản phẩm)
// Bài giảng của thầy: GỘP "số lượng" và "còn kinh doanh" vào MỘT cột INT.
//
//   Raw >= 0  →  đang bán,  số lượng = Raw
//   Raw <  0  →  tạm ngừng, số lượng = ~Raw   (~x = -x - 1, lật toàn bộ bit)
//
//   Đang bán còn 9  →  9        Tạm ngừng còn 9  →  ~9 = -10
//   Đang bán còn 0  →  0        Tạm ngừng còn 0  →  ~0 = -1
//
// Vì sao ~n mà không dùng -n hay 10^-9?
//   * -n: không phân biệt được "đang bán còn 0" với "tạm ngừng còn 0" (cả hai đều là 0).
//   * 10^-9: phải đổi sang số thực chỉ để có "số âm nhỏ nhất" → so sánh bằng không an toàn.
//   * ~n chính là đối xứng qua trục -1/2, vẫn giữ kiểu số nguyên.
// Lợi ích lớn nhất: câu SQL giữ hàng  "WHERE Stock >= @n"  kiểm tra CÙNG LÚC
// "đang bán" và "đủ hàng" (tin tạm ngừng luôn âm nên tự động bị loại).
// ============================================================================

/// <summary>
/// Value object đóng gói cột Stock có dấu. Phần còn lại của code KHÔNG BAO GIỜ được tự đọc dấu của Raw,
/// mà phải đi qua IsActive / Quantity.
/// </summary>
public readonly record struct StockLevel
{
    /// <summary>Giá trị thô lưu trong DB.</summary>
    public int Raw { get; }

    private StockLevel(int raw) => Raw = raw;

    /// <summary>Dựng lại từ giá trị DB (dùng cho EF Core). Mọi số int đều hợp lệ.</summary>
    public static StockLevel FromRaw(int raw) => new(raw);

    /// <summary>Đang bán với số lượng <paramref name="quantity"/>. quantity &lt; 0 → DomainException "stock.negative".</summary>
    public static StockLevel Active(int quantity)
    {
        if (quantity < 0)
            throw new DomainException("stock.negative", "Số lượng tồn kho không được âm");
        return new(quantity);
    }

    /// <summary>Tạm ngừng với số lượng <paramref name="quantity"/>. quantity &lt; 0 → DomainException "stock.negative".</summary>
    public static StockLevel Paused(int quantity)
    {
        if (quantity < 0)
            throw new DomainException("stock.negative", "Số lượng tồn kho không được âm");
        // Lật bit ~quantity để lưu số lượng ở dạng số âm (vd 0 -> -1, 9 -> -10).
        return new(~quantity);
    }

    /// <summary>true nếu đang kinh doanh (Raw &gt;= 0).</summary>
    public bool IsActive => Raw >= 0;

    /// <summary>Số lượng thực tế, luôn &gt;= 0.</summary>
    public int Quantity => Raw >= 0 ? Raw : ~Raw;

    /// <summary>Chuyển sang tạm ngừng, GIỮ NGUYÊN số lượng. Đã tạm ngừng rồi thì không đổi gì.</summary>
    public StockLevel Pause() => IsActive ? new(~Raw) : this;

    /// <summary>Mở bán lại, GIỮ NGUYÊN số lượng. Đang bán rồi thì không đổi gì.</summary>
    public StockLevel Resume() => IsActive ? this : new(~Raw);

    /// <summary>
    /// Cộng thêm <paramref name="n"/> sản phẩm (nhập hàng / hoàn kho khi huỷ đơn), GIỮ NGUYÊN trạng thái bán/ngừng.
    /// BẪY: khi đang tạm ngừng, cộng số lượng nghĩa là Raw phải GIẢM. n &lt;= 0 → DomainException "stock.invalid_amount".
    /// </summary>
    public StockLevel Restock(int n)
    {
        if (n <= 0)
            throw new DomainException("stock.invalid_amount", "Số lượng nhập thêm phải lớn hơn 0");
        return IsActive ? Active(Quantity + n) : Paused(Quantity + n);
    }

    /// <summary>
    /// Trừ <paramref name="n"/> sản phẩm khi bán. Lỗi:
    ///   n &lt;= 0 → "stock.invalid_amount";  đang tạm ngừng → "stock.not_active";  không đủ → "stock.insufficient".
    /// </summary>
    public StockLevel Reserve(int n)
    {
        if (n <= 0)
            throw new DomainException("stock.invalid_amount", "Số lượng đặt mua phải lớn hơn 0");
        if (!IsActive)
            throw new DomainException("stock.not_active", "Sản phẩm đang tạm ngừng bán");
        if (n > Quantity)
            throw new DomainException("stock.insufficient", "Tồn kho không đủ");
        return new(Raw - n);
    }

    public override string ToString() => $"StockLevel(Raw={Raw})";
}
