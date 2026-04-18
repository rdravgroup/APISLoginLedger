using System;
using System.Drawing;
using System.IO;
using System.Text.Json;
using QRCoder;

namespace store_app_apis.Service
{
    /// <summary>
    /// Service to generate barcode and QR code images for invoices
    /// Uses QRCoder library for both barcode (CODE128 encoded as QR) and QR codes
    /// </summary>
    public class BarcodeQRCodeService
    {
        /// <summary>
        /// Generate CODE128-style barcode using text rendering
        /// For simplicity, we'll use a QR code with barcode-like styling
        /// </summary>
        //public byte[] GenerateBarcode(string invoiceNumber)
        //{
        //    try
        //    {
        //        // Create a simple barcode representation using QR code with low error correction
        //        using (QRCodeGenerator qrGenerator = new QRCodeGenerator())
        //        {
        //            QRCodeData qrCodeData = qrGenerator.CreateQrCode(invoiceNumber, QRCodeGenerator.ECCLevel.L);
                    
        //            using (QRCode qrCode = new QRCode(qrCodeData))
        //            {
        //                // Generate bitmap with size 300x100 pixels (wide barcode style)
        //                using (Bitmap barcodeImage = qrCode.GetGraphic(3))
        //                {
        //                    // Resize to wide format for barcode appearance
        //                    using (Bitmap resized = new Bitmap(barcodeImage, new Size(300, 60)))
        //                    {
        //                        using (MemoryStream ms = new MemoryStream())
        //                        {
        //                            resized.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        //                            return ms.ToArray();
        //                        }
        //                    }
        //                }
        //            }
        //        }
        //    }
        //    catch (Exception ex)
        //    {
        //        throw new Exception($"Error generating barcode: {ex.Message}", ex);
        //    }
        //}

        /// <summary>
        /// Generate QR code from invoice details
        /// QR code contains: InvoiceNumber, InvoiceDate, CompanyGST, TotalAmount
        /// </summary>
        //public byte[] GenerateQRCode(string invoiceNumber, DateTime invoiceDate, string companyGST, decimal totalAmount)
        //{
        //    try
        //    {
        //        // Create QR code data as JSON
        //        var qrData = new
        //        {
        //            InvoiceNumber = invoiceNumber,
        //            InvoiceDate = invoiceDate.ToString("dd-MM-yyyy"),
        //            CompanyGST = companyGST,
        //            TotalAmount = totalAmount.ToString("F2")
        //        };

        //        var jsonData = JsonSerializer.Serialize(qrData);

        //        using (QRCodeGenerator qrGenerator = new QRCodeGenerator())
        //        {
        //            QRCodeData qrCodeData = qrGenerator.CreateQrCode(jsonData, QRCodeGenerator.ECCLevel.Q);
                    
        //            using (QRCode qrCode = new QRCode(qrCodeData))
        //            {
        //                // Generate bitmap with size 400x400 pixels (approximately 40mm at 254 DPI)
        //                using (Bitmap qrCodeImage = qrCode.GetGraphic(10))
        //                {
        //                    using (MemoryStream ms = new MemoryStream())
        //                    {
        //                        qrCodeImage.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        //                        return ms.ToArray();
        //                    }
        //                }
        //            }
        //        }
        //    }
        //    catch (Exception ex)
        //    {
        //        throw new Exception($"Error generating QR code: {ex.Message}", ex);
        //    }
        //}

        /// <summary>
        /// Generate barcode with invoice number and QR code with invoice details
        /// Returns both as byte arrays
        /// </summary>
        //public (byte[] BarcodeImage, byte[] QRCodeImage) GenerateBothCodes(
        //    string invoiceNumber,
        //    DateTime invoiceDate,
        //    string companyGST,
        //    decimal totalAmount)
        //{
        //    var barcode = GenerateBarcode(invoiceNumber);
        //    var qrCode = GenerateQRCode(invoiceNumber, invoiceDate, companyGST, totalAmount);
        //    return (barcode, qrCode);
        //}
    }
}

