using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using store_app_apis.Repos.Models;

namespace store_app_apis.Container;

public sealed class PosReceiptPreviewDocument : IDocument
{
    private readonly IReadOnlyList<string> _lines;

    public PosReceiptPreviewDocument(TblInvoiceHeader invoice, EscPosReceiptService receiptService)
    {
        _lines = receiptService.BuildReceiptText(invoice).Split('\n').ToList();
    }

    public DocumentMetadata GetMetadata() => DocumentMetadata.Default;

    public byte[] GeneratePdf() => Document.Create(Compose).GeneratePdf();

    public void Compose(IDocumentContainer container)
    {
        var height = Math.Max(340, 150 + (_lines.Count * 11));
        container.Page(page =>
        {
            page.Size(new PageSize(226.77f, height));
            page.Margin(4);
            page.DefaultTextStyle(text => text.FontFamily("Courier New").FontSize(7));
            page.Content().Column(column =>
            {
                column.Spacing(0);
                foreach (var line in _lines)
                {
                    var currentLine = line;
                    column.Item().Text(text =>
                    {
                        if (currentLine.Contains("GST INVOICE") || currentLine.Contains("G.TOTAL"))
                            text.Span(currentLine).SemiBold();
                        else
                            text.Span(currentLine);
                    });
                }
            });
        });
    }
}