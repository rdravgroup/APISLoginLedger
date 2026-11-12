using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using store_app_apis.Repos.Models;

namespace store_app_apis.Container;

/// <summary>
/// Builds raw ESC/POS bytes for an 80mm receipt printer using a 48-column layout.
/// The returned bytes can be sent through a local raw-printer bridge or spooler.
/// </summary>
public sealed class EscPosReceiptService
{
    private const int Width = 48;
    private const int DescriptionWidth = 12;
    private const string Divider = "────────────────────────────────────────────────";
    private static readonly Encoding PrinterEncoding = new UTF8Encoding(false);

    public byte[] BuildReceipt(TblInvoiceHeader invoice)
    {
        ArgumentNullException.ThrowIfNull(invoice);

        var company = invoice.Company;
        var customer = invoice.Customer;
        var items = invoice.SalesItems?.OrderBy(item => item.RecId).ToList() ?? new List<TblSalesProductinfo>();
        var output = new List<byte>();

        Add(output, "\x1B\x40\x1B\x61\x00\x1B\x45\x01");
        AddCenteredLine(output, "GST INVOICE");
        AddCenteredLine(output, Clean(company?.Name));
        Add(output, "\x1B\x45\x00");
        foreach (var addressLine in GetHeaderAddressLines(company?.AddressDetails))
            AddCenteredLine(output, addressLine);
        var companyPhone = company?.MobileNo ?? company?.AlternateMobile;
        AddCenteredLine(output, string.IsNullOrWhiteSpace(companyPhone) ? string.Empty : $"Phone : {companyPhone.Trim()}");
        AddCenteredLine(output, string.IsNullOrWhiteSpace(company?.EmailId) ? string.Empty : $"E-Mail : {company.EmailId.Trim()}");
        AddCenteredLine(output, Clean(company?.GstNumber));
        AddLine(output, Divider);

        Add(output, "\x1B\x61\x00");
        AddTwoColumn(output, $"Cust  : {Clean(customer?.Name ?? customer?.customer_company)}", $"Bill No.: {Clean(invoice.DisplayInvNumber ?? invoice.InvoiceNumber)}");
        AddTwoColumn(output, $"Mob   : {Clean(customer?.MobileNo ?? customer?.Phone ?? customer?.AlternateMobile)}", $"Date   : {invoice.InvoiceDate:dd/MM/yyyy}");
        AddTwoColumn(output, $"User   : {Clean(invoice.CreateBy ?? invoice.UpdateBy)}", $"Time   : {invoice.InvoiceDate:HH:mm}");
        AddLine(output, Divider);
        AddLine(output, FixedRow("S.", "Desc", "Qty", "Rate", "Dis%", "Amt"));
        AddLine(output, Divider);

        var itemNumber = 1;
        foreach (var item in items)
        {
            var quantity = item.Quantity ?? 0m;
            var rate = GetPrintRate(invoice, item);
            var amount = item.Amount ?? quantity * rate;
            var (discountValue, discountType) = GetItemDiscount(invoice, item);
            var discountLabel = FormatItemDiscount(discountValue, discountType);
            var descriptionLines = Wrap(Clean(item.Product?.ProductName ?? item.ProductId), DescriptionWidth);

            for (var lineIndex = 0; lineIndex < descriptionLines.Count; lineIndex++)
            {
                AddLine(output, FixedRow(
                    lineIndex == 0 ? itemNumber.ToString(CultureInfo.InvariantCulture) : "",
                    descriptionLines[lineIndex],
                    lineIndex == 0 ? quantity.ToString("0.##", CultureInfo.InvariantCulture) : "",
                    lineIndex == 0 ? rate.ToString("0.00", CultureInfo.InvariantCulture) : "",
                    lineIndex == 0 ? discountLabel : "",
                    lineIndex == 0 ? amount.ToString("0.00", CultureInfo.InvariantCulture) : ""));
            }

            itemNumber++;
        }

        var totalQuantity = items.Sum(item => item.Quantity ?? 0m);
        var subtotal = items.Sum(item => item.TaxableAmount ?? item.Amount ?? ((item.Quantity ?? 0m) * (item.RateWithoutTax ?? item.RateWithTax ?? 0m)));
        var cgst = invoice.CgstAmount ?? items.Sum(item => item.CgstAmount ?? 0m);
        var sgst = invoice.SgstAmount ?? items.Sum(item => item.SgstAmount ?? 0m);
        var igst = invoice.IgstAmount ?? items.Sum(item => item.IgstAmount ?? 0m);
        var calculatedItemDiscount = items.Sum(item => CalculateItemDiscount(invoice, item));
        var discountTotal = invoice.DiscountAmount ?? Math.Max(
            calculatedItemDiscount,
            (invoice.ItemwiseDiscountAmount ?? calculatedItemDiscount) + (invoice.InvoicewiseDiscountAmount ?? 0m));
        var preDiscountTotal = items.Sum(item => item.Amount ?? ((item.Quantity ?? 0m) * (item.RateWithTax ?? item.RateWithoutTax ?? 0m)));
        var total = invoice.TotalAmount ?? Math.Max(0m, preDiscountTotal - discountTotal);

        AddLine(output, Divider);
        AddTwoColumn(output, $"Item Qty: {totalQuantity:0.##}", string.Empty);
        AddTwoColumn(output, string.Empty, $"Total: {preDiscountTotal:0.00}");
        AddTwoColumn(output, string.Empty, $"Discount Total: {discountTotal:0.00}");
        var totalLine = TwoColumnLine(string.Empty, $"G.TOTAL : {total:0.00}");
        Add(output, "\x1B\x45\x01\x1B\x21\x10");
        AddLine(output, totalLine);
        Add(output, "\x1B\x45\x00\x1B\x21\x00");
        AddLine(output, Divider);
        AddLine(output, "Rs. " + NumberToWords(total) + " only");
        foreach (var term in invoice.Declarations
            .Where(declaration => !string.IsNullOrWhiteSpace(declaration.Declaration))
            .Select(declaration => declaration.Declaration!.Trim()))
        {
            foreach (var termLine in Wrap(term, Width))
                AddLine(output, termLine);
        }
        AddLine(output, "");
        AddTwoColumn(output, "E.&.O.E", company?.Name is { } companyName ? $"For \"{companyName.Trim()}\"" : string.Empty);
        AddCenteredLine(output, "!!! Thanks !!! Visit Again !!!");
        Add(output, "\x1B\x40\x1D\x56\x00");
        return output.ToArray();
    }

