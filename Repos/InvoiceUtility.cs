
using Humanizer;  // Install the Humanizer NuGet package if not already installed
using System;

namespace store_app_apis.Repos
{
    public static class InvoiceUtility
    {
        /// <summary>
        /// Converts numeric amount to words (e.g., "INR Four Thousand Seventy-Three Only").
        /// </summary>
        public static string ConvertAmountToWords(decimal amount)
        {
            if (amount == 0) return "zero rupees only";

            long rupees = (long)Math.Floor(amount);
            int paise = (int)Math.Round((amount - rupees) * 100);

            string rupeesWords = rupees > 0 ? rupees.ToWords() + " rupees" : string.Empty;
            string paiseWords = paise > 0 ? paise.ToWords() + " paise" : string.Empty;

            string result;
            if (rupees > 0 && paise > 0)
                result = $"{rupeesWords} and {paiseWords} only";
            else if (rupees > 0)
                result = $"{rupeesWords} only";
            else
                result = $"{paiseWords} only";

            return result.ToLowerInvariant();
        }

        /// <summary>
        /// Formats a decimal value as a currency string (e.g., "₹ 4,073.04").
        /// </summary>
        public static string FormatCurrency(decimal amount)
        {
            return $"₹ {amount:F2}";  // ✅ Ensures two decimal places with currency symbol
        }
    }







}
