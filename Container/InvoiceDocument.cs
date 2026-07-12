using System.Globalization;
using System.Linq;
using DocumentFormat.OpenXml.Office2013.Drawing.ChartStyle;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SkiaSharp;
using store_app_apis.Models;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using store_app_apis.Service;
using static QuestPDF.Helpers.Colors;


namespace store_app_apis.Container
{
    public class InvoiceDocument : IDocument
    {
        // public static Image LogoImage { get; } = Image.FromFile(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "upload", "common", "logo.png"));
        TextStyle defaultTextStyle = TextStyle.Default.FontSize(10);
        public TblInvoiceHeader Model { get; }
        private readonly BarcodeQRCodeService _barcodeQRCodeService;
        private readonly TrueBarcodeService _trueBarcodeService;
        private byte[] _barcodeImage = Array.Empty<byte>();
        private byte[] _qrCodeImage = Array.Empty<byte>();

        public InvoiceDocument(TblInvoiceHeader model)
        {
            Model = model;
            _barcodeQRCodeService = new BarcodeQRCodeService();
            _trueBarcodeService = new TrueBarcodeService();

            try
            {
                // Use TrueBarcodeService for a real Code128 barcode with invoice number
                var invoiceNumber = model.InvoiceNumber ?? "";
                System.Diagnostics.Debug.WriteLine($"[InvoiceDocument] Generating barcode for invoice: {invoiceNumber}");
                
                _barcodeImage = _trueBarcodeService.GenerateCode128Barcode(invoiceNumber, 300, 80);
                
                System.Diagnostics.Debug.WriteLine($"[InvoiceDocument] Barcode generated successfully. Size: {_barcodeImage?.Length ?? 0} bytes");
                
                // QR code disabled - using barcode only
                _qrCodeImage = Array.Empty<byte>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[InvoiceDocument] ERROR generating barcode: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"[InvoiceDocument] Inner exception: {ex.InnerException?.Message}");
                System.Diagnostics.Debug.WriteLine($"[InvoiceDocument] Stack trace: {ex.StackTrace}");
                _barcodeImage = Array.Empty<byte>();
                _qrCodeImage = Array.Empty<byte>();
            }
        }
        public DocumentMetadata GetMetadata() => DocumentMetadata.Default;
        public void Compose(IDocumentContainer container)
        {
            container
                .Page(page =>
                {
                    page.Margin(35);
                    //page.PageColor(Colors.White);
                    page.Header().Element(ComposeHeader);
                    page.Content().Element(ComposeContentSellerInvoiceDetails);
                    page.Footer().AlignCenter().Text(text =>
                    {
                        text.CurrentPageNumber();
                        text.Span(" / ");
                        text.TotalPages();
                        text.DefaultTextStyle(defaultTextStyle);
                    });
                });
        }

        //byte[] GetLogoByteArray()
        //{
        //    var logoPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "upload", "common", "logo.png");
        //    return File.ReadAllBytes(logoPath);  // ✅ Read image as a byte array
        //}

        byte[] GetLogoByteArray()
        {
            try
            {
                var webRoot = Directory.GetCurrentDirectory();
                var safePath = Path.Combine(webRoot, "wwwroot", "upload", "common", "logo.png");
                var fullPath = Path.GetFullPath(safePath);

                if (!fullPath.StartsWith(webRoot, StringComparison.OrdinalIgnoreCase))
                    throw new UnauthorizedAccessException("Invalid path");

                return File.Exists(fullPath)
                    ? File.ReadAllBytes(fullPath)
                    : Array.Empty<byte>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error reading logo: {ex.Message}");
                return Array.Empty<byte>();
            }
        }

        // Convert QuestPDF Image to byte array
        //byte[] ConvertImageToByteArray(SKImage skImage)
        //{
        //    using (var data = skImage.Encode(SKEncodedImageFormat.Png, 100))
        //    {
        //        return data.ToArray();
        //    }
        //}

        void ComposeHeader(IContainer container)
        {
            container.Row(row =>
            {
                row.Spacing(15);

                // LEFT: Invoice details
                row.RelativeItem(0.6f).Column(leftColumn =>
                {
                    // Invoice number
                    leftColumn.Item().Text($"Invoice #{Model.DisplayInvNumber}")
                        .FontSize(12).SemiBold().FontColor(Colors.Blue.Medium);

                    // Invoice date
                    leftColumn.Item().Text(text =>
                    {
                        text.Span("Invoice date: ").SemiBold();
                        text.Span($"{Model.InvoiceDate:d}");
                        text.DefaultTextStyle(defaultTextStyle);
                    });
                });

                // RIGHT: Barcode in top right corner
                row.RelativeItem(0.4f).AlignRight().Column(rightColumn =>
                {
                    // Display barcode if available
                    if (_barcodeImage != null && _barcodeImage.Length > 0)
                    {
                        rightColumn.Item()
                            .Width(140).Height(70)
                            .Image(_barcodeImage);
                        //rightColumn.Item()
                        //    .Text("Barcode")
                        //    .FontSize(6).FontColor(Colors.Grey.Darken2);
                    }
                    else
                    {
                        // Debug: Show placeholder
                        rightColumn.Item()
                            .Width(140).Height(70)
                            .Background(Colors.Orange.Lighten4)
                            .Border(1)
                            .BorderColor(Colors.Orange.Darken2);
                        
                        rightColumn.Item()
                            .Text("No Barcode")
                            .FontSize(6).FontColor(Colors.Orange.Darken2);
                    }
                });
            });
        }

