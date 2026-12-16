namespace Chobay.Api.Infrastructure;

/// <summary>
/// Thông tin tài khoản ngân hàng nhận tiền trung gian (Escrow) để sinh mã VietQR chuẩn NAPAS 247.
/// </summary>
public sealed class VietQrOptions
{
    public string BankCode { get; set; } = "MB";
    public string BankName { get; set; } = "MB Bank (Ngân hàng Quân Đội)";
    public string AccountNo { get; set; } = "0988123456";
    public string AccountName { get; set; } = "CHOBAY ESCROW";
    public string Template { get; set; } = "compact2";

    public string BuildQrImageUrl(decimal amount, string transferContent)
    {
        var vndAmount = (long)Math.Round(amount, 0, MidpointRounding.AwayFromZero);
        var bank = Uri.EscapeDataString(BankCode.Trim());
        var acc = Uri.EscapeDataString(AccountNo.Trim());
        var tpl = Uri.EscapeDataString(Template.Trim());
        return $"https://img.vietqr.io/image/{bank}-{acc}-{tpl}.png?amount={vndAmount}&addInfo={Uri.EscapeDataString(transferContent)}&accountName={Uri.EscapeDataString(AccountName.Trim())}";
    }
}
