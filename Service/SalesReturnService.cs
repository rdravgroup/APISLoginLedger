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
                var inv = await FindInvoice(req.InvoiceNumber, effectiveCompanyId);
                if (inv == null)
                    return Fail(resp, "Invoice not found or access denied");

                if (inv.IsLocked)
                    return Fail(resp, "Invoice is locked. Returns cannot be created against a locked invoice.");

                if (inv.IsInactive)
                    return Fail(resp, "Invoice is inactive/deleted.");

                // Load sold items
                var soldItems = await _db.TblSalesProductinfo_S
                    .Where(s => s.InvoiceNumber == req.InvoiceNumber && s.IsInactive == false)
                    .ToListAsync();

                // Load previous return quantities per product
                var prevReturnQtys = await _db.TblSalesReturns
                    .Where(r => r.InvoiceNumber == req.InvoiceNumber)
                    .SelectMany(r => r.Items)
                    .GroupBy(i => i.ProductId)
                    .Select(g => new { ProductId = g.Key, TotalReturned = g.Sum(i => i.Quantity) })
                    .ToListAsync();

                var prevReturnDict = prevReturnQtys.ToDictionary(x => x.ProductId, x => x.TotalReturned);

                // Validate return lines
                foreach (var line in req.Items)
                {
                    var sold = soldItems.FirstOrDefault(s => s.ProductId == line.ProductId);
                    if (sold == null)
                        return Fail(resp, $"Product {line.ProductId} was not sold on invoice {req.InvoiceNumber}");

                    var alreadyReturned = prevReturnDict.TryGetValue(line.ProductId, out var pr) ? pr : 0;
                    var maxReturnable   = (sold.Quantity ?? 0) - alreadyReturned;

                    if (line.Quantity <= 0)
                        return Fail(resp, $"Return qty for {line.ProductId} must be > 0");

                    if (line.Quantity > maxReturnable)
                        return Fail(resp, $"{line.ProductId}: return qty {line.Quantity} exceeds returnable qty {maxReturnable} (sold: {sold.Quantity}, already returned: {alreadyReturned})");
                }

                await using var tx = await _db.Database.BeginTransactionAsync();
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
                        ReturnType    = req.ReturnType ?? "credit",
                        Reason        = req.Reason,
                        Remark        = req.Remark,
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
                        var taxable   = Math.Round(line.Quantity * line.Rate, 2);
                        var gstAmt    = Math.Round(taxable * (line.GstRate / 100m), 2);
                        var lineTotal = taxable + gstAmt;

                        subtotal   += taxable;
                        totalGst   += gstAmt;
                        grandTotal += lineTotal;

                        ret.Items.Add(new TblSalesReturnItem
                        {
                            ReturnNo      = returnNo,
                            ProductId     = line.ProductId,
                            ProductName   = line.ProductName,
                            Quantity      = line.Quantity,
                            Rate          = line.Rate,
                            TaxableAmount = taxable,
                            GstRate       = line.GstRate,
                            GstAmount     = gstAmt,
                            TotalAmount   = lineTotal
                        });
                    }

                    ret.Subtotal       = Math.Round(subtotal, 2);
                    ret.TotalGstAmount = Math.Round(totalGst, 2);
                    ret.GrandTotal     = Math.Round(grandTotal, 2);

                    await _db.TblSalesReturns.AddAsync(ret);

                    // Update invoice total_returns
                    inv.TotalReturns = Math.Round(inv.TotalReturns + grandTotal, 2);
                    inv.UpdateDate   = DateTime.UtcNow;
                    _db.Entry(inv).Property(e => e.TotalReturns).IsModified = true;
                    _db.Entry(inv).Property(e => e.UpdateDate).IsModified   = true;

                    // Stock: items returned go back into inventory (RETURN_IN)
                    foreach (var line in req.Items)
                    {
                        var product    = await _db.TblProducts.FirstOrDefaultAsync(p => p.UniqueKeyID == line.ProductId);
                        decimal before = product?.StockQty ?? 0m;
                        decimal after  = before + line.Quantity;

                        if (product != null)
                        {
                            product.StockQty = after;
                            _db.Entry(product).Property(e => e.StockQty).IsModified = true;
                        }

                        await _db.TblStockMovements.AddAsync(new TblStockMovement
                        {
                            CompanyId     = cid,
                            ProductId     = line.ProductId,
                            MovementType  = "RETURN_IN",
                            ReferenceType = "SALES_RETURN",
                            ReferenceNo   = returnNo,
                            Quantity      = line.Quantity,
                            Rate          = line.Rate,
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

                    // Audit log
                    await WriteAudit("CREATE", "SalesReturn", returnNo, userId, cid, ip,
                        oldValues: null,
                        newValues: $"Invoice={req.InvoiceNumber},ReturnNo={returnNo},CreditNoteNo={creditNoteNo},Amount={grandTotal},Type={req.ReturnType}");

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
                        ReturnType    = req.ReturnType ?? "credit",
                        GrandTotal    = grandTotal,
                        InvoiceNumber = req.InvoiceNumber,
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
                invoices = invoices.Where(i => i.InvoiceDate <= q.ToDate.Value);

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

            if (q.FromDate.HasValue)
                returns = returns.Where(r => r.ReturnDate >= q.FromDate.Value);
            if (q.ToDate.HasValue)
                returns = returns.Where(r => r.ReturnDate <= q.ToDate.Value);

            var rawList = await returns
                .Select(r => new
                {
                    r.ReturnNo, r.InvoiceNumber, r.ReturnDate,
                    r.CustomerId, r.ReturnType, r.GrandTotal, r.CreditNoteNo, r.Reason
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
                Reason           = x.Reason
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
            sb.AppendLine("ReturnNo,InvoiceNumber,DisplayNo,ReturnDate,Customer,ReturnType,GrandTotal,CreditNoteNo,Reason");
            foreach (var r in rows)
                sb.AppendLine(string.Join(",",
                    C(r.ReturnNo), C(r.InvoiceNumber), C(r.DisplayInvNumber),
                    r.ReturnDate.ToString("yyyy-MM-dd"),
                    C(r.CustomerName), C(r.ReturnType), r.GrandTotal,
                    C(r.CreditNoteNo), C(r.Reason)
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
