// api/Service/SalesReturnService.cs
// Sales Approval, Locking, Returns, Reports.
// Follows patterns from CustomerLedgerService and PurchaseService.

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace store_app_apis.Service
{
    // ─────────────────────────────────────────────────────────────────────────
    // Interface
    // ─────────────────────────────────────────────────────────────────────────
    public interface ISalesReturnService
    {
        Task<APIResponse> ApproveInvoiceAsync(string invoiceNumber, string? companyId, string userId, string ip);
        Task<APIResponse> LockInvoiceAsync(string invoiceNumber, string? companyId, string reason, string userId, string ip);
        Task<APIResponse> UnlockInvoiceAsync(string invoiceNumber, string? companyId, string userId, string ip);
        Task<List<SalesReturnableItemResponse>> GetReturnableItemsAsync(string invoiceNumber, string? companyId);
        Task<APIResponse> CreateSalesReturnAsync(SalesReturnCreateRequest req, string? effectiveCompanyId, string userId, string ip);
        Task<APIResponse> GetSalesReportAsync(SalesReportQuery query, bool isSuperAdmin);
        Task<(byte[] data, string fileName)> ExportSalesCsvAsync(SalesReportQuery query, bool isSuperAdmin);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Implementation
    // ─────────────────────────────────────────────────────────────────────────
    public class SalesReturnService : ISalesReturnService
    {
        private readonly StoreAppContext _db;
        private readonly ICustomerLedgerService _ledger;
        private readonly ILogger<SalesReturnService> _log;

        public SalesReturnService(
            StoreAppContext db,
            ICustomerLedgerService ledger,
            ILogger<SalesReturnService> log)
        {
            _db     = db;
            _ledger = ledger;
            _log    = log;
        }

        // ── 1. Approve Invoice ────────────────────────────────────────────────
        public async Task<APIResponse> ApproveInvoiceAsync(
            string invoiceNumber, string? companyId, string userId, string ip)
        {
            var resp = new APIResponse();
            try
            {
                var inv = await FindInvoice(invoiceNumber, companyId);
                if (inv == null)
                    return Fail(resp, "Invoice not found or access denied");

                // Idempotent
                if (inv.IsApproved)
                {
                    resp.Result       = "pass";
                    resp.ErrorMessage = "Invoice already approved";
                    resp.Data = new { invoiceNumber, approvedBy = inv.ApprovedBy, approvedDate = inv.ApprovedDate };
                    return resp;
                }

                await using var tx = await _db.Database.BeginTransactionAsync();
                try
                {
                    inv.IsApproved   = true;
                    inv.ApprovedBy   = userId;
                    inv.ApprovedDate = DateTime.UtcNow;
                    inv.UpdateDate   = DateTime.UtcNow;

                    _db.Entry(inv).Property(e => e.IsApproved).IsModified   = true;
                    _db.Entry(inv).Property(e => e.ApprovedBy).IsModified   = true;
                    _db.Entry(inv).Property(e => e.ApprovedDate).IsModified = true;
                    _db.Entry(inv).Property(e => e.UpdateDate).IsModified   = true;

                    await WriteAudit("APPROVE", "Invoice", invoiceNumber, userId, inv.CompanyId, ip,
                        oldValues: "IsApproved=false",
                        newValues: $"IsApproved=true,ApprovedBy={userId}");

                    await _db.SaveChangesAsync();
                    await tx.CommitAsync();

                    _log.LogInformation("[APPROVE] Invoice {inv} approved by {user}", invoiceNumber, userId);
                    resp.Result       = "pass";
                    resp.ErrorMessage = "Invoice approved successfully";
                    resp.Data = new { invoiceNumber, approvedBy = userId, approvedDate = inv.ApprovedDate };
                    return resp;
                }
                catch { await tx.RollbackAsync(); throw; }
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "[APPROVE] Error approving invoice {inv}", invoiceNumber);
                return Fail(resp, $"Error approving invoice: {ex.Message}");
            }
        }

        // ── 2. Lock Invoice ───────────────────────────────────────────────────
        public async Task<APIResponse> LockInvoiceAsync(
            string invoiceNumber, string? companyId, string reason, string userId, string ip)
        {
            var resp = new APIResponse();
            try
            {
                if (string.IsNullOrWhiteSpace(reason))
                    return Fail(resp, "Lock reason is required");

                var inv = await FindInvoice(invoiceNumber, companyId);
                if (inv == null)
                    return Fail(resp, "Invoice not found or access denied");

                if (inv.IsLocked)
                {
                    resp.Result       = "pass";
                    resp.ErrorMessage = "Invoice already locked";
                    resp.Data = new { invoiceNumber, lockedBy = inv.LockedBy, lockedDate = inv.LockedDate };
                    return resp;
                }

                await using var tx = await _db.Database.BeginTransactionAsync();
                try
                {
                    inv.IsLocked   = true;
                    inv.LockedBy   = userId;
                    inv.LockedDate = DateTime.UtcNow;
                    inv.LockReason = reason;
                    inv.UpdateDate = DateTime.UtcNow;

                    _db.Entry(inv).Property(e => e.IsLocked).IsModified   = true;
                    _db.Entry(inv).Property(e => e.LockedBy).IsModified   = true;
                    _db.Entry(inv).Property(e => e.LockedDate).IsModified = true;
                    _db.Entry(inv).Property(e => e.LockReason).IsModified = true;
                    _db.Entry(inv).Property(e => e.UpdateDate).IsModified = true;

                    await WriteAudit("LOCK", "Invoice", invoiceNumber, userId, inv.CompanyId, ip,
                        oldValues: "IsLocked=false",
                        newValues: $"IsLocked=true,LockedBy={userId},Reason={reason}");

                    await _db.SaveChangesAsync();
                    await tx.CommitAsync();

                    _log.LogInformation("[LOCK] Invoice {inv} locked by {user}", invoiceNumber, userId);
                    resp.Result       = "pass";
                    resp.ErrorMessage = "Invoice locked successfully";
                    resp.Data = new { invoiceNumber, lockedBy = userId, lockedDate = inv.LockedDate, reason };
                    return resp;
                }
                catch { await tx.RollbackAsync(); throw; }
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "[LOCK] Error locking invoice {inv}", invoiceNumber);
                return Fail(resp, $"Error locking invoice: {ex.Message}");
            }
        }

        // ── 2b. Unlock Invoice ────────────────────────────────────────────────
        public async Task<APIResponse> UnlockInvoiceAsync(
            string invoiceNumber, string? companyId, string userId, string ip)
        {
            var resp = new APIResponse();
            try
            {
                var inv = await FindInvoice(invoiceNumber, companyId);
                if (inv == null)
                    return Fail(resp, "Invoice not found or access denied");

                // Idempotent
                if (!inv.IsLocked)
                {
                    resp.Result       = "pass";
                    resp.ErrorMessage = "Invoice already unlocked";
                    resp.Data = new { invoiceNumber };
                    return resp;
                }

                await using var tx = await _db.Database.BeginTransactionAsync();
                try
                {
                    var previousReason = inv.LockReason;

                    inv.IsLocked   = false;
                    inv.LockedBy   = null;
                    inv.LockedDate = null;
                    inv.LockReason = null;
                    inv.UpdateDate = DateTime.UtcNow;

                    _db.Entry(inv).Property(e => e.IsLocked).IsModified   = true;
                    _db.Entry(inv).Property(e => e.LockedBy).IsModified   = true;
                    _db.Entry(inv).Property(e => e.LockedDate).IsModified = true;
                    _db.Entry(inv).Property(e => e.LockReason).IsModified = true;
                    _db.Entry(inv).Property(e => e.UpdateDate).IsModified = true;

                    await WriteAudit("UNLOCK", "Invoice", invoiceNumber, userId, inv.CompanyId, ip,
                        oldValues: $"IsLocked=true,Reason={previousReason}",
                        newValues: "IsLocked=false");

                    await _db.SaveChangesAsync();
                    await tx.CommitAsync();

                    _log.LogInformation("[UNLOCK] Invoice {inv} unlocked by {user}", invoiceNumber, userId);
                    resp.Result       = "pass";
                    resp.ErrorMessage = "Invoice unlocked successfully";
                    resp.Data = new { invoiceNumber, unlockedBy = userId };
                    return resp;
                }
                catch { await tx.RollbackAsync(); throw; }
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "[UNLOCK] Error unlocking invoice {inv}", invoiceNumber);
                return Fail(resp, $"Error unlocking invoice: {ex.Message}");
            }
        }

        // ── 3. Create Sales Return ────────────────────────────────────────────
        public async Task<APIResponse> CreateSalesReturnAsync(
            SalesReturnCreateRequest req, string? effectiveCompanyId, string userId, string ip)
        {
            var resp = new APIResponse();
            try
            {
                var returnType = (req.ReturnType ?? "credit").Trim().ToLowerInvariant();
                if (returnType is not ("credit" or "refund"))
                    return Fail(resp, "Return type must be credit or refund.");

                var paymentMode = (req.PaymentMode ?? string.Empty).Trim().ToLowerInvariant();
                var refundDate = req.RefundDate;
                if (returnType == "refund")
                {
                    if (refundDate is null || refundDate.Value == default)
                        return Fail(resp, "Refund date is required.");
                    if (paymentMode is not ("cash" or "bank_transfer" or "upi" or "card" or "cheque"))
                        return Fail(resp, "Select a valid refund payment mode.");
                    if ((paymentMode is "bank_transfer" or "cheque") && string.IsNullOrWhiteSpace(req.BankName))
                        return Fail(resp, "Bank name is required for bank transfer and cheque refunds.");
                }

                await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
                var inv = await FindInvoice(req.InvoiceNumber, effectiveCompanyId);
                if (inv == null)
                    return Fail(resp, "Invoice not found or access denied");

                if (inv.IsLocked)
                    return Fail(resp, "Invoice is locked. Returns cannot be created against a locked invoice.");

                if (inv.IsInactive)
                    return Fail(resp, "Invoice is inactive/deleted.");

                // Load sold items
                var soldItems = await _db.TblSalesProductinfo_S
                    .Where(s => s.InvoiceNumber == req.InvoiceNumber && s.IsInactive == false
                        && s.InvoiceHeader.CompanyId == inv.CompanyId && s.InvoiceHeader.IsInactive == false)
                    .ToListAsync();

                // Load previous return quantities per product
                var prevReturnQtys = await _db.TblSalesReturns
                    .Where(r => r.InvoiceNumber == req.InvoiceNumber && r.CompanyId == inv.CompanyId)
                    .SelectMany(r => r.Items)
                    .GroupBy(i => i.ProductId)
                    .Select(g => new { ProductId = g.Key, TotalReturned = g.Sum(i => i.Quantity) })
                    .ToListAsync();

                var prevReturnDict = prevReturnQtys.ToDictionary(x => x.ProductId, x => x.TotalReturned);

                // Validate return lines
                if (req.Items.Select(line => line.ProductId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != req.Items.Count)
                    return Fail(resp, "A product can only appear once in a return.");

                var soldByProduct = soldItems.ToDictionary(s => s.ProductId, StringComparer.OrdinalIgnoreCase);
                var requestedProductIds = req.Items.Select(line => line.ProductId).Distinct().ToList();
                var returnProducts = (await _db.TblProducts
                    .Where(product => requestedProductIds.Contains(product.UniqueKeyID))
                    .ToListAsync())
                    .ToDictionary(product => product.UniqueKeyID, StringComparer.OrdinalIgnoreCase);
                foreach (var line in req.Items)
                {
                    if (!soldByProduct.TryGetValue(line.ProductId, out var sold))
                        return Fail(resp, $"Product {line.ProductId} was not sold on invoice {req.InvoiceNumber}");
                    if (!returnProducts.ContainsKey(line.ProductId))
                        return Fail(resp, $"Product {line.ProductId} no longer exists.");

                    var alreadyReturned = prevReturnDict.TryGetValue(line.ProductId, out var pr) ? pr : 0;
                    var maxReturnable   = (sold.Quantity ?? 0) - alreadyReturned;

                    if (line.Quantity <= 0)
                        return Fail(resp, $"Return qty for {line.ProductId} must be > 0");

                    if (line.Quantity > maxReturnable)
                        return Fail(resp, $"{line.ProductId}: return qty {line.Quantity} exceeds returnable qty {maxReturnable} (sold: {sold.Quantity}, already returned: {alreadyReturned})");
                }

                try
                {
                    var returnNo     = await UniqueKeyGenerator.GenerateKeyAsync(_db, PrefixConstants.SalesReturn);
                    var creditNoteNo = await UniqueKeyGenerator.GenerateKeyAsync(_db, PrefixConstants.CreditNote);
                    var cid          = effectiveCompanyId ?? inv.CompanyId ?? "";

                    // Build return header
                    var ret = new TblSalesReturn
                    {
                        ReturnNo      = returnNo,
                        CompanyId     = cid,
                        CustomerId    = inv.CustomerId,
                        InvoiceNumber = req.InvoiceNumber,
                        ReturnDate    = DateTime.UtcNow,
                        ReturnType    = returnType,
                        Reason        = req.Reason,
                        Remark        = req.Remark,
                        RefundDate    = returnType == "refund" ? refundDate : null,
                        PaymentMode   = returnType == "refund" ? paymentMode : null,
                        BankName      = returnType == "refund" ? req.BankName?.Trim() : null,
                        BankRef       = returnType == "refund" ? req.BankRef?.Trim() : null,
                        ChequeNo      = returnType == "refund" ? req.ChequeNo?.Trim() : null,
                        ChequeDate    = returnType == "refund" ? req.ChequeDate : null,
                        Status        = "approved",
                        CreditNoteNo  = creditNoteNo,
                        CreateBy      = userId,
                        CreateDate    = DateTime.UtcNow,
                        CreateIp      = ip
                    };

                    decimal grandTotal = 0m;
                    decimal subtotal   = 0m;
                    decimal totalGst   = 0m;

                    foreach (var line in req.Items)
                    {
                        var sold = soldByProduct[line.ProductId];
                        var soldQuantity = sold.Quantity ?? 0m;
                        var unitTaxable = sold.TaxableAmount.HasValue && soldQuantity > 0m
                            ? sold.TaxableAmount.Value / soldQuantity
                            : sold.RateWithoutTax ?? sold.RateWithTax ?? line.Rate;
                        var gstRate = sold.GstRate.GetValueOrDefault() > 0m
                            ? sold.GstRate!.Value
                            : (sold.CgstRate ?? 0m) + (sold.SgstRate ?? 0m) + (sold.IgstRate ?? 0m);
                        var rate = Math.Round(unitTaxable, 4);
                        var taxable = Math.Round(line.Quantity * rate, 2);
                        var gstAmt    = Math.Round(taxable * (gstRate / 100m), 2);
                        var lineTotal = taxable + gstAmt;

                        subtotal   += taxable;
                        totalGst   += gstAmt;
                        grandTotal += lineTotal;

                        ret.Items.Add(new TblSalesReturnItem
                        {
                            ReturnNo      = returnNo,
                            ProductId     = line.ProductId,
                            ProductName   = returnProducts[line.ProductId].ProductName ?? line.ProductName,
                            Quantity      = line.Quantity,
                            Rate          = rate,
                            TaxableAmount = taxable,
                            GstRate       = gstRate,
                            GstAmount     = gstAmt,
                            TotalAmount   = lineTotal
                        });
                    }

                    ret.Subtotal       = Math.Round(subtotal, 2);
                    ret.TotalGstAmount = Math.Round(totalGst, 2);
                    ret.GrandTotal     = Math.Round(grandTotal, 2);

                    if (returnType == "refund")
                    {
                        var activePaymentNumbers = await _db.TblCustomerPayments.AsNoTracking()
                            .Where(payment => payment.CompanyId == inv.CompanyId
                                && payment.CustomerId == inv.CustomerId
                                && payment.IsActive == true)
                            .Select(payment => payment.PaymentNumber)
                            .ToListAsync();
                        var paidAgainstInvoice = activePaymentNumbers.Count == 0 ? 0m :
                            await _db.TblPaymentAllocations.AsNoTracking()
                                .Where(allocation => allocation.CompanyId == inv.CompanyId
                                    && allocation.CustomerId == inv.CustomerId
                                    && allocation.InvoiceNumber == req.InvoiceNumber
                                    && activePaymentNumbers.Contains(allocation.PaymentNumber))
                                .SumAsync(allocation => (decimal?)allocation.AllocatedAmount) ?? 0m;
                        var refundsAlreadyPaid = await _db.TblSalesReturns.AsNoTracking()
                            .Where(previous => previous.CompanyId == inv.CompanyId
                                && previous.InvoiceNumber == req.InvoiceNumber
                                && previous.ReturnType == "refund"
                                && previous.Status == "approved")
                            .SumAsync(previous => (decimal?)previous.GrandTotal) ?? 0m;
                        var refundableBalance = Math.Max(0m, paidAgainstInvoice - refundsAlreadyPaid);
                        if (ret.GrandTotal > refundableBalance)
                            return Fail(resp, $"Refund exceeds the amount actually received for this invoice. Maximum remaining refundable amount: {refundableBalance:N2}. Use a credit note for any unpaid balance.");
                    }
                    await _db.TblSalesReturns.AddAsync(ret);

                    // Update invoice total_returns
                    inv.TotalReturns = Math.Round(inv.TotalReturns + grandTotal, 2);
                    inv.UpdateDate   = DateTime.UtcNow;
                    _db.Entry(inv).Property(e => e.TotalReturns).IsModified = true;
                    _db.Entry(inv).Property(e => e.UpdateDate).IsModified   = true;

                    // Stock: items returned go back into inventory (RETURN_IN)
                    foreach (var line in req.Items)
                    {
                        var product = returnProducts[line.ProductId];
                        decimal before = product.StockQty ?? 0m;
                        decimal after  = before + line.Quantity;

                        product.StockQty = after;
                        _db.Entry(product).Property(e => e.StockQty).IsModified = true;
                        var sold = soldByProduct[line.ProductId];
                        var rate = sold.TaxableAmount.HasValue && (sold.Quantity ?? 0m) > 0m
                            ? Math.Round(sold.TaxableAmount.Value / sold.Quantity!.Value, 4)
                            : sold.RateWithoutTax ?? sold.RateWithTax ?? line.Rate;

                        await _db.TblStockMovements.AddAsync(new TblStockMovement
                        {
                            CompanyId     = cid,
                            ProductId     = line.ProductId,
                            MovementType  = "RETURN_IN",
                            ReferenceType = "SALES_RETURN",
                            ReferenceNo   = returnNo,
                            Quantity      = line.Quantity,
                            Rate          = rate,
                            StockBefore   = before,
                            StockAfter    = after,
                            MovementDate  = DateTime.UtcNow,
                            CreateBy      = userId,
                            CreateIp      = ip
                        });
                    }

                    // Customer ledger: CREDIT entry (CreditAmount = grandTotal, reduces outstanding)
                    // CreditAmount > 0 means money owed to customer (credit note).
                    // OutstandingAmount is negative — reduces the customer's balance.
                    await _db.TblCustomerLedgers.AddAsync(new TblCustomerLedger
                    {
                        CompanyId         = cid,
                        CustomerId        = inv.CustomerId,
                        ReferenceType     = "RETURN",
                        ReferenceNumber   = returnNo,
                        ReferenceDate     = DateTime.UtcNow,
                        DebitAmount       = 0m,
                        CreditAmount      = grandTotal,          // credit to customer
                        OutstandingAmount = -grandTotal,         // reduces outstanding
                        OriginalDueDate   = DateTime.UtcNow,
                        DaysOverdue       = 0,
                        AgeingBucket      = "0-30",
                        Description       = $"Sales Return {returnNo} | Credit Note {creditNoteNo} | Invoice {req.InvoiceNumber}",
                        Notes             = creditNoteNo,
                        IsReconciled      = false,
                        CreateDate        = DateTime.UtcNow,
                        CreateBy          = userId,
                        CreateIp          = ip,
                        IsActive          = true
                    });

                    if (returnType == "refund")
                    {
                        var accountName = paymentMode == "cash"
                            ? "Cash"
                            : string.IsNullOrWhiteSpace(req.BankName) ? paymentMode : req.BankName.Trim();
                        _db.TblCashBankLedgers.Add(new TblCashBankLedger
                        {
                            CompanyId = cid,
                            TransactionType = "SALES_REFUND",
                            ReferenceNumber = returnNo,
                            TransactionDate = refundDate!.Value,
                            PaymentMode = paymentMode,
                            BankName = req.BankName?.Trim(),
                            AccountName = accountName,
                            BankRef = req.BankRef?.Trim() ?? req.ChequeNo?.Trim(),
                            ChequeNo = req.ChequeNo?.Trim(),
                            ChequeDate = req.ChequeDate,
                            DebitAmount = 0m,
                            CreditAmount = grandTotal,
                            Description = $"Sales refund {returnNo} against invoice {req.InvoiceNumber}; credit note {creditNoteNo}",
                            CreateBy = userId,
                            CreateDate = DateTime.UtcNow,
                            CreateIp = ip
                        });

                        await _db.TblCustomerLedgers.AddAsync(new TblCustomerLedger
                        {
                            CompanyId = cid,
                            CustomerId = inv.CustomerId,
                            ReferenceType = "REFUND",
                            ReferenceNumber = returnNo,
                            ReferenceDate = refundDate.Value,
                            DebitAmount = grandTotal,
                            CreditAmount = 0m,
                            OutstandingAmount = grandTotal,
                            OriginalDueDate = refundDate.Value,
                            DaysOverdue = 0,
                            AgeingBucket = "0-30",
                            Description = $"Cash refund {returnNo} via {paymentMode} | Sales return {returnNo} | Credit Note {creditNoteNo}",
                            Notes = req.BankRef?.Trim(),
                            IsReconciled = false,
                            CreateDate = DateTime.UtcNow,
                            CreateBy = userId,
                            CreateIp = ip,
                            IsActive = true
                        });
                    }

                    // Audit log
                    _db.TblAuditLogs.Add(new TblAuditLog
                    {
                        Action = "CREATE",
                        Entity = "SalesReturn",
                        EntityId = returnNo,
                        ActorUserId = userId,
                        ActorCompanyId = cid,
                        TargetCompanyId = cid,
                        IsCrossCompany = false,
                        ActionTime = DateTime.UtcNow,
                        IpAddress = ip,
                        NewValues = $"Invoice={req.InvoiceNumber},ReturnNo={returnNo},CreditNoteNo={creditNoteNo},Amount={grandTotal},Type={returnType},Reason={req.Reason},PaymentMode={paymentMode}"
                    });

                    await _db.SaveChangesAsync();
                    await tx.CommitAsync();

                    // Refresh outstanding summary (best-effort, outside tx)
                    try { await _ledger.RefreshOutstandingSummary(cid); }
                    catch (Exception exR) { _log.LogWarning("[RETURN] Outstanding refresh failed: {msg}", exR.Message); }

                    _log.LogInformation("[RETURN] {rno} created for invoice {inv} by {user}", returnNo, req.InvoiceNumber, userId);

                    resp.Result       = "pass";
                    resp.ErrorMessage = "Sales return created successfully";
                    resp.Data = new SalesReturnResponse
                    {
                        ReturnNo      = returnNo,
                        CreditNoteNo  = creditNoteNo,
                        ReturnType    = returnType,
                        GrandTotal    = grandTotal,
                        InvoiceNumber = req.InvoiceNumber,
                        ReturnDate    = ret.ReturnDate,
                        RefundDate    = ret.RefundDate,
                        PaymentMode   = ret.PaymentMode,
                        Message       = $"Return {returnNo} created. Credit note {creditNoteNo} issued."
                    };
                    return resp;
                }
                catch { await tx.RollbackAsync(); throw; }
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "[RETURN] Error creating return for invoice {inv}", req.InvoiceNumber);
                return Fail(resp, $"Error creating return: {ex.Message}");
            }
        }

        // ── 4. Reports ────────────────────────────────────────────────────────
        public async Task<APIResponse> GetSalesReportAsync(SalesReportQuery query, bool isSuperAdmin)
        {
            var resp = new APIResponse();
            try
            {
                if (query.ReportType == "returns")
                    resp.Data = await BuildReturnReport(query, isSuperAdmin);
                else
                    resp.Data = await BuildSalesReport(query, isSuperAdmin);

                resp.Result = "pass";
                return resp;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "[REPORT] Error generating sales report");
                return Fail(resp, $"Report error: {ex.Message}");
            }
        }

        public async Task<(byte[] data, string fileName)> ExportSalesCsvAsync(SalesReportQuery query, bool isSuperAdmin)
        {
            if (query.ReportType == "returns")
            {
                var rows = await BuildReturnReport(query, isSuperAdmin);
                return (BuildReturnCsv(rows), $"SalesReturns_{DateTime.UtcNow:yyyyMMdd}.csv");
            }
            else
            {
                var rows = await BuildSalesReport(query, isSuperAdmin);
                return (BuildSalesCsv(rows), $"SalesReport_{DateTime.UtcNow:yyyyMMdd}.csv");
            }
        }

        // ── Private helpers ───────────────────────────────────────────────────

        public async Task<List<SalesReturnableItemResponse>> GetReturnableItemsAsync(string invoiceNumber, string? companyId)
        {
            var invoice = await FindInvoice(invoiceNumber, companyId);
            if (invoice == null || invoice.IsLocked || invoice.IsInactive)
                return new List<SalesReturnableItemResponse>();

            var soldItems = await _db.TblSalesProductinfo_S.AsNoTracking()
                .Where(item => item.InvoiceNumber == invoiceNumber && item.IsInactive == false
                    && item.InvoiceHeader.CompanyId == invoice.CompanyId && item.InvoiceHeader.IsInactive == false)
                .ToListAsync();
            var returnedQuantities = await _db.TblSalesReturns.AsNoTracking()
                .Where(salesReturn => salesReturn.InvoiceNumber == invoiceNumber && salesReturn.CompanyId == invoice.CompanyId)
                .SelectMany(salesReturn => salesReturn.Items)
                .GroupBy(item => item.ProductId)
                .Select(group => new { ProductId = group.Key, Quantity = group.Sum(item => item.Quantity) })
                .ToDictionaryAsync(row => row.ProductId, row => row.Quantity);
            var productIds = soldItems.Select(item => item.ProductId).Distinct().ToList();
            var products = await _db.TblProducts.AsNoTracking()
                .Where(product => productIds.Contains(product.UniqueKeyID))
                .ToDictionaryAsync(product => product.UniqueKeyID);

            return soldItems.Select(item =>
            {
                var soldQuantity = item.Quantity ?? 0m;
                var previouslyReturned = returnedQuantities.TryGetValue(item.ProductId, out var quantity) ? quantity : 0m;
                var taxableUnitRate = item.TaxableAmount.HasValue && soldQuantity > 0m
                    ? item.TaxableAmount.Value / soldQuantity
                    : item.RateWithoutTax ?? item.RateWithTax ?? 0m;
                var gstRate = item.GstRate.GetValueOrDefault() > 0m
                    ? item.GstRate!.Value
                    : (item.CgstRate ?? 0m) + (item.SgstRate ?? 0m) + (item.IgstRate ?? 0m);
                products.TryGetValue(item.ProductId, out var product);
                return new SalesReturnableItemResponse
                {
                    ProductId = item.ProductId,
                    ProductName = product?.ProductName,
                    SoldQuantity = soldQuantity,
                    PreviouslyReturnedQuantity = previouslyReturned,
                    ReturnableQuantity = Math.Max(0m, soldQuantity - previouslyReturned),
                    Rate = Math.Round(taxableUnitRate, 4),
                    GstRate = gstRate
                };
            }).Where(item => item.ReturnableQuantity > 0m).ToList();
        }

        private async Task<TblInvoiceHeader?> FindInvoice(string invoiceNumber, string? companyId)
        {
            var q = _db.TblInvoicesHeaders
                .Where(i => i.InvoiceNumber == invoiceNumber && i.IsInactive == false);

            if (!string.IsNullOrWhiteSpace(companyId))
                q = q.Where(i => i.CompanyId == companyId);

            return await q.FirstOrDefaultAsync();
        }

        private async Task<List<SalesReportRow>> BuildSalesReport(SalesReportQuery q, bool isSuper)
        {
            if (!isSuper && string.IsNullOrWhiteSpace(q.CompanyId))
                return new List<SalesReportRow>();

            var invoices = _db.TblInvoicesHeaders.AsNoTracking()
                .Where(i => i.IsInactive == false);

            if (!isSuper)
                invoices = invoices.Where(i => i.CompanyId == q.CompanyId);
            else if (!string.IsNullOrWhiteSpace(q.CompanyId))
                invoices = invoices.Where(i => i.CompanyId == q.CompanyId);

            if (!string.IsNullOrWhiteSpace(q.CustomerId))
                invoices = invoices.Where(i => i.CustomerId == q.CustomerId);
            if (q.FromDate.HasValue)
                invoices = invoices.Where(i => i.InvoiceDate >= q.FromDate.Value);
            if (q.ToDate.HasValue)
                invoices = invoices.Where(i => i.InvoiceDate < q.ToDate.Value.Date.AddDays(1));

            var rawList = await invoices
                .Select(i => new
                {
                    i.InvoiceNumber, i.DisplayInvNumber, i.InvoiceDate,
                    i.CompanyId, i.CustomerId, i.TotalAmount, i.TotalReturns,
                    i.IsApproved, i.IsLocked, i.ApprovedBy, i.ApprovedDate
                })
                .ToListAsync();

            // Resolve names in memory (separate queries to avoid EF join complexity)
            var companyIds = rawList.Select(x => x.CompanyId).Where(id => id != null)
                .Distinct().ToHashSet(StringComparer.OrdinalIgnoreCase);
            var customerIds = rawList.Select(x => x.CustomerId).Where(id => id != null)
                .Distinct().ToHashSet(StringComparer.OrdinalIgnoreCase);

            var allCompanies = await _db.TblCompaniesImproved.AsNoTracking()
                .Select(c => new { c.CompanyId, c.Name }).ToListAsync();
            var companies = allCompanies
                .Where(c => c.CompanyId != null && companyIds.Contains(c.CompanyId))
                .GroupBy(c => c.CompanyId!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);

            var companyFilter = q.CompanyId;
            var allCustomers = await _db.TblCustomers.AsNoTracking()
                .Where(c => !string.IsNullOrWhiteSpace(companyFilter)
                    ? c.CompanyId == companyFilter
                    : c.CompanyId != null)
                .Select(c => new { c.UniqueKeyID, c.Name }).ToListAsync();
            var customers = allCustomers
                .Where(c => c.UniqueKeyID != null && customerIds.Contains(c.UniqueKeyID))
                .GroupBy(c => c.UniqueKeyID!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);

            return rawList.Select(x => new SalesReportRow
            {
                InvoiceNumber    = x.InvoiceNumber,
                DisplayInvNumber = x.DisplayInvNumber,
                InvoiceDate      = x.InvoiceDate,
                CompanyId        = x.CompanyId,
                CompanyName      = x.CompanyId != null && companies.TryGetValue(x.CompanyId, out var cn) ? cn : null,
                CustomerId       = x.CustomerId,
                CustomerName     = customers.TryGetValue(x.CustomerId, out var cun) ? cun : null,
                TotalAmount      = x.TotalAmount ?? 0,
                TotalReturns     = x.TotalReturns,
                NetAmount        = (x.TotalAmount ?? 0) - x.TotalReturns,
                IsApproved       = x.IsApproved,
                IsLocked         = x.IsLocked,
                ApprovedBy       = x.ApprovedBy,
                ApprovedDate     = x.ApprovedDate
            }).OrderByDescending(r => r.InvoiceDate).ToList();
        }

        private async Task<List<SalesReturnReportRow>> BuildReturnReport(SalesReportQuery q, bool isSuper)
        {
            if (!isSuper && string.IsNullOrWhiteSpace(q.CompanyId))
                return new List<SalesReturnReportRow>();

            var returns = _db.TblSalesReturns.AsNoTracking();

            if (!isSuper)
                returns = returns.Where(r => r.CompanyId == q.CompanyId);
            else if (!string.IsNullOrWhiteSpace(q.CompanyId))
                returns = returns.Where(r => r.CompanyId == q.CompanyId);

            if (!string.IsNullOrWhiteSpace(q.CustomerId))
                returns = returns.Where(r => r.CustomerId == q.CustomerId);
            if (q.FromDate.HasValue)
                returns = returns.Where(r => r.ReturnDate >= q.FromDate.Value);
            if (q.ToDate.HasValue)
                returns = returns.Where(r => r.ReturnDate < q.ToDate.Value.Date.AddDays(1));

            var rawList = await returns
                .Select(r => new
                {
                    r.ReturnNo, r.InvoiceNumber, r.ReturnDate,
                    r.CustomerId, r.ReturnType, r.GrandTotal, r.CreditNoteNo, r.Reason, r.RefundDate, r.PaymentMode
                })
                .ToListAsync();

            // Resolve display inv numbers and customer names
            var invNums = rawList.Select(x => x.InvoiceNumber).Where(n => n != null)
                 .Distinct().ToHashSet(StringComparer.OrdinalIgnoreCase);
            var customerIds = rawList.Select(x => x.CustomerId).Where(id => id != null)
                .Distinct().ToHashSet(StringComparer.OrdinalIgnoreCase);

            var companyFilter = q.CompanyId;
            var allInvoices = await _db.TblInvoicesHeaders.AsNoTracking()
                .Where(i => !string.IsNullOrWhiteSpace(companyFilter)
                    ? i.CompanyId == companyFilter
                    : i.IsInactive == false)
                .Select(i => new { i.InvoiceNumber, i.DisplayInvNumber }).ToListAsync();
            var displayNums = allInvoices
                .Where(i => i.InvoiceNumber != null && invNums.Contains(i.InvoiceNumber))
                .GroupBy(i => i.InvoiceNumber!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().DisplayInvNumber, StringComparer.OrdinalIgnoreCase);

            var allCustomers = await _db.TblCustomers.AsNoTracking()
                .Where(c => !string.IsNullOrWhiteSpace(companyFilter)
                    ? c.CompanyId == companyFilter
                    : c.CompanyId != null)
                .Select(c => new { c.UniqueKeyID, c.Name }).ToListAsync();
            var customers = allCustomers
                .Where(c => c.UniqueKeyID != null && customerIds.Contains(c.UniqueKeyID))
                .GroupBy(c => c.UniqueKeyID!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);

            return rawList.Select(x => new SalesReturnReportRow
            {
                ReturnNo         = x.ReturnNo,
                InvoiceNumber    = x.InvoiceNumber,
                DisplayInvNumber = displayNums.TryGetValue(x.InvoiceNumber, out var dn) ? dn : null,
                ReturnDate       = x.ReturnDate,
                CustomerName     = customers.TryGetValue(x.CustomerId, out var cun) ? cun : null,
                ReturnType       = x.ReturnType,
                GrandTotal       = x.GrandTotal,
                CreditNoteNo     = x.CreditNoteNo,
                Reason           = x.Reason,
                RefundDate       = x.RefundDate,
                PaymentMode      = x.PaymentMode
            }).OrderByDescending(r => r.ReturnDate).ToList();
        }

        private static byte[] BuildSalesCsv(List<SalesReportRow> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine("InvoiceNumber,DisplayNo,Date,CompanyId,Company,CustomerId,Customer,TotalAmount,TotalReturns,NetAmount,Approved,Locked,ApprovedBy,ApprovedDate");
            foreach (var r in rows)
                sb.AppendLine(string.Join(",",
                    C(r.InvoiceNumber), C(r.DisplayInvNumber),
                    r.InvoiceDate.ToString("yyyy-MM-dd"),
                    C(r.CompanyId), C(r.CompanyName), C(r.CustomerId), C(r.CustomerName),
                    r.TotalAmount, r.TotalReturns, r.NetAmount,
                    r.IsApproved ? "Yes" : "No", r.IsLocked ? "Yes" : "No",
                    C(r.ApprovedBy), r.ApprovedDate?.ToString("yyyy-MM-dd") ?? ""
                ));
            return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        }

        private static byte[] BuildReturnCsv(List<SalesReturnReportRow> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine("ReturnNo,InvoiceNumber,DisplayNo,ReturnDate,Customer,ReturnType,GrandTotal,CreditNoteNo,RefundDate,PaymentMode,Reason");
            foreach (var r in rows)
                sb.AppendLine(string.Join(",",
                    C(r.ReturnNo), C(r.InvoiceNumber), C(r.DisplayInvNumber),
                    r.ReturnDate.ToString("yyyy-MM-dd"),
                    C(r.CustomerName), C(r.ReturnType), C(r.GrandTotal.ToString("N2", CultureInfo.GetCultureInfo("en-IN"))),
                    C(r.CreditNoteNo), r.RefundDate?.ToString("yyyy-MM-dd") ?? "",
                    C(r.PaymentMode), C(r.Reason)
                ));
            return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        }

        private static string C(string? v)
        {
            if (string.IsNullOrEmpty(v)) return "";
            return (v.Contains(',') || v.Contains('"') || v.Contains('\n'))
                ? $"\"{v.Replace("\"", "\"\"")}\""
                : v;
        }

        private async Task WriteAudit(string action, string entity, string entityId,
            string actorUserId, string? companyId, string ip, string? oldValues, string? newValues)
        {
            try
            {
                await _db.TblAuditLogs.AddAsync(new TblAuditLog
                {
                    Action          = action,
                    Entity          = entity,
                    EntityId        = entityId,
                    ActorUserId     = actorUserId,
                    ActorCompanyId  = companyId,
                    TargetCompanyId = companyId,
                    IsCrossCompany  = false,
                    ActionTime      = DateTime.UtcNow,
                    IpAddress       = ip,
                    OldValues       = oldValues,
                    NewValues       = newValues
                });
            }
            catch (Exception ex)
            {
                _log.LogWarning("[AUDIT] Write failed: {msg}", ex.Message);
            }
        }

        private static APIResponse Fail(APIResponse r, string msg)
        {
            r.Result       = "fail";
            r.ErrorMessage = msg;
            return r;
        }
    }
}

