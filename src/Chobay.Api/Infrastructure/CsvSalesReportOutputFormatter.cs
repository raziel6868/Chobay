using System.Globalization;
using System.Text;
using Chobay.Domain.Orders;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.Net.Http.Headers;

namespace Chobay.Api.Infrastructure;

public record SalesReportRow(
    int OrderId,
    DateTime CreatedAtUtc,
    OrderStatus Status,
    decimal Subtotal,
    decimal ShippingFee,
    decimal Total,
    int ItemCount);

/// <summary>
/// Custom OutputFormatter (PRN232 Ch3 Content Negotiation):
/// khi client gửi header Accept: text/csv, tự động xuất danh sách SalesReportRow thành CSV UTF-8.
/// </summary>
public sealed class CsvSalesReportOutputFormatter : TextOutputFormatter
{
    public CsvSalesReportOutputFormatter()
    {
        SupportedMediaTypes.Add(MediaTypeHeaderValue.Parse("text/csv"));
        SupportedEncodings.Add(new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    protected override bool CanWriteType(Type? type)
        => typeof(IEnumerable<SalesReportRow>).IsAssignableFrom(type);

    public override async Task WriteResponseBodyAsync(OutputFormatterWriteContext context, Encoding selectedEncoding)
    {
        var sb = new StringBuilder();
        sb.AppendLine("OrderId,CreatedAtUtc,Status,Subtotal,ShippingFee,Total,ItemCount");

        if (context.Object is IEnumerable<SalesReportRow> rows)
        {
            foreach (var r in rows)
            {
                sb.Append(r.OrderId.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(EscapeCsv(r.CreatedAtUtc.ToString("O", CultureInfo.InvariantCulture))).Append(',')
                  .Append(EscapeCsv(r.Status.ToString())).Append(',')
                  .Append(r.Subtotal.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.ShippingFee.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.Total.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.ItemCount.ToString(CultureInfo.InvariantCulture))
                  .AppendLine();
            }
        }

        await context.HttpContext.Response.WriteAsync(sb.ToString(), selectedEncoding, context.HttpContext.RequestAborted);
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}