    public string BuildReceiptText(TblInvoiceHeader invoice)
    {
        var rawText = new UTF8Encoding(false).GetString(BuildReceipt(invoice));
        var printableText = Regex.Replace(rawText,
            "\\x1B(?:\\x40|\\x61\\x00|\\x61\\x01|\\x45\\x00|\\x45\\x01|\\x21\\x00|\\x21\\x10)|\\x1D\\x56\\x00",
            string.Empty);
        return printableText.Replace("\r", string.Empty).TrimEnd();
    }

    private static void Add(List<byte> output, string value) => output.AddRange(PrinterEncoding.GetBytes(value));
    private static void AddLine(List<byte> output, string value) => Add(output, value + "\n");
    private static void AddCenteredLine(List<byte> output, string value) => AddLine(output, Center(value));
    private static string Clean(string? value) => value?.Trim() ?? string.Empty;

    private static string Center(string value)
    {
        var clean = Truncate(value.Replace('\r', ' ').Replace('\n', ' ').Trim(), Width);
        var leftPadding = (Width - clean.Length) / 2;
        return new string(' ', leftPadding) + clean + new string(' ', Width - leftPadding - clean.Length);
    }

    private static IReadOnlyList<string> GetHeaderAddressLines(string? address)
    {
        var normalized = (address ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
        return string.IsNullOrWhiteSpace(normalized)
            ? Array.Empty<string>()
            : Wrap(normalized.Trim(), Width);
    }

    private static decimal GetPrintRate(TblInvoiceHeader invoice, TblSalesProductinfo item)
    {
        var mode = invoice.Company?.SalesInvoiceRateMode?.ToLowerInvariant();
        return mode == "with_tax"
            ? item.RateWithTax ?? item.RateWithoutTax ?? 0m
            : item.RateWithoutTax ?? item.RateWithTax ?? 0m;
    }

    private static (decimal Value, string Type) GetItemDiscount(TblInvoiceHeader invoice, TblSalesProductinfo item)
    {
        if (!AllowsItemwiseDiscount(invoice.Company?.DiscountMode))
            return (0m, "percentage");

        if (item.ItemDiscountValue.HasValue)
            return (Math.Max(0m, item.ItemDiscountValue.Value), NormalizeDiscountType(item.ItemDiscountType));

        if (item.Product?.DiscountValue is > 0m)
            return (item.Product.DiscountValue.Value, NormalizeDiscountType(item.Product.DiscountType));

        return (Math.Max(0m, invoice.Company?.DiscountValue ?? 0m), NormalizeDiscountType(invoice.Company?.DiscountType));
    }

    private static decimal CalculateItemDiscount(TblInvoiceHeader invoice, TblSalesProductinfo item)
    {
        var amount = Math.Max(0m, item.Amount ?? 0m);
        var (value, type) = GetItemDiscount(invoice, item);
        if (amount == 0m || value == 0m) return 0m;
        return type == "manual"
            ? Math.Min(amount, value)
            : Math.Min(amount, amount * (Math.Min(100m, value) / 100m));
    }

    private static string FormatItemDiscount(decimal value, string type)
    {
        if (value <= 0m) return "0";
        return type == "manual"
            ? $"₹{value:0.##}"
            : $"{value:0.##}%";
    }

    private static bool AllowsItemwiseDiscount(string? mode)
        => string.Equals(mode, "itemwise", StringComparison.OrdinalIgnoreCase)
            || string.Equals(mode, "both", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeDiscountType(string? type)
        => string.Equals(type, "manual", StringComparison.OrdinalIgnoreCase) ? "manual" : "percentage";

    private static void AddTwoColumn(List<byte> output, string left, string right)
    {
        AddLine(output, TwoColumnLine(left, right));
    }

    private static string TwoColumnLine(string left, string right)
    {
        const int columnWidth = Width / 2;
        return Truncate(left, columnWidth).PadRight(columnWidth)
            + Truncate(right, columnWidth).PadLeft(columnWidth);
    }

    private static string FixedRow(string serial, string description, string quantity, string rate, string discount, string amount)
    {
        var serialCell = Truncate(serial, 3).PadRight(3);
        var descriptionCell = Truncate(description, DescriptionWidth).PadRight(DescriptionWidth);
        var quantityCell = Truncate(quantity, 4).PadLeft(4);
        var rateCell = Truncate(rate, 5).PadLeft(5);
        var discountCell = Truncate(discount, 7).PadLeft(7);
        var amountCell = Truncate(amount, 8).PadLeft(8);

        return $"{serialCell}│{descriptionCell}│{quantityCell}│{rateCell}│{discountCell}│{amountCell}";
    }

    private static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];

    private static List<string> Wrap(string value, int width)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        foreach (var word in value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (word.Length > width)
            {
                if (current.Length > 0) { result.Add(current.ToString()); current.Clear(); }
                for (var index = 0; index < word.Length; index += width)
                    result.Add(word.Substring(index, Math.Min(width, word.Length - index)));
                continue;
            }

            if (current.Length > 0 && current.Length + word.Length + 1 > width)
            {
                result.Add(current.ToString());
                current.Clear();
            }
            if (current.Length > 0) current.Append(' ');
            current.Append(word);
        }
        if (current.Length > 0) result.Add(current.ToString());
        return result;
    }

    private static string NumberToWords(decimal value)
    {
        var amount = (long)Math.Round(value, 0, MidpointRounding.AwayFromZero);
        return amount == 0 ? "Zero" : IndianNumberToWords(amount);
    }

    private static string IndianNumberToWords(long number)
    {
        if (number < 1000) return UnderThousand(number);
        if (number < 100000) return UnderThousand(number / 1000) + " Thousand " + (number % 1000 > 0 ? UnderThousand(number % 1000) : "");
        if (number < 10000000) return UnderThousand(number / 100000) + " Lakh " + IndianNumberToWords(number % 100000);
        return IndianNumberToWords(number / 10000000) + " Crore " + IndianNumberToWords(number % 10000000);
    }

    private static string UnderThousand(long number)
    {
        var ones = new[] { "Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen" };
        var tens = new[] { "", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety" };
        if (number < 20) return ones[number];
        if (number < 100) return tens[number / 10] + (number % 10 > 0 ? " " + ones[number % 10] : "");
        return ones[number / 100] + " Hundred" + (number % 100 > 0 ? " " + UnderThousand(number % 100) : "");
    }
}