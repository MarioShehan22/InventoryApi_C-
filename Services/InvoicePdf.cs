using System.Globalization;
using InventoryApi.Dtos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InventoryApi.Services;

public static class InvoicePdf
{
    private static string Money(decimal value, string currency) =>
        $"{currency} {value.ToString("N2", CultureInfo.InvariantCulture)}";

    private static IContainer HeaderCell(IContainer container) =>
        container.Background(Colors.Grey.Lighten3).Padding(5).DefaultTextStyle(x => x.SemiBold());

    private static IContainer BodyCell(IContainer container) =>
        container.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(5);

    public static byte[] Build(InvoiceResponse invoice, CompanyInfo company)
    {
        var cur = company.Currency;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text(company.Name).FontSize(18).Bold();
                        col.Item().Text(company.Address);
                        col.Item().Text($"{company.Phone}  {company.Email}");
                    });

                    row.ConstantItem(190).Column(col =>
                    {
                        col.Item().AlignRight().Text("INVOICE").FontSize(20).Bold();
                        col.Item().AlignRight().Text(invoice.Number).SemiBold();
                        col.Item().AlignRight().Text($"Date: {invoice.IssueDate:yyyy-MM-dd}");
                        col.Item().AlignRight().Text($"Due: {invoice.DueDate:yyyy-MM-dd}");
                        col.Item().AlignRight().Text($"Status: {invoice.Status}");
                    });
                });

                page.Content().PaddingVertical(15).Column(col =>
                {
                    col.Spacing(12);

                    col.Item().Column(c =>
                    {
                        c.Item().Text("Bill to").SemiBold();
                        c.Item().Text(invoice.Customer?.Name ?? "Walk-in customer");
                        if (!string.IsNullOrWhiteSpace(invoice.Customer?.Address)) c.Item().Text(invoice.Customer!.Address!);
                        if (!string.IsNullOrWhiteSpace(invoice.Customer?.Phone)) c.Item().Text(invoice.Customer!.Phone!);
                        if (!string.IsNullOrWhiteSpace(invoice.Customer?.TaxId)) c.Item().Text("Tax ID: " + invoice.Customer!.TaxId);
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cd =>
                        {
                            cd.ConstantColumn(28);
                            cd.RelativeColumn(4);
                            cd.RelativeColumn(1);
                            cd.RelativeColumn(1.6f);
                            cd.RelativeColumn(1.8f);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Element(HeaderCell).Text("#");
                            h.Cell().Element(HeaderCell).Text("Item");
                            h.Cell().Element(HeaderCell).AlignRight().Text("Qty");
                            h.Cell().Element(HeaderCell).AlignRight().Text("Unit price");
                            h.Cell().Element(HeaderCell).AlignRight().Text("Total");
                        });

                        var n = 1;
                        foreach (var line in invoice.Lines)
                        {
                            table.Cell().Element(BodyCell).Text(n++.ToString());
                            table.Cell().Element(BodyCell).Text($"{line.ProductName} ({line.ProductSku})");
                            table.Cell().Element(BodyCell).AlignRight().Text(line.Quantity.ToString());
                            table.Cell().Element(BodyCell).AlignRight().Text(line.UnitPrice.ToString("N2", CultureInfo.InvariantCulture));
                            table.Cell().Element(BodyCell).AlignRight().Text(line.LineTotal.ToString("N2", CultureInfo.InvariantCulture));
                        }
                    });

                    col.Item().AlignRight().Column(t =>
                    {
                        t.Item().Text($"Subtotal: {Money(invoice.SubTotal, cur)}");
                        if (invoice.DiscountAmount > 0)
                            t.Item().Text($"Discount: -{Money(invoice.DiscountAmount, cur)}");
                        if (invoice.TaxRate > 0)
                            t.Item().Text($"Tax ({invoice.TaxRate:0.##}%): {Money(invoice.TaxAmount, cur)}");
                        t.Item().Text($"Total: {Money(invoice.Total, cur)}").Bold().FontSize(12);
                        t.Item().Text($"Paid: {Money(invoice.AmountPaid, cur)}");
                        t.Item().Text($"Balance due: {Money(invoice.Balance, cur)}").SemiBold();
                    });
                });

                page.Footer().AlignCenter().Text("Thank you for your business.").FontSize(9).FontColor(Colors.Grey.Darken1);
            });
        }).GeneratePdf();
    }
}