        void ComposeContentSellerInvoiceDetails(IContainer container)
        {
            container.PaddingTop(2).PaddingBottom(5).Border(2f) // Minimal top padding, normal bottom
                                         .BorderColor(Colors.Grey.Lighten4) // Set border color
                                         .Column(column =>
{
    // 1st row (Service Provider & Buyer Side by Side)
    column.Item().Row(row =>
    {
        row.Spacing(5);
        // Left box (50% - Service Provider)
        row.RelativeItem(0.5f).Container()
            .Background(Colors.White)
            .Padding(8).DefaultTextStyle(defaultTextStyle)
            .Element(ComposeContentSeller);

        // Right box (50% - Service Recipient/Buyer)
        row.RelativeItem(0.5f).Container()
            .Background(Colors.White)
            .Padding(8).DefaultTextStyle(defaultTextStyle)
            .Element(c => ComposeContentCustomer(c));
    });
    
    // 2nd row (Items Table)
    column.Item().Row(row =>
    {
        row.RelativeItem(1.0f).Container()
            .Background(Colors.White)
            .Padding(3).DefaultTextStyle(defaultTextStyle)
            .Element(ComposeContentTables);
    });
    
    // 3rd row (Grand Total)
    column.Item().Row(row =>
    {
        row.RelativeItem(1.0f).Container()
            .Background(Colors.White)
            .Padding(3).DefaultTextStyle(defaultTextStyle)
            .Element(ComposeContentGrandTotal);
    });
    
    // 4th row (Tax Details)
    column.Item().Row(row =>
    {
        row.RelativeItem(1.0f).Container()
            .Background(Colors.White)
            .Padding(3).DefaultTextStyle(defaultTextStyle)
            .Element(ComposeContentTaxDetails);
    });
    
    //// 5th row (Account Details)
    //column.Item().Row(row =>
    //{
    //    row.RelativeItem(1.0f).Container()
    //        .Background(Colors.White)
    //        .Padding(3).DefaultTextStyle(defaultTextStyle)
    //        .Element(ComposeContentAccountDetails);
    //});
    
    // 6th row (Declaration and Signatory)
    column.Item().Row(row =>
    {
        row.RelativeItem(1.0f).Container()
            .Background(Colors.White)
            .Padding(3).DefaultTextStyle(defaultTextStyle)
            .Element(ComposeContentDeclarationAndSignatory);
    });
    
    // 7th row (Dispatch Details - Bottom, Single Line, 7px Font)
    column.Item().Row(row =>
    {
        row.RelativeItem(1.0f).Container()
            .Background(Colors.White)
            .Padding(3).DefaultTextStyle(defaultTextStyle)
            .Element(ComposeContentDispatchDetails);
    });

});
        }
        void ComposeContentSeller(IContainer container)
        {
            container.PaddingVertical(1).Column(column =>
            {
                column.Spacing(1);
                if (Model?.Company != null)
                {
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Component(new AddressComponent("Service provider details", Model.Company));
                    });
                }
                else
                {
                    column.Item().Text("Company information not available").FontSize(8).FontColor(Colors.Grey.Darken2);
                }
            });
        }
        void ComposeContentInvoiceDetails(IContainer container)
        {
            // This method is no longer used - dispatch details moved to bottom
        }

        void ComposeContentDispatchDetails(IContainer container)
        {
            container.PaddingVertical(2).Row(row =>
            {
                row.RelativeItem().Container()
                    .Border(0.5f).BorderColor(Colors.Grey.Lighten4)
                    .Padding(3).AlignLeft()
                    .Text(text =>
                    {
                        text.Span("Dispatch Details: ").SemiBold().FontSize(7);
                        text.Span($"Invoice Year: {(string.IsNullOrEmpty(Model.InvoiceYear) ? "N/A" : Model.InvoiceYear)} | ").FontSize(7);
                        text.Span($"Delivery Note: {(string.IsNullOrEmpty(Model.DeliveryNote) ? "N/A" : Model.DeliveryNote)} | ").FontSize(7);
                        text.Span($"Dispatched Through: {(string.IsNullOrEmpty(Model.DispatchedThrough) ? "N/A" : Model.DispatchedThrough)} | ").FontSize(7);
                        text.Span($"Remark: {(string.IsNullOrEmpty(Model.Remark) ? "N/A" : Model.Remark)}").FontSize(7);
                    });
            });
        }

        void ComposeContentCustomer(IContainer container)
        {
            container.PaddingVertical(1).Column(column =>
            {
                column.Spacing(1);
                if (Model?.Customer != null)
                {
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Component(new AddressComponent("Service recipient details/Buyer", Model.Customer));
                    });
                }
                else
                {
                    column.Item().Text("Customer information not available").FontSize(9).FontColor(Colors.Grey.Darken2);
                }
            });
        }

        void ComposeContentTables(IContainer container)
        {
            container.Column(column =>
            {
                column.Spacing(2);

                // ✅ Check if SalesItems collection has any items
                var items = Model.SalesItems ?? new List<TblSalesProductinfo>();

                if (items.Count > 0)
                {
                    // ✅ Render the table with sales items
                    column.Item().Element(c => ComposeTable(c, items.ToList()));
                }
                else
                {
                    // ✅ Show message if no items
                    column.Item()
                        .PaddingVertical(20)
                        .AlignCenter()
                        .Text("No items available")
                        .FontSize(10)
                        .FontColor(Colors.Grey.Darken2);
                }
            });
        }
        void ComposeContentGrandTotal(IContainer container)
        {
            // Always calculate totals on-the-fly
            decimal totalTaxable = CalculateTotalAmount(); // No change
            decimal cgstAmount = CalculateCgstAmount(); // No change
            decimal sgstAmount = CalculateSgstAmount(); // No change
            decimal totalGst = cgstAmount + sgstAmount; // No change
            decimal grandTotal = totalTaxable + totalGst; // No change

            container.PaddingVertical(1f).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(2); // Labels (left side)
                    columns.RelativeColumn(1); // Amounts (right-aligned)
                });

                // Apply border and light shadow effect for the first three rows
                var borderedStyle = TextStyle.Default.FontSize(8).FontColor(Colors.Black);
                var borderedStylebold = TextStyle.Default.FontSize(9).FontColor(Colors.Black).SemiBold();

                table.Cell().Border(0.5f).BorderColor(Colors.Brown.Lighten5).Background(Colors.Brown.Lighten5)
                    .Padding(4).AlignRight().Text("Total Taxable Amount").Style(borderedStyle);
                table.Cell().Border(0.5f).BorderColor(Colors.Brown.Lighten4).Background(Colors.Brown.Lighten5)
                    .Padding(4).AlignRight().Text($"₹{totalTaxable:F2}").Style(borderedStyle);

                table.Cell().Border(0.5f).BorderColor(Colors.Brown.Lighten5).Background(Colors.Brown.Lighten5) // No change
                    .Padding(4).AlignRight().Text("Total CGST").Style(borderedStyle); // Changed label
                table.Cell().Border(0.5f).BorderColor(Colors.Brown.Lighten4).Background(Colors.Brown.Lighten5) // No change
                    .Padding(4).AlignRight().Text($"₹{cgstAmount:F2}").Style(borderedStyle); // Changed value

                table.Cell().Border(0.5f).BorderColor(Colors.Brown.Lighten5).Background(Colors.Brown.Lighten5) // No change
                    .Padding(4).AlignRight().Text("Total SGST").Style(borderedStyle); // Changed label
                table.Cell().Border(0.5f).BorderColor(Colors.Brown.Lighten4).Background(Colors.Brown.Lighten5) // No change
                    .Padding(4).AlignRight().Text($"₹{sgstAmount:F2}").Style(borderedStyle); // Changed value

                table.Cell().Border(0.5f).BorderColor(Colors.Brown.Lighten5).Background(Colors.Brown.Lighten5) // No change
                    .Padding(4).AlignRight().Text("Total GST (CGST+SGST)").Style(borderedStyle); // No change
                table.Cell().Border(0.5f).BorderColor(Colors.Brown.Lighten4).Background(Colors.Brown.Lighten5) // No change
                    .Padding(4).AlignRight().Text($"₹{totalGst:F2}").Style(borderedStyle); // No change

                table.Cell().Border(0.5f).BorderColor(Colors.Brown.Lighten5).Background(Colors.Brown.Lighten5) // No change
                    .Padding(4).AlignRight().Text("Grand Total").Style(borderedStylebold); // Changed label
                table.Cell().Border(0.5f).BorderColor(Colors.Brown.Lighten4).Background(Colors.Brown.Lighten5) // No change
                    .Padding(4).AlignRight().Text($"₹{grandTotal:F2}").Style(borderedStylebold); // No change

                // **Last row should be full width & right-aligned**
                table.Cell().ColumnSpan(2).Padding(5).AlignRight().Text($"Grand Total (in words): {InvoiceUtility.ConvertAmountToWords(grandTotal)}").FontSize(8).SemiBold().FontColor(Colors.Black);

                // (Grand total and amount-in-words already shown above)
            });
        }

        void ComposeContentTaxDetails(IContainer container)
        {
            // Calculate tax amounts using consistent methods
            decimal cgstAmount = CalculateCgstAmount();
            decimal sgstAmount = CalculateSgstAmount();
            decimal totalGst = cgstAmount + sgstAmount;

            container.PaddingVertical(3f).Row(row =>
            {
                // Left side (50%): Tax Amount in Words
                row.RelativeItem(0.5f).Container()
                    .Border(0.5f).BorderColor(Colors.Grey.Lighten4).Padding(3f)
                    .Text($"Tax Amount (in words): {InvoiceUtility.ConvertAmountToWords(totalGst)}")  // ✅ Dynamically bind tax amount in words
                    .SemiBold().FontSize(8f);

                // Right side (50%): Tax Details Table
                row.RelativeItem(0.5f).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(1f); // Central Tax
                        columns.RelativeColumn(1f); // State Tax
                        columns.RelativeColumn(1f); // Total Tax Amount
                    });

                    // Header Row - Tax Categories
                    table.Cell().Container().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Padding(3f)
                        .Text("Central Tax").SemiBold().FontSize(8f);
                    table.Cell().Container().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Padding(3f)
                        .Text("State Tax").SemiBold().FontSize(8f);
                    table.Cell().Container().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Padding(3f)
                        .Text("Total Tax Amount").SemiBold().FontSize(8f);

                    //// Tax Rate Row (Dynamically Filled - calculate average rate from products)
                    //decimal avgCgstRate = CalculateAverageCgstRate();
                    //decimal avgSgstRate = CalculateAverageSgstRate();

                    //table.Cell().Container().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Padding(3f)
                    //    .Text($"Rate: {avgCgstRate:F2}%").FontSize(8f);  // ✅ Dynamic CGST Rate
                    //table.Cell().Container().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Padding(3f)
                    //    .Text($"Rate: {avgSgstRate:F2}%").FontSize(8f);  // ✅ Dynamic SGST Rate

                    // Merged Cell for Total Tax Amount (RowSpan)
                    table.Cell().RowSpan(2).Container().Border(1f).BorderColor(Colors.Grey.Lighten4).Padding(3f)
                        .Text($"₹{totalGst:F2}").FontSize(8f);  // ✅ Calculated Total GST Amount

                    // Tax Amount Row (Dynamically Filled)
                    table.Cell().Container().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Padding(3f)
                        .Text($"Amount: ₹{cgstAmount:F2}").FontSize(8f);  // ✅ Calculated CGST Amount
                    table.Cell().Container().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Padding(3f)
                        .Text($"Amount: ₹{sgstAmount:F2}").FontSize(8f);  // ✅ Calculated SGST Amount
                });
            });
        }

        // Helper method to calculate total amount from line items
        private decimal CalculateTotalAmount()
        {
            if (Model.SalesItems == null || Model.SalesItems.Count == 0)
                return 0;
            decimal totalTaxable = 0m;
            foreach (var item in Model.SalesItems)
            {
                decimal qty = item.Quantity ?? 0m;
                decimal rateWithTax = item.RateWithTax ?? 0m;

                decimal gstPercent = item.Product?.TotalGstRate ?? 0m;

                decimal taxableAmount = 0m;
                if (gstPercent > 0 && rateWithTax > 0)
                {
                    // Reverse-calculate taxable amount from gross (route requested)
                    taxableAmount = (rateWithTax * qty) / (1 + (gstPercent / 100));
                }
                else
                {
                    // GST 0% or missing -> taxable equals gross amount
                    taxableAmount = rateWithTax * qty;
                }

                totalTaxable += taxableAmount;
            }

            return totalTaxable;
        }

        // Helper method to calculate average CGST rate from products
        //private decimal CalculateAverageCgstRate()
        //{
        //    // Use product-level CgstRate (or fallback to TotalGstRate/2) and compute a
        //    // taxable-weighted average so the displayed percent reflects stored product rates.
        //    if (Model.SalesItems == null || Model.SalesItems.Count == 0)
        //        return 0;

        //    decimal weightedNumerator = 0m;
        //    decimal totalTaxable = 0m;

        //    foreach (var si in Model.SalesItems)
        //    {
        //        var prod = si.Product;
        //        if (prod == null) continue;

        //        decimal qty = si.Quantity ?? 0m;
        //        decimal rateWithTax = si.RateWithTax ?? 0m;
        //        decimal gstPercent = prod.TotalGstRate ?? 0m;

        //        decimal taxable = 0m;
        //        if (gstPercent > 0 && rateWithTax > 0)
        //            taxable = (rateWithTax * qty) / (1 + (gstPercent / 100));
        //        else
        //            taxable = rateWithTax * qty;

        //        var prodCgst = prod.CgstRate.HasValue ? prod.CgstRate.Value : (gstPercent / 2m);
        //        weightedNumerator += taxable * prodCgst;
        //        totalTaxable += taxable;
        //    }

        //    if (totalTaxable <= 0) return 0m;
        //    return weightedNumerator / totalTaxable;
        //}

        // Helper method to calculate average SGST rate from products
        //private decimal CalculateAverageSgstRate()
        //{
        //    // Use product-level ScgstRate (or fallback to TotalGstRate/2) and compute a
        //    // taxable-weighted average so the displayed percent reflects stored product rates.
        //    if (Model.SalesItems == null || Model.SalesItems.Count == 0)
        //        return 0;

        //    decimal weightedNumerator = 0m;
        //    decimal totalTaxable = 0m;

        //    foreach (var si in Model.SalesItems)
        //    {
        //        var prod = si.Product;
        //        if (prod == null) continue;

        //        decimal qty = si.Quantity ?? 0m;
        //        decimal rateWithTax = si.RateWithTax ?? 0m;
        //        decimal gstPercent = prod.TotalGstRate ?? 0m;

        //        decimal taxable = 0m;
        //        if (gstPercent > 0 && rateWithTax > 0)
        //            taxable = (rateWithTax * qty) / (1 + (gstPercent / 100));
        //        else
        //            taxable = rateWithTax * qty;

        //        var prodSgst = prod.ScgstRate.HasValue ? prod.ScgstRate.Value : (gstPercent / 2m);
        //        weightedNumerator += taxable * prodSgst;
        //        totalTaxable += taxable;
        //    }

        //    if (totalTaxable <= 0) return 0m;
        //    return weightedNumerator / totalTaxable;
        //}

        // Helper method to calculate CGST amount
        private decimal CalculateCgstAmount()
        {
            if (Model.SalesItems == null || Model.SalesItems.Count == 0)
                return 0;
            // Calculate CGST from each line item's product by splitting TotalGstRate equally
            decimal cgstTotal = 0m;
            foreach (var item in Model.SalesItems)
            {
                var prod = item.Product;
                decimal qty = item.Quantity ?? 0m;
                decimal rateWithTax = item.RateWithTax ?? 0m;
                decimal gstPercent = prod?.TotalGstRate ?? 0m;

                decimal taxable = 0m;
                if (gstPercent > 0 && rateWithTax > 0)
                    taxable = (rateWithTax * qty) / (1 + (gstPercent / 100));
                else
                    taxable = rateWithTax * qty;

                decimal cgst = 0m;
                if (gstPercent > 0)
                    cgst = taxable * (gstPercent / 2m) / 100m;

                cgstTotal += cgst;
            }

            return cgstTotal;
        }

        // Helper method to calculate SGST amount
        private decimal CalculateSgstAmount()
        {
            if (Model.SalesItems == null || Model.SalesItems.Count == 0)
                return 0;
            // Calculate SGST from each line item's product by splitting TotalGstRate equally
            decimal sgstTotal = 0m;
            foreach (var item in Model.SalesItems)
            {
                var prod = item.Product;
                decimal qty = item.Quantity ?? 0m;
                decimal rateWithTax = item.RateWithTax ?? 0m;
                decimal gstPercent = prod?.TotalGstRate ?? 0m;

                decimal taxable = 0m;
                if (gstPercent > 0 && rateWithTax > 0)
                    taxable = (rateWithTax * qty) / (1 + (gstPercent / 100));
                else
                    taxable = rateWithTax * qty;

                decimal sgst = 0m;
                if (gstPercent > 0)
                    sgst = taxable * (gstPercent / 2m) / 100m;

                sgstTotal += sgst;
            }

            return sgstTotal;
        }
        void ComposeContentAccountDetails(IContainer container)
        {
            container.PaddingVertical(3f).Row(row =>
            {
                row.Spacing(5f);
                row.RelativeItem(0.4f);

                row.RelativeItem(0.6f).Container()
                    .Border(0.5f).BorderColor(Colors.Grey.Lighten4).Padding(4f)
                    .Column(column =>
                    {
                        column.Item().Text("Bank Account Details").SemiBold().FontSize(8f);
                        column.Item().BorderBottom(1f).BorderColor(Colors.Grey.Lighten4).PaddingBottom(5f);

                        if (Model?.Company != null && !string.IsNullOrWhiteSpace(Model.Company.BankName))
                            column.Item().Text($"Bank Name: {Model.Company.BankName}").FontSize(8f);

                        if (Model?.Company != null && !string.IsNullOrWhiteSpace(Model.Company.AccountNumber))
                            column.Item().Text($"Account No: {Model.Company.AccountNumber}").FontSize(10f);

                        if (Model?.Company != null && !string.IsNullOrWhiteSpace(Model.Company.Ifsc))
                            column.Item().Text($"IFSC Code: {Model.Company.Ifsc}").FontSize(8f);

                        if (Model?.Company != null && !string.IsNullOrWhiteSpace(Model.Company.AccountAddress))
                            column.Item().Text($"Branch: {Model.Company.AccountAddress}").FontSize(8f);
                    });
            });
        }

        void ComposeContentDeclarationAndSignatory(IContainer container)
        {
            container.PaddingVertical(5f).Column(column =>
            {
                // Horizontal Line Separator
                column.Item().Container().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten4).PaddingBottom(5f);

                column.Item().Row(row =>
                {
                    // Left side (50%): Declaration
                    row.RelativeItem(0.80f).Container().Padding(5f)
                        .Column(declaration =>
                        {
                            declaration.Item().Text("Declaration").SemiBold().FontSize(10f);
                            declaration.Item().PaddingBottom(5f);

                            // Render declarations from DB when available; otherwise keep existing defaults
                            if (Model?.Declarations != null && Model.Declarations.Count > 0)
                            {
                                foreach (var decl in Model.Declarations)
                                {
                                    if (!string.IsNullOrWhiteSpace(decl.Declaration))
                                    {
                                        declaration.Item().Text(decl.Declaration).FontSize(7f);
                                    }
                                }
                            }
                            else
                            {
                                declaration.Item().Text("All disputes and claims shall be settled under the jurisdiction of Court.")
                                    .FontSize(7f);
                                declaration.Item().Text("Goods sold will not be taken back, but can be exchanged if in safe condition.")
                                    .FontSize(7f);
                                declaration.Item().Text("We are not responsible for any damage or loss during transportation.")
                                    .FontSize(7f);
                            }
                        });

                    // Right side (50%): Authorised Signatory
                    row.RelativeItem(0.20f).Container().Padding(5f)
                        .Column(signatory =>
                        {
                            signatory.Item().AlignRight().Text("Authorised Signatory").SemiBold().FontSize(10f);
                            signatory.Item().AlignRight().PaddingTop(15f).Text("(Signature & Seal)").FontSize(8f);
                        });
                });
            });
        }
        void ComposeTable(IContainer container, List<TblSalesProductinfo> items)
        {
            var headerStyle = TextStyle.Default.FontSize(9).FontColor(Colors.Black).SemiBold();
            var rowValuesStyle = TextStyle.Default.FontSize(8).FontColor(Colors.Black);
            container.PaddingVertical(5).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(30); // Serial number column
                    columns.RelativeColumn(2.5f);  // Product Name + HSN/SAC combined
                    columns.RelativeColumn(0.8f);   // GST Rate
                    columns.RelativeColumn(0.8f);   // Quantity
                    columns.RelativeColumn(0.8f);   // Per (Unit)
                    columns.RelativeColumn(1f);     // Rate (w/Tax)
                    columns.RelativeColumn(1.2f);   // Total Amount (Inc. Tax)
                    columns.RelativeColumn(1.2f);   // Taxable Amount
                });

                // Header row formatted correctly with full borders and background
                table.Header(header =>
                {
                    header.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Background(Colors.Grey.Lighten2).Padding(4).AlignCenter().Text("#").Style(headerStyle);
                    header.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Background(Colors.Grey.Lighten2).Padding(4).Text("Product & HSN/SAC").Style(headerStyle);
                    header.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Background(Colors.Grey.Lighten2).Padding(4).AlignCenter().Text("GST%").Style(headerStyle);
                    header.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Background(Colors.Grey.Lighten2).Padding(4).AlignCenter().Text("Unit").Style(headerStyle);
                    header.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Background(Colors.Grey.Lighten2).Padding(4).AlignRight().Text("Qty").Style(headerStyle);
                    header.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Background(Colors.Grey.Lighten2).Padding(4).AlignRight().Text("Rate (w/Tax)").Style(headerStyle);
                    header.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Background(Colors.Grey.Lighten2).Padding(4).AlignRight().Text("Amount").Style(headerStyle);
                    header.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten4).Background(Colors.Grey.Lighten2).Padding(4).AlignRight().Text("Taxable Amt").Style(headerStyle);

                });

                // Populate data dynamically from items
                if (items != null && items.Count > 0)
                {
                    foreach (var item in items.Select((value, index) => new { Index = index + 1, Value = value }))
                    {
                        decimal qty = item.Value.Quantity ?? 0m;
                        decimal rateWithTax = item.Value.RateWithTax ?? 0m;
                        decimal total = qty * rateWithTax;

                        // Get product details from master table
                        var product = item.Value.Product;
                        string productName = product?.ProductName ?? "N/A";
                        string hsn = product?.HsnSacNumber ?? "N/A";
                        string gstRate = product?.TotalGstRate.HasValue == true ? $"{product.TotalGstRate:F2}%" : "N/A";
                        string unit = product?.Measurement ?? "N/A";

                        // Calculate taxable amount using reverse-calculation from RateWithTax
                        decimal gstPercent = product?.TotalGstRate ?? 0m;
                        decimal taxableAmount = 0m;
                        if (gstPercent > 0 && rateWithTax > 0)
                        {
                            taxableAmount = (rateWithTax * qty) / (1 + (gstPercent / 100));
                        }
                        else
                        {
                            // GST 0% or missing -> taxable equals gross
                            taxableAmount = rateWithTax * qty;
                        }

                        // Serial number
                        table.Cell().Element(CellStyle).AlignCenter().Text($"{item.Index}").Style(rowValuesStyle);

                        // Product Name & HSN/SAC combined in one column
                        table.Cell().Element(CellStyle).Column(col =>
                        {
                            col.Item().Text(productName).FontSize(8).SemiBold().FontColor(Colors.Black);
                            col.Item().Text($"(HSN/SAC: {hsn})").FontSize(7).FontColor(Colors.Grey.Darken2);
                        });

                        // GST Rate (from product master)
                        table.Cell().Element(CellStyle).AlignCenter().Text(gstRate).Style(rowValuesStyle);
                        // Per (Unit) - from product master
                        table.Cell().Element(CellStyle).AlignCenter().Text(unit).Style(rowValuesStyle);

                        // Quantity
                        table.Cell().Element(CellStyle).AlignRight().Text($"{qty:F3}").Style(rowValuesStyle);
                        // Rate (Inc. of Tax)
                        table.Cell().Element(CellStyle).AlignRight().Text($"₹{rateWithTax:F2}").Style(rowValuesStyle);

                        // Total Amount (Inc. of Tax)
                        table.Cell().Element(CellStyle).AlignRight().Text($"₹{total:F2}").Style(rowValuesStyle);

                        // Taxable Amount (reverse-calculated from RateWithTax)
                        table.Cell().Element(CellStyle).AlignRight().Text($"₹{taxableAmount:F2}").Style(rowValuesStyle);

                    }
                }
            });
        }

        // Styling function to apply borders and padding to every cell
        static IContainer CellStyle(IContainer container) =>
            container.Border(0.5f).BorderColor(Colors.Grey.Lighten4).PaddingVertical(5).PaddingHorizontal(5);








        public string GetBase64String()
        {
            string webRootPath = Directory.GetCurrentDirectory() + "\\wwwroot"; // Set manually
            string filepath = Path.Combine(webRootPath, "upload\\common", "logo.png");

            if (!File.Exists(filepath))
            {
                throw new FileNotFoundException($"Logo file not found at {filepath}");
            }

            byte[] imgarray = File.ReadAllBytes(filepath);
            string base64 = Convert.ToBase64String(imgarray);
            return base64;
        }


    }





    internal class AddressComponent : IComponent
    {
        private string Title { get; }
        private TblCompanyImproved? Address { get; }
        private CustomerDTO? CAddress { get; }
        private TblCustomer? TblCAddress { get; }

        public AddressComponent(string title, TblCompanyImproved address)
        {
            Title = title;
            Address = address;
        }
        public AddressComponent(string title, CustomerDTO address)
        {
            Title = title;
            CAddress = address;
        }
        public AddressComponent(string title, TblCustomer address)
        {
            Title = title;
            TblCAddress = address;
        }
        public void Compose(IContainer container)
        {
            container.ShowEntire().Column(column =>
            {
                if (Address != null)
                {
                    column.Spacing(2);
                    column.Item().Text((string.IsNullOrEmpty(Title) ? "" : Title).ToUpper()).SemiBold().FontSize(9);
                    column.Item().PaddingBottom(5).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten4);

                    column.Item().Text((string.IsNullOrEmpty(Address.Name) ? "" : Address.Name).ToUpper()).FontSize(8);
                    column.Item().Text((string.IsNullOrEmpty(Address.AddressDetails) ? "" : Address.AddressDetails).ToUpper()).FontSize(7);
                    column.Item().Text($"GSTIN/UIN/AADHAR/MOBILE: {(string.IsNullOrEmpty(Address.GstNumber) ? "" : Address.GstNumber).ToUpper()}").FontSize(7);
                    column.Item().Text($"{(Address.StateName ?? "").ToUpper()}, {(Address.StateCode ?? "").ToUpper()}").FontSize(7);
                    column.Item().Text($"CONTACT/MOBILE: {(string.IsNullOrEmpty(Address.MobileNo) ? "" : Address.MobileNo).ToUpper()}, {(string.IsNullOrEmpty(Address.AlternateMobile) ? "" : Address.AlternateMobile).ToUpper()} | E-MAIL: {(string.IsNullOrEmpty(Address.EmailId) ? "" : Address.EmailId).ToUpper()}").FontSize(7);
                }
                else if (CAddress != null)
                {
                    column.Spacing(2);
                    column.Item().Text((string.IsNullOrEmpty(Title) ? "" : Title).ToUpper()).SemiBold().FontSize(9);
                    column.Item().PaddingBottom(5).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten4);
                    column.Item().Text((string.IsNullOrEmpty(CAddress.customer_company) ? "" : CAddress.customer_company).ToUpper()).FontSize(8);
                    column.Item().Text((string.IsNullOrEmpty(CAddress.AddressDetails) ? "" : CAddress.AddressDetails).ToUpper()).FontSize(7);
                    column.Item().Text($"GSTIN/UIN/AADHAR/MOBILE: {(string.IsNullOrEmpty(CAddress.gst_number) ? "" : CAddress.gst_number).ToUpper()}").FontSize(8);
                    column.Item().Text($"{(CAddress.StateName ?? "").ToUpper()}, {(CAddress.StateCode ?? "").ToUpper()}").FontSize(7);
                    column.Item().Text($"CONTACT/MOBILE: {(string.IsNullOrEmpty(CAddress.MobileNo) ? "" : CAddress.MobileNo).ToUpper()}, {(string.IsNullOrEmpty(CAddress.AlternateMobile) ? "" : CAddress.AlternateMobile).ToUpper()} | E-MAIL: {(string.IsNullOrEmpty(CAddress.Email) ? "" : CAddress.Email).ToUpper()}").FontSize(7);
                    column.Item().Text($"PLACE OF SUPPLY: {(string.IsNullOrEmpty(CAddress.StateName) ? "" : CAddress.StateName).ToUpper()}").FontSize(7);

                }
                else if (TblCAddress != null)
                {
                    column.Spacing(2);
                    column.Item().Text((string.IsNullOrEmpty(Title) ? "" : Title).ToUpper()).SemiBold().FontSize(9);
                    column.Item().PaddingBottom(5).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten4);
                    column.Item().Text((string.IsNullOrEmpty(TblCAddress.customer_company) ? "" : TblCAddress.customer_company).ToUpper()).FontSize(8);
                    column.Item().Text((string.IsNullOrEmpty(TblCAddress.AddressDetails) ? "" : TblCAddress.AddressDetails).ToUpper()).FontSize(7);
                    column.Item().Text($"GSTIN/UIN/AADHAR/MOBILE: {(string.IsNullOrEmpty(TblCAddress.gst_number) ? "" : TblCAddress.gst_number).ToUpper()}").FontSize(8);
                    column.Item().Text($"{(TblCAddress.StateName ?? "").ToUpper()}, {(TblCAddress.StateCode ?? "").ToUpper()}").FontSize(7);
                    column.Item().Text($"CONTACT/MOBILE: {(string.IsNullOrEmpty(TblCAddress.MobileNo) ? "" : TblCAddress.MobileNo).ToUpper()}, {(string.IsNullOrEmpty(TblCAddress.AlternateMobile) ? "" : TblCAddress.AlternateMobile).ToUpper()} | E-MAIL: {(string.IsNullOrEmpty(TblCAddress.Email) ? "" : TblCAddress.Email).ToUpper()}").FontSize(7);
                    column.Item().Text($"PLACE OF SUPPLY: {(string.IsNullOrEmpty(TblCAddress.StateName) ? "" : TblCAddress.StateName).ToUpper()}").FontSize(7);
                }
            });
        }
    }
    internal class InvoiceComponent : IComponent
    {
        private string Title { get; }
        private string InvoiceYear { get; }

        private string DeliveryNote { get; }

        private string DispatchedThrough { get; }
        private string ramark { get; }

        public InvoiceComponent(string title, string InvoiceYear, string DeliveryNote, string DispatchedThrough, string ramark)
        {
            this.Title = title;
            this.InvoiceYear = InvoiceYear;
            this.DeliveryNote = DeliveryNote;
            this.DispatchedThrough = DispatchedThrough;
            this.ramark = ramark;
        }
        public void Compose(IContainer container)
        {
            container.ShowEntire().Column(column =>
            {
                column.Spacing(2);
                column.Item().Text(Title ?? "NA").SemiBold();
                column.Item().PaddingBottom(5).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten4);

                column.Item().Text($"Invoice Year: {(string.IsNullOrEmpty(InvoiceYear) ? "NA" : InvoiceYear)}");
                column.Item().Text($"Delivery Note: {(string.IsNullOrEmpty(DeliveryNote) ? "NA" : DeliveryNote)}");
                column.Item().Text($"Dispatched Through: {(string.IsNullOrEmpty(DispatchedThrough) ? "NA" : DispatchedThrough)}");
                column.Item().Text($"Remark: {(string.IsNullOrEmpty(ramark) ? "NA" : ramark)}");
            });
        }
    }
}
