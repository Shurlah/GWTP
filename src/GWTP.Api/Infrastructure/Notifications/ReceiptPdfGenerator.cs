using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GWTP.Api.Infrastructure.Notifications;

public record ReceiptPdfData(
    string ReceiptNumber,
    string WinnerName,
    string MaskedNIN,
    string WinnerEmail,
    decimal GrossWinnings,
    decimal TaxRate,
    decimal WithholdingTax,
    decimal NetPayout,
    string TaxAuthorityName,
    string OperatorName,
    string StateCode,
    DateTime IssuedAt);

public class ReceiptPdfGenerator
{
    public byte[] Generate(ReceiptPdfData d)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(2, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily(Fonts.Arial));

                // ── Header ────────────────────────────────────────────────────
                page.Header()
                    .PaddingBottom(12)
                    .BorderBottom(1)
                    .BorderColor(Colors.Grey.Medium)
                    .Row(row =>
                    {
                        row.RelativeItem().Column(col =>
                        {
                            col.Item().Text("WITHHOLDING TAX RECEIPT")
                               .Bold().FontSize(16).FontColor(Colors.Grey.Darken4);
                            col.Item().Text(d.TaxAuthorityName)
                               .FontSize(11).FontColor(Colors.Grey.Darken2);
                        });
                        row.ConstantItem(180).AlignRight().Column(col =>
                        {
                            col.Item().Text(d.ReceiptNumber).SemiBold().FontSize(11);
                            col.Item().Text(d.IssuedAt.ToString("dd MMMM yyyy"))
                               .FontColor(Colors.Grey.Darken2);
                        });
                    });

                // ── Content ───────────────────────────────────────────────────
                page.Content().PaddingTop(20).Column(column =>
                {
                    // Winner section
                    column.Item().Text("Winner Information")
                        .SemiBold().FontSize(12).FontColor(Colors.Grey.Darken4);
                    column.Item().PaddingTop(6).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(3);
                        });
                        LabelValue(table, "Full Name", d.WinnerName);
                        LabelValue(table, "NIN (Masked)", d.MaskedNIN);
                        LabelValue(table, "Email", d.WinnerEmail);
                    });

                    column.Item().PaddingTop(20).Text("Tax Computation")
                        .SemiBold().FontSize(12).FontColor(Colors.Grey.Darken4);
                    column.Item().PaddingTop(6).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(3);
                            cols.RelativeColumn(2);
                        });
                        AmountRow(table, "Gross Winnings (NGN)", d.GrossWinnings);
                        AmountRow(table, $"Withholding Tax Rate ({d.TaxRate:P0})", null);
                        AmountRow(table, "Withholding Tax Deducted (NGN)", d.WithholdingTax);
                        AmountRow(table, "Net Payout to Winner (NGN)", d.NetPayout);
                    });

                    column.Item().PaddingTop(24).BorderTop(1).BorderColor(Colors.Grey.Lighten2)
                        .PaddingTop(10).Column(note =>
                        {
                            note.Item().Text(
                                "This receipt is issued in compliance with the JTB Withholding Tax Regulations 2024 " +
                                "and the Nigerian Tax Administration Act (NTAA) 2025.")
                                .FontSize(9).FontColor(Colors.Grey.Darken1).Italic();
                        });
                });

                // ── Footer ────────────────────────────────────────────────────
                page.Footer().AlignCenter().PaddingTop(10)
                    .Text(t =>
                    {
                        t.Span("Processed by: ").SemiBold();
                        t.Span(d.OperatorName);
                        t.Span("   |   Gaming Withholding Tax Platform (GWTP)");
                    });
            });
        }).GeneratePdf();
    }

    private static void LabelValue(TableDescriptor table, string label, string value)
    {
        table.Cell().Padding(4).Text(label).SemiBold();
        table.Cell().Padding(4).Text(value);
    }

    private static void AmountRow(TableDescriptor table, string label, decimal? amount)
    {
        table.Cell().Padding(4).Text(label);
        table.Cell().Padding(4).AlignRight()
            .Text(amount.HasValue ? $"₦ {amount.Value:N2}" : "");
    }
}
