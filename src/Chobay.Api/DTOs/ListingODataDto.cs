namespace Chobay.Api.DTOs;

public class ListingODataDto
{
    public int Id { get; set; }
    public int SellerId { get; set; }
    public string SellerName { get; set; } = "";
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public string Title { get; set; } = "";
    public string Condition { get; set; } = "";
    public decimal ShippingFee { get; set; }
    public int Quantity { get; set; }
    public decimal CurrentPrice { get; set; }
    public decimal? PreviousPrice { get; set; }
    public decimal? DiscountReferencePrice { get; set; }
    public string? ThumbnailUrl { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
