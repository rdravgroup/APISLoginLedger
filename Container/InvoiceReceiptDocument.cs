using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using store_app_apis.Repos.Models;

namespace store_app_apis.Container
{
    public class InvoiceReceiptDocument : IDocument
    {
        private readonly TblInvoiceHeader _invoice;

        public InvoiceReceiptDocument(TblInvoiceHeader invoice)
        {
            _invoice = invoice ?? throw new ArgumentNullException(nameof(invoice));
        }

        public DocumentMetadata GetMetadata() => DocumentMetadata.Default;

        public byte[] GeneratePdf()
        {
            return Document.Create(container => Compose(container)).GeneratePdf();
        }

        public void Compose(IDocumentContainer container)
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5);
                page.Margin(18);
                page.DefaultTextStyle(x => x.FontSize(9).FontFamily("Arial"));

                page.Content().Column(column =>
                {
                    column.Spacing(2);

                    column.Item().AlignCenter().Text(text =>
                    {
                        text.Span(_invoice.Company?.Name ?? "Business").SemiBold().FontSize(15);
                    });

                    if (!string.IsNullOrWhiteSpace(_invoice.Company?.AddressDetails))
                        column.Item().AlignCenter().Text(_invoice.Company.AddressDetails).FontSize(8);

                    var companyPhone = _invoice.Company?.MobileNo ?? _invoice.Company?.AlternateMobile ?? "";
                    if (!string.IsNullOrWhiteSpace(companyPhone))
                        column.Item().AlignCenter().Text($"Phone: {companyPhone}").FontSize(8);

                    column.Item().PaddingTop(4).Row(row =>
                    {
                        row.RelativeItem().Text($"Invoice No: {_invoice.DisplayInvNumber ?? _invoice.InvoiceNumber}").FontSize(8);
                        row.RelativeItem().AlignRight().Text($"Date: {_invoice.InvoiceDate:dd-MM-yyyy}").FontSize(8);
                    });

                    var customerName = _invoice.Customer?.Name ?? _invoice.Customer?.customer_company ?? "Customer";
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Text($"Customer: {customerName}").FontSize(8);
                        row.RelativeItem().AlignRight().Text($"Cashier: {_invoice.CreateBy ?? _invoice.UpdateBy ?? "N/A"}").FontSize(8);
                    });

                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Text($"Time: {_invoice.InvoiceDate:hh:mm tt}").FontSize(8);
                        row.RelativeItem().AlignRight().Text($"Mobile: {_invoice.Customer?.MobileNo ?? _invoice.Customer?.Phone ?? ""}").FontSize(8);
                    });

                    column.Item().LineHorizontal(1);

                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3.4f);
                            columns.ConstantColumn(30);
                            columns.ConstantColumn(40);
                            columns.ConstantColumn(45);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(CellStyle).Text("Item").SemiBold();
                            header.Cell().Element(CellStyle).AlignCenter().Text("Qty").SemiBold();
                            header.Cell().Element(CellStyle).AlignRight().Text("Rate").SemiBold();
                            header.Cell().Element(CellStyle).AlignRight().Text("Amount").SemiBold();
                        });

                        var items = _invoice.SalesItems?.OrderBy(i => i.RecId).ToList() ?? new List<TblSalesProductinfo>();
                        foreach (var item in items)
                        {
                            var productName = item.Product?.ProductName ?? item.ProductId;
                            var qty = item.Quantity ?? 0;
                            var rate = item.RateWithoutTax ?? item.RateWithTax ?? 0;
                            var amount = item.Amount ?? (qty * rate);

                            table.Cell().Element(CellStyle).Text(productName);
                            table.Cell().Element(CellStyle).AlignCenter().Text(qty.ToString("0.##"));
                            table.Cell().Element(CellStyle).AlignRight().Text(rate.ToString("0.00"));
                            table.Cell().Element(CellStyle).AlignRight().Text(amount.ToString("0.00"));
                        }
                    });

                    column.Item().LineHorizontal(1);

                    var subtotal = ComputeSubtotal();
                    var cgst = _invoice.CgstAmount ?? 0m;
                    var sgst = _invoice.SgstAmount ?? 0m;
                    var igst = _invoice.IgstAmount ?? 0m;
                    var grandTotal = _invoice.TotalAmount ?? subtotal + cgst + sgst + igst;
                    var discount = Math.Max(0m, subtotal - ( _invoice.TotalAmount ?? subtotal));

                    column.Item().Row(row =>
                    {
                        row.RelativeItem(2).Text("Subtotal").FontSize(8);
                        row.RelativeItem(1).AlignRight().Text(subtotal.ToString("0.00")).FontSize(8);
                    });

                    column.Item().Row(row =>
                    {
                        row.RelativeItem(2).Text("Discount").FontSize(8);
                        row.RelativeItem(1).AlignRight().Text($"-{discount:0.00}").FontSize(8);
                    });

                    column.Item().Row(row =>
                    {
                        row.RelativeItem(2).Text("CGST").FontSize(8);
                        row.RelativeItem(1).AlignRight().Text(cgst.ToString("0.00")).FontSize(8);
                    });

                    column.Item().Row(row =>
                    {
                        row.RelativeItem(2).Text("SGST").FontSize(8);
                        row.RelativeItem(1).AlignRight().Text(sgst.ToString("0.00")).FontSize(8);
                    });

                    if (igst > 0)
                    {
                        column.Item().Row(row =>
                        {
                            row.RelativeItem(2).Text("IGST").FontSize(8);
                            row.RelativeItem(1).AlignRight().Text(igst.ToString("0.00")).FontSize(8);
                        });
                    }

                    column.Item().LineHorizontal(1);

                    column.Item().Row(row =>
                    {
                        row.RelativeItem(2).Text("Grand Total").SemiBold().FontSize(8);
                        row.RelativeItem(1).AlignRight().Text(grandTotal.ToString("0.00")).SemiBold().FontSize(8);
                    });

                    column.Item().LineHorizontal(1);
                    column.Item().PaddingTop(6).Text($"Payment Mode: {(string.IsNullOrWhiteSpace(_invoice.DeliveryNote) ? "N/A" : _invoice.DeliveryNote)} (Txn ID: {(string.IsNullOrWhiteSpace(_invoice.Remark) ? "N/A" : _invoice.Remark)})").FontSize(8);
                    column.Item().PaddingTop(6).AlignCenter().Text("*** Thank You ***").SemiBold().FontSize(9);
                });
            });
        }

        private decimal ComputeSubtotal()
        {
            var items = _invoice.SalesItems ?? new List<TblSalesProductinfo>();
            decimal subtotal = 0m;
            foreach (var item in items)
            {
                var amount = item.Amount ?? ((item.Quantity ?? 0) * (item.RateWithoutTax ?? item.RateWithTax ?? 0));
                subtotal += amount;
            }

            if (subtotal == 0 && _invoice.TotalAmount.HasValue)
                subtotal = _invoice.TotalAmount.Value;

            return subtotal;
        }

        private static decimal ComputeDiscount(decimal subtotal)
        {
            return subtotal * 0.05m;
        }

        private static IContainer CellStyle(IContainer container)
        {
            return container
                .BorderVertical(0.3f)
                .BorderColor(Colors.Grey.Lighten2)
                .Padding(2);
        }
    }
}
