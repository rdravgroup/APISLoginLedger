using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using ZXing;
using ZXing.Common;
using System.Runtime.Versioning;

namespace store_app_apis.Service
{
    /// <summary>
    /// Service to generate Code128 barcodes using ZXing.Net library
    /// Works in .NET Core using BarcodeWriterPixelData
    /// </summary>
    [SupportedOSPlatform("windows")]
    public class TrueBarcodeService
    {
        private const string LogPath = @"C:\Logs\barcode.log";

        private void LogMessage(string message)
        {
            try
            {
                string logDir = Path.GetDirectoryName(LogPath) ?? Path.GetTempPath();
                if (!Directory.Exists(logDir))
                    Directory.CreateDirectory(logDir);

                string logEntry = $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff}] {message}";
                File.AppendAllText(LogPath, logEntry + Environment.NewLine);
                System.Diagnostics.Debug.WriteLine(logEntry);
            }
            catch { }
        }

        /// <summary>
        /// Generate Code128 barcode with invoice number
        /// </summary>
        public byte[] GenerateCode128Barcode(string invoiceNumber, int width = 300, int height = 80)
        {
            LogMessage("=== GenerateCode128Barcode START ===");
            LogMessage($"Invoice: {invoiceNumber}, Width: {width}, Height: {height}");

            try
            {
                if (string.IsNullOrWhiteSpace(invoiceNumber))
                {
                    invoiceNumber = "INVOICE";
                    LogMessage("Invoice number was empty, set to: INVOICE");
                }

                var writer = new BarcodeWriterPixelData
                {
                    Format = BarcodeFormat.CODE_128,
                    Options = new EncodingOptions
                    {
                        Width = width,
                        Height = height,
                        Margin = 4,
                        PureBarcode = true // ✅ disables the text below the barcode

                    }
                };

                LogMessage("BarcodeWriterPixelData configured successfully");

                var pixelData = writer.Write(invoiceNumber);

                using (var bitmap = new Bitmap(pixelData.Width, pixelData.Height, PixelFormat.Format32bppRgb))
                {
                    var bitmapData = bitmap.LockBits(new Rectangle(0, 0, pixelData.Width, pixelData.Height),
                                                     ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                    System.Runtime.InteropServices.Marshal.Copy(pixelData.Pixels, 0, bitmapData.Scan0, pixelData.Pixels.Length);
                    bitmap.UnlockBits(bitmapData);

                    LogMessage($"Bitmap created: {bitmap.Width}x{bitmap.Height}");

                    using (var ms = new MemoryStream())
                    {
                        bitmap.Save(ms, ImageFormat.Png);
                        var result = ms.ToArray();
                        LogMessage($"PNG saved successfully: {result.Length} bytes");
                        LogMessage("=== GenerateCode128Barcode SUCCESS ===");
                        return result;
                    }
                }
            }
            catch (Exception ex)
            {
                LogMessage($"ERROR: {ex.GetType().Name}");
                LogMessage($"Message: {ex.Message}");
                LogMessage($"Stack: {ex.StackTrace}");
                if (ex.InnerException != null)
                    LogMessage($"Inner: {ex.InnerException.Message}");
                LogMessage("=== GenerateCode128Barcode FAILED ===");
                throw;
            }
        }
    }
}