using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace store_app_apis.Service
{
    public class PurchaseService : IPurchaseService
    {
        private readonly StoreAppContext _db;
        private readonly ILogger<PurchaseService> _logger;
        private readonly IHostEnvironment _hostEnvironment;

        public PurchaseService(StoreAppContext db, ILogger<PurchaseService> logger, IHostEnvironment hostEnvironment)
        {
            _db     = db;
            _logger = logger;
            _hostEnvironment = hostEnvironment;
        }

        // ─────────────────────────────────────────────────────────────────────
        // VENDOR
        // ─────────────────────────────────────────────────────────────────────
        public async Task<APIResponse> GetVendors(string companyId, string? filter, bool activeOnly)
        {
            try
            {
                var q = _db.TblVendors.Where(v => v.CompanyId == companyId);
                if (activeOnly) q = q.Where(v => v.IsActive);
                if (!string.IsNullOrWhiteSpace(filter))
                {
                    var f = filter.Trim().ToLower();
                    q = q.Where(v =>
                        v.VendorName.ToLower().Contains(f) ||
                        (v.Gstin != null && v.Gstin.ToLower().Contains(f)) ||
                        (v.Phone != null && v.Phone.Contains(f)) ||
                        (v.Mobile != null && v.Mobile.Contains(f)));
                }

                // Pull vendors; then for each get outstanding from ledger in C#
                // (avoids complex join; vendor table is small per company)
                var vendors = await q.AsNoTracking()
                    .OrderBy(v => v.VendorName)
                    .ToListAsync();

                // FIX: use ToListAsync() first (parameterless) then group in C#
                // to avoid OPENJSON translation on older SQL Server compat levels.
                var vendorIds = vendors.Select(v => v.VendorId)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var ledgerRows = await _db.TblPurchaseLedgers
                    .Where(l => l.CompanyId == companyId && l.IsActive)
                    .AsNoTracking().ToListAsync();
                var outstanding = ledgerRows
                    .Where(l => vendorIds.Contains(l.VendorId))
                    .GroupBy(l => l.VendorId, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Sum(l => l.CreditAmount - l.DebitAmount),
                        StringComparer.OrdinalIgnoreCase);

                var result = vendors.Select(v => new VendorListDto
                {
                    VendorId      = v.VendorId,
                    CompanyId     = v.CompanyId,
                    VendorName    = v.VendorName,
                    ContactPerson = v.ContactPerson,
                    Phone         = v.Phone,
                    Mobile        = v.Mobile,
                    Email         = v.Email,
                    Gstin         = v.Gstin,
                    City          = v.City,
                    StateName     = v.StateName,
                    Rating        = v.Rating,
                    IsActive      = v.IsActive,
                    CreditLimit   = v.CreditLimit,
                    OutstandingBalance = outstanding.TryGetValue(v.VendorId, out var ob) ? ob : 0m
                }).ToList();

                return new APIResponse { Result = "pass", Data = result };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] GetVendors error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> GetVendorById(string vendorId, string companyId)
        {
            try
            {
                var v = await _db.TblVendors
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.VendorId == vendorId && x.CompanyId == companyId);
                if (v == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Vendor not found" };

                // Outstanding: pull all for this company, filter in C#
                var ledgerRows = await _db.TblPurchaseLedgers
                    .Where(l => l.CompanyId == companyId && l.VendorId == vendorId && l.IsActive)
                    .AsNoTracking().ToListAsync();
                var outstanding = ledgerRows.Sum(l => l.CreditAmount - l.DebitAmount);
                var lastTx = ledgerRows.OrderByDescending(l => l.ReferenceDate)
                    .Select(l => (DateTime?)l.ReferenceDate).FirstOrDefault();

                var dto = MapToDto(v);
                dto.OutstandingBalance   = outstanding;
                dto.LastTransactionDate  = lastTx;

                return new APIResponse { Result = "pass", Data = dto };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] GetVendorById error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> CreateVendor(VendorDto dto, string createdBy, string ip)
        {
            try
            {
                var vendorId = await UniqueKeyGenerator.GenerateKeyAsync(_db, "VEN");
                var entity = new TblVendor
                {
                    VendorId       = vendorId,
                    CompanyId      = dto.CompanyId,
                    VendorName     = dto.VendorName,
                    ContactPerson  = dto.ContactPerson,
                    Email          = dto.Email,
                    Phone          = dto.Phone,
                    Mobile         = dto.Mobile,
                    Address        = dto.Address,
                    City           = dto.City,
                    StateName      = dto.StateName,
                    StateCode      = dto.StateCode,
                    CountryName    = dto.CountryName ?? "India",
                    Pincode        = dto.Pincode,
                    Gstin          = dto.Gstin,
                    Pan            = dto.Pan,
                    PaymentTermsDays = dto.PaymentTermsDays,
                    BankName       = dto.BankName,
                    BankAccountNo  = dto.BankAccountNo,
                    BankIfsc       = dto.BankIfsc,
                    OpeningBalance = dto.OpeningBalance,
                    CreditLimit    = dto.CreditLimit,
                    Rating         = dto.Rating,
                    IsActive       = dto.IsActive,
                    Notes          = dto.Notes,
                    CreateBy       = createdBy,
                    CreateDate     = DateTime.UtcNow,
                    CreateIp       = ip
                };

                _db.TblVendors.Add(entity);

                // If opening balance, create ledger entry
                if (dto.OpeningBalance > 0)
                {
                    _db.TblPurchaseLedgers.Add(new TblPurchaseLedger
                    {
                        CompanyId        = dto.CompanyId,
                        VendorId         = vendorId,
                        ReferenceType    = "OPENING_BALANCE",
                        ReferenceNumber  = vendorId,
                        ReferenceDate    = DateTime.UtcNow,
                        DebitAmount      = 0m,
                        CreditAmount     = dto.OpeningBalance,
                        OutstandingAmount = dto.OpeningBalance,
                        Description      = $"Opening balance for {dto.VendorName}",
                        IsActive         = true,
                        CreateBy         = createdBy,
                        CreateDate       = DateTime.UtcNow,
                        CreateIp         = ip
                    });
                }

                await _db.SaveChangesAsync();
                return new APIResponse { Result = "pass", Data = new { vendorId }, ErrorMessage = "Vendor created successfully" };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] CreateVendor error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> UpdateVendor(VendorDto dto, string updatedBy, string ip)
        {
            try
            {
                var entity = await _db.TblVendors
                    .FirstOrDefaultAsync(v => v.VendorId == dto.VendorId && v.CompanyId == dto.CompanyId);
                if (entity == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Vendor not found" };

                entity.VendorName      = dto.VendorName;
                entity.ContactPerson   = dto.ContactPerson;
                entity.Email           = dto.Email;
                entity.Phone           = dto.Phone;
                entity.Mobile          = dto.Mobile;
                entity.Address         = dto.Address;
                entity.City            = dto.City;
                entity.StateName       = dto.StateName;
                entity.StateCode       = dto.StateCode;
                entity.CountryName     = dto.CountryName;
                entity.Pincode         = dto.Pincode;
                entity.Gstin           = dto.Gstin;
                entity.Pan             = dto.Pan;
                entity.PaymentTermsDays = dto.PaymentTermsDays;
                entity.BankName        = dto.BankName;
                entity.BankAccountNo   = dto.BankAccountNo;
                entity.BankIfsc        = dto.BankIfsc;
                entity.CreditLimit     = dto.CreditLimit;
                entity.Rating          = dto.Rating;
                entity.IsActive        = dto.IsActive;
                entity.Notes           = dto.Notes;
                entity.UpdateBy        = updatedBy;
                entity.UpdateDate      = DateTime.UtcNow;
                entity.UpdateIp        = ip;

                await _db.SaveChangesAsync();
                return new APIResponse { Result = "pass", ErrorMessage = "Vendor updated successfully" };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] UpdateVendor error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> DeleteVendor(string vendorId, string companyId)
        {
            try
            {
                var entity = await _db.TblVendors
                    .FirstOrDefaultAsync(v => v.VendorId == vendorId && v.CompanyId == companyId);
                if (entity == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Vendor not found" };

                // Check for existing transactions
                var hasTransactions = await _db.TblPurchaseInvoices
                    .AnyAsync(i => i.VendorId == vendorId && i.CompanyId == companyId);
                if (hasTransactions)
                {
                    // Soft delete — cannot hard delete if invoices exist
                    entity.IsActive   = false;
                    entity.UpdateDate = DateTime.UtcNow;
                    await _db.SaveChangesAsync();
                    return new APIResponse { Result = "pass", ErrorMessage = "Vendor deactivated (has linked invoices)" };
                }

                _db.TblVendors.Remove(entity);
                await _db.SaveChangesAsync();
                return new APIResponse { Result = "pass", ErrorMessage = "Vendor deleted successfully" };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] DeleteVendor error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> GetVendorLedger(string vendorId, string companyId)
        {
            try
            {
                var rows = await _db.TblPurchaseLedgers
                    .Where(l => l.VendorId == vendorId && l.CompanyId == companyId && l.IsActive)
                    .AsNoTracking()
                    .OrderByDescending(l => l.ReferenceDate)
                    .ToListAsync();
                var refundNumbers = rows
                    .Where(row => row.ReferenceType == "REFUND")
                    .Select(row => row.ReferenceNumber)
                    .Distinct()
                    .ToList();
                var refunds = await _db.TblPurchaseRefunds
                    .Where(refund => refund.CompanyId == companyId && refundNumbers.Contains(refund.RefundNo))
                    .AsNoTracking()
                    .ToDictionaryAsync(refund => refund.RefundNo);

                var dtos = rows.Select(l =>
                {
                    refunds.TryGetValue(l.ReferenceNumber, out var refund);
                    return new PurchaseLedgerDto
                    {
                        LedgerId          = l.LedgerId,
                        VendorId          = l.VendorId,
                        ReferenceType     = l.ReferenceType,
                        ReferenceNumber   = l.ReferenceNumber,
                        ReferenceDate     = l.ReferenceDate,
                        DebitAmount       = l.DebitAmount,
                        CreditAmount      = l.CreditAmount,
                        OutstandingAmount = l.OutstandingAmount,
                        DueDate           = l.DueDate,
                        Description       = l.Description,
                        RelatedReference  = refund == null ? null : refund.PiNumber ?? refund.ReturnNo ?? "Advance / General",
                        PaymentMode       = refund?.PaymentMode,
                        RefundAmount      = refund?.RefundAmount ?? 0m,
                        IsOverdue         = l.DueDate.HasValue && l.DueDate.Value.Date < DateTime.UtcNow.Date && l.OutstandingAmount > 0m,
                        DaysOverdue       = l.DueDate.HasValue && l.DueDate.Value.Date < DateTime.UtcNow.Date && l.OutstandingAmount > 0m
                            ? (DateTime.UtcNow.Date - l.DueDate.Value.Date).Days
                            : 0
                    };
                }).ToList();

                return new APIResponse { Result = "pass", Data = dtos };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] GetVendorLedger error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // PURCHASE ORDER
        // ─────────────────────────────────────────────────────────────────────
        public async Task<APIResponse> GetPurchaseOrders(string companyId, string? vendorId, string? status)
        {
            try
            {
                var q = _db.TblPurchaseOrders.Where(o => o.CompanyId == companyId);
                if (!string.IsNullOrWhiteSpace(vendorId)) q = q.Where(o => o.VendorId == vendorId);
                if (!string.IsNullOrWhiteSpace(status))   q = q.Where(o => o.Status == status);
                var list = await q.AsNoTracking().OrderByDescending(o => o.PoDate).ToListAsync();

                // Get vendor names — pull all vendors for this company, join in C#
                var allVendors = await _db.TblVendors.Where(v => v.CompanyId == companyId)
                    .AsNoTracking().Select(v => new { v.VendorId, v.VendorName }).ToListAsync();
                var vmap = allVendors.ToDictionary(v => v.VendorId, v => v.VendorName,
                    StringComparer.OrdinalIgnoreCase);

                var result = list.Select(o => new PurchaseOrderDto
                {
                    PoNumber        = o.PoNumber,
                    CompanyId       = o.CompanyId,
                    VendorId        = o.VendorId,
                    VendorName      = vmap.TryGetValue(o.VendorId, out var vn) ? vn : o.VendorId,
                    PoDate          = o.PoDate,
                    ExpectedDate    = o.ExpectedDate,
                    Status          = o.Status,
                    ReferenceNo     = o.ReferenceNo,
                    FreightCharges  = o.FreightCharges,
                    OtherCharges    = o.OtherCharges,
                    DiscountAmount  = o.DiscountAmount,
                    Subtotal        = o.Subtotal,
                    CgstAmount      = o.CgstAmount,
                    SgstAmount      = o.SgstAmount,
                    IgstAmount      = o.IgstAmount,
                    TotalGstAmount  = o.TotalGstAmount,
                    GrandTotal      = o.GrandTotal,
                    Remark          = o.Remark,
                    ApprovedBy      = o.ApprovedBy,
                    ApprovedDate    = o.ApprovedDate
                }).ToList();

                return new APIResponse { Result = "pass", Data = result };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] GetPurchaseOrders error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> GetPurchaseOrderById(string poNumber, string companyId)
        {
            try
            {
                var po = await _db.TblPurchaseOrders
                    .Include(o => o.Items)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(o => o.PoNumber == poNumber && o.CompanyId == companyId);
                if (po == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Purchase order not found" };

                var vendor = await _db.TblVendors.AsNoTracking()
                    .FirstOrDefaultAsync(v => v.VendorId == po.VendorId && v.CompanyId == companyId);

                var dto = MapPoToDto(po, vendor?.VendorName);
                return new APIResponse { Result = "pass", Data = dto };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] GetPurchaseOrderById error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> CreatePurchaseOrder(PurchaseOrderDto dto, string createdBy, string ip)
        {
            using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                var poNumber = await UniqueKeyGenerator.GenerateKeyAsync(_db, "PO");
                var entity = new TblPurchaseOrder
                {
                    PoNumber       = poNumber,
                    CompanyId      = dto.CompanyId,
                    VendorId       = dto.VendorId,
                    PoDate         = dto.PoDate,
                    ExpectedDate   = dto.ExpectedDate,
                    Status         = "draft",
                    ReferenceNo    = dto.ReferenceNo,
                    DeliveryAddress = dto.DeliveryAddress,
                    PaymentTerms   = dto.PaymentTerms,
                    ShippingTerms  = dto.ShippingTerms,
                    FreightCharges = dto.FreightCharges,
                    OtherCharges   = dto.OtherCharges,
                    DiscountAmount = dto.DiscountAmount,
                    Subtotal       = dto.Subtotal,
                    CgstAmount     = dto.CgstAmount,
                    SgstAmount     = dto.SgstAmount,
                    IgstAmount     = dto.IgstAmount,
                    TotalGstAmount = dto.TotalGstAmount,
                    GrandTotal     = dto.GrandTotal,
                    AmountInWords  = dto.AmountInWords,
                    Remark         = dto.Remark,
                    CreateBy       = createdBy,
                    CreateDate     = DateTime.UtcNow,
                    CreateIp       = ip
                };

                entity.Items = dto.Items.Select(i => new TblPurchaseOrderItem
                {
                    PoNumber      = poNumber,
                    ProductId     = i.ProductId,
                    ProductName   = i.ProductName,
                    HsnSac        = i.HsnSac,
                    Measurement   = i.Measurement,
                    OrderedQty    = i.OrderedQty,
                    ReceivedQty   = 0m,
                    Rate          = i.Rate,
                    DiscountPct   = i.DiscountPct,
                    DiscountAmt   = i.DiscountAmt,
                    TaxableAmount = i.TaxableAmount,
                    CgstRate      = i.CgstRate,
                    SgstRate      = i.SgstRate,
                    IgstRate      = i.IgstRate,
                    CgstAmount    = i.CgstAmount,
                    SgstAmount    = i.SgstAmount,
                    IgstAmount    = i.IgstAmount,
                    TotalAmount   = i.TotalAmount,
                    Remark        = i.Remark
                }).ToList();

                _db.TblPurchaseOrders.Add(entity);
                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse { Result = "pass", Data = new { poNumber }, ErrorMessage = "Purchase order created" };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError($"[PURCHASE] CreatePurchaseOrder error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> UpdatePurchaseOrder(PurchaseOrderDto dto, string updatedBy, string ip)
        {
            using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                var entity = await _db.TblPurchaseOrders.Include(o => o.Items)
                    .FirstOrDefaultAsync(o => o.PoNumber == dto.PoNumber && o.CompanyId == dto.CompanyId);
                if (entity == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Purchase order not found" };
                if (entity.Status == "cancelled")
                    return new APIResponse { Result = "fail", ErrorMessage = "Cannot edit a cancelled order" };

                entity.VendorId        = dto.VendorId;
                entity.PoDate          = dto.PoDate;
                entity.ExpectedDate    = dto.ExpectedDate;
                entity.ReferenceNo     = dto.ReferenceNo;
                entity.DeliveryAddress = dto.DeliveryAddress;
                entity.PaymentTerms    = dto.PaymentTerms;
                entity.ShippingTerms   = dto.ShippingTerms;
                entity.FreightCharges  = dto.FreightCharges;
                entity.OtherCharges    = dto.OtherCharges;
                entity.DiscountAmount  = dto.DiscountAmount;
                entity.Subtotal        = dto.Subtotal;
                entity.CgstAmount      = dto.CgstAmount;
                entity.SgstAmount      = dto.SgstAmount;
                entity.IgstAmount      = dto.IgstAmount;
                entity.TotalGstAmount  = dto.TotalGstAmount;
                entity.GrandTotal      = dto.GrandTotal;
                entity.AmountInWords   = dto.AmountInWords;
                entity.Remark          = dto.Remark;
                entity.UpdateBy        = updatedBy;
                entity.UpdateDate      = DateTime.UtcNow;
                entity.UpdateIp        = ip;

                // Replace items
                _db.TblPurchaseOrderItems.RemoveRange(entity.Items);
                entity.Items = dto.Items.Select(i => new TblPurchaseOrderItem
                {
                    PoNumber = entity.PoNumber, ProductId = i.ProductId,
                    ProductName = i.ProductName, HsnSac = i.HsnSac, Measurement = i.Measurement,
                    OrderedQty = i.OrderedQty, ReceivedQty = i.ReceivedQty, Rate = i.Rate,
                    DiscountPct = i.DiscountPct, DiscountAmt = i.DiscountAmt,
                    TaxableAmount = i.TaxableAmount, CgstRate = i.CgstRate, SgstRate = i.SgstRate,
                    IgstRate = i.IgstRate, CgstAmount = i.CgstAmount, SgstAmount = i.SgstAmount,
                    IgstAmount = i.IgstAmount, TotalAmount = i.TotalAmount, Remark = i.Remark
                }).ToList();

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse { Result = "pass", ErrorMessage = "Purchase order updated" };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError($"[PURCHASE] UpdatePurchaseOrder error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> CancelPurchaseOrder(string poNumber, string companyId, string updatedBy)
        {
            try
            {
                var entity = await _db.TblPurchaseOrders
                    .FirstOrDefaultAsync(o => o.PoNumber == poNumber && o.CompanyId == companyId);
                if (entity == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Purchase order not found" };

                entity.Status     = "cancelled";
                entity.UpdateBy   = updatedBy;
                entity.UpdateDate = DateTime.UtcNow;
                await _db.SaveChangesAsync();
                return new APIResponse { Result = "pass", ErrorMessage = "Purchase order cancelled" };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] CancelPurchaseOrder error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // PURCHASE INVOICE
        // ─────────────────────────────────────────────────────────────────────
        public async Task<APIResponse> GetPurchaseInvoices(string companyId, string? vendorId, string? status)
        {
            try
            {
                var q = _db.TblPurchaseInvoices.Where(i => i.CompanyId == companyId);
                if (!string.IsNullOrWhiteSpace(vendorId)) q = q.Where(i => i.VendorId == vendorId);
                if (!string.IsNullOrWhiteSpace(status))   q = q.Where(i => i.Status == status);
                var list = await q.AsNoTracking().OrderByDescending(i => i.InvoiceDate).ToListAsync();

                var allVendors = await _db.TblVendors.Where(v => v.CompanyId == companyId)
                    .AsNoTracking().Select(v => new { v.VendorId, v.VendorName }).ToListAsync();
                var vmap = allVendors.ToDictionary(v => v.VendorId, v => v.VendorName, StringComparer.OrdinalIgnoreCase);

                var result = list.Select(i => new PurchaseInvoiceDto
                {
                    PiNumber          = i.PiNumber,
                    CompanyId         = i.CompanyId,
                    VendorId          = i.VendorId,
                    VendorName        = vmap.TryGetValue(i.VendorId, out var vn) ? vn : i.VendorId,
                    PoNumber          = i.PoNumber,
                    VendorInvoiceNo   = i.VendorInvoiceNo,
                    InvoiceDate       = i.InvoiceDate,
                    DueDate           = i.DueDate,
                    Status            = i.Status,
                    FreightCharges    = i.FreightCharges,
                    OtherCharges      = i.OtherCharges,
                    DiscountAmount    = i.DiscountAmount,
                    Subtotal          = i.Subtotal,
                    CgstAmount        = i.CgstAmount,
                    SgstAmount        = i.SgstAmount,
                    IgstAmount        = i.IgstAmount,
                    TotalGstAmount    = i.TotalGstAmount,
                    RoundOff          = i.RoundOff,
                    GrandTotal        = i.GrandTotal,
                    PaidAmount        = i.PaidAmount,
                    OutstandingAmount = i.OutstandingAmount,
                    Remark            = i.Remark
                }).ToList();

                return new APIResponse { Result = "pass", Data = result };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] GetPurchaseInvoices error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> GetPurchaseInvoiceById(string piNumber, string companyId)
        {
            try
            {
                var pi = await _db.TblPurchaseInvoices.Include(i => i.Items)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(i => i.PiNumber == piNumber && i.CompanyId == companyId);
                if (pi == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Purchase invoice not found" };

                var vendor = await _db.TblVendors.AsNoTracking()
                    .FirstOrDefaultAsync(v => v.VendorId == pi.VendorId && v.CompanyId == companyId);

                var dto = MapPiToDto(pi, vendor?.VendorName);
                return new APIResponse { Result = "pass", Data = dto };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] GetPurchaseInvoiceById error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> CreatePurchaseInvoice(PurchaseInvoiceDto dto, string createdBy, string ip)
        {
            using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                if (dto == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Purchase invoice is required." };
                if (string.IsNullOrWhiteSpace(dto.CompanyId))
                    return new APIResponse { Result = "fail", ErrorMessage = "Company is required." };
                if (string.IsNullOrWhiteSpace(dto.VendorId))
                    return new APIResponse { Result = "fail", ErrorMessage = "Vendor is required." };
                if (dto.Items == null || dto.Items.Count == 0)
                    return new APIResponse { Result = "fail", ErrorMessage = "At least one purchase item is required." };

                var poNumber = string.IsNullOrWhiteSpace(dto.PoNumber) ? null : dto.PoNumber.Trim();
                if (poNumber != null && !await _db.TblPurchaseOrders.AsNoTracking()
                    .AnyAsync(order => order.PoNumber == poNumber && order.CompanyId == dto.CompanyId))
                {
                    return new APIResponse { Result = "fail", ErrorMessage = "Selected purchase order was not found for this company." };
                }

                var piNumber = await UniqueKeyGenerator.GenerateKeyAsync(_db, "PI");
                while (await _db.TblPurchaseInvoices.AsNoTracking().AnyAsync(i => i.PiNumber == piNumber))
                    piNumber = await UniqueKeyGenerator.GenerateKeyAsync(_db, "PI");

                var entity = new TblPurchaseInvoice
                {
                    PiNumber          = piNumber,
                    CompanyId         = dto.CompanyId,
                    VendorId          = dto.VendorId,
                    PoNumber          = poNumber,
                    VendorInvoiceNo   = dto.VendorInvoiceNo,
                    InvoiceDate       = dto.InvoiceDate,
                    DueDate           = dto.DueDate,
                    Status            = "pending",
                    FreightCharges    = dto.FreightCharges,
                    OtherCharges      = dto.OtherCharges,
                    DiscountAmount    = dto.DiscountAmount,
                    Subtotal          = dto.Subtotal,
                    CgstAmount        = dto.CgstAmount,
                    SgstAmount        = dto.SgstAmount,
                    IgstAmount        = dto.IgstAmount,
                    TotalGstAmount    = dto.TotalGstAmount,
                    RoundOff          = dto.RoundOff,
                    GrandTotal        = dto.GrandTotal,
                    PaidAmount        = 0m,
                    OutstandingAmount = dto.GrandTotal,
                    AmountInWords     = dto.AmountInWords,
                    SupplyPlace       = dto.SupplyPlace,
                    Remark            = dto.Remark,
                    CreateBy          = createdBy,
                    CreateDate        = DateTime.UtcNow,
                    CreateIp          = ip
                };

                entity.Items = dto.Items.Select(i => new TblPurchaseInvoiceItem
                {
                    PiNumber = piNumber, ProductId = i.ProductId, ProductName = i.ProductName,
                    HsnSac = i.HsnSac, Measurement = i.Measurement, Quantity = i.Quantity,
                    Rate = i.Rate, DiscountPct = i.DiscountPct, DiscountAmt = i.DiscountAmt,
                    TaxableAmount = i.TaxableAmount, CgstRate = i.CgstRate, SgstRate = i.SgstRate,
                    IgstRate = i.IgstRate, CgstAmount = i.CgstAmount, SgstAmount = i.SgstAmount,
                    IgstAmount = i.IgstAmount, TotalAmount = i.TotalAmount, Remark = i.Remark
                }).ToList();

                _db.TblPurchaseInvoices.Add(entity);

                // Ledger entry
                _db.TblPurchaseLedgers.Add(new TblPurchaseLedger
                {
                    CompanyId = dto.CompanyId, VendorId = dto.VendorId,
                    ReferenceType = "PURCHASE_INVOICE", ReferenceNumber = piNumber,
                    ReferenceDate = dto.InvoiceDate, DebitAmount = 0m,
                    CreditAmount = dto.GrandTotal, OutstandingAmount = dto.GrandTotal,
                    DueDate = dto.DueDate, Description = $"Purchase Invoice {piNumber}",
                    IsActive = true, CreateBy = createdBy, CreateDate = DateTime.UtcNow, CreateIp = ip
                });

                // Update stock for each item
                foreach (var item in dto.Items)
                {
                    var product = await _db.TblProducts
                        .FirstOrDefaultAsync(p => p.UniqueKeyID == item.ProductId && p.CompanyId == dto.CompanyId);
                    if (product != null)
                    {
                        var before = product.StockQty ?? 0m;
                        product.StockQty           = before + item.Quantity;
                        product.LastPurchaseRate    = item.Rate;
                        product.LastPurchaseDate    = dto.InvoiceDate;
                        product.PurchaseRate        = item.Rate;
                        product.PurchaseRateDate    = dto.InvoiceDate;

                        _db.TblStockMovements.Add(new TblStockMovement
                        {
                            CompanyId = dto.CompanyId, ProductId = item.ProductId,
                            MovementType = "IN", ReferenceType = "PURCHASE_INVOICE",
                            ReferenceNo = piNumber, Quantity = item.Quantity, Rate = item.Rate,
                            StockBefore = before, StockAfter = product.StockQty,
                            MovementDate = DateTime.UtcNow, CreateBy = createdBy, CreateIp = ip
                        });
                    }
                }

                // Mark PO as received if linked
                if (poNumber != null)
                {
                    var po = await _db.TblPurchaseOrders.FirstOrDefaultAsync(
                        o => o.PoNumber == poNumber && o.CompanyId == dto.CompanyId);
                    if (po != null) { po.Status = "received"; po.UpdateBy = createdBy; po.UpdateDate = DateTime.UtcNow; }
                }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse { Result = "pass", Data = new { piNumber }, ErrorMessage = "Purchase invoice created" };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex,
                    "[PURCHASE] CreatePurchaseInvoice failed. Company={CompanyId}, Vendor={VendorId}, VendorInvoiceNo={VendorInvoiceNo}",
                    dto?.CompanyId, dto?.VendorId, dto?.VendorInvoiceNo);
                var errorMessage = _hostEnvironment.IsDevelopment()
                    ? ex.GetBaseException().Message
                    : "Purchase invoice could not be saved. Please contact support.";
                return new APIResponse { Result = "fail", ErrorMessage = errorMessage };
            }
        }

        public async Task<APIResponse> UpdatePurchaseInvoice(PurchaseInvoiceDto dto, string updatedBy, string ip)
        {
            using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                if (dto == null || string.IsNullOrWhiteSpace(dto.PiNumber))
                    return new APIResponse { Result = "fail", ErrorMessage = "Purchase invoice number is required." };
                if (dto.Items == null || dto.Items.Count == 0)
                    return new APIResponse { Result = "fail", ErrorMessage = "At least one purchase item is required." };

                var entity = await _db.TblPurchaseInvoices
                    .Include(i => i.Items)
                    .FirstOrDefaultAsync(i => i.PiNumber == dto.PiNumber && i.CompanyId == dto.CompanyId);
                if (entity == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Invoice not found" };
                if (entity.Status == "cancelled")
                    return new APIResponse { Result = "fail", ErrorMessage = "Cannot edit a cancelled invoice" };

                var requestedPoNumber = string.IsNullOrWhiteSpace(dto.PoNumber) ? null : dto.PoNumber.Trim();
                if (!string.Equals(entity.PoNumber, requestedPoNumber, StringComparison.OrdinalIgnoreCase))
                    return new APIResponse { Result = "fail", ErrorMessage = "The linked purchase order cannot be changed while editing an invoice." };

                var oldQuantities = entity.Items
                    .GroupBy(item => item.ProductId)
                    .ToDictionary(group => group.Key, group => group.Sum(item => item.Quantity), StringComparer.OrdinalIgnoreCase);
                var newQuantities = dto.Items
                    .GroupBy(item => item.ProductId)
                    .ToDictionary(group => group.Key, group => group.Sum(item => item.Quantity), StringComparer.OrdinalIgnoreCase);
                var allProductIds = oldQuantities.Keys.Union(newQuantities.Keys, StringComparer.OrdinalIgnoreCase).ToList();

                foreach (var productId in allProductIds)
                {
                    var product = await _db.TblProducts.FirstOrDefaultAsync(p =>
                        p.UniqueKeyID == productId && p.CompanyId == dto.CompanyId);
                    if (product == null)
                    {
                        if (newQuantities.ContainsKey(productId))
                            return new APIResponse { Result = "fail", ErrorMessage = $"Product '{productId}' was not found for this company." };
                        continue;
                    }

                    var oldQuantity = oldQuantities.GetValueOrDefault(productId);
                    var newQuantity = newQuantities.GetValueOrDefault(productId);
                    var delta = newQuantity - oldQuantity;
                    if (delta == 0m) continue;

                    var stockBefore = product.StockQty ?? 0m;
                    product.StockQty = stockBefore + delta;
                    var currentLine = dto.Items.FirstOrDefault(item =>
                        string.Equals(item.ProductId, productId, StringComparison.OrdinalIgnoreCase));
                    var previousLine = entity.Items.FirstOrDefault(item =>
                        string.Equals(item.ProductId, productId, StringComparison.OrdinalIgnoreCase));

                    _db.TblStockMovements.Add(new TblStockMovement
                    {
                        CompanyId = dto.CompanyId,
                        ProductId = productId,
                        MovementType = delta > 0m ? "IN" : "OUT",
                        ReferenceType = "PURCHASE_INVOICE_EDIT",
                        ReferenceNo = entity.PiNumber,
                        Quantity = Math.Abs(delta),
                        Rate = currentLine?.Rate ?? previousLine?.Rate,
                        StockBefore = stockBefore,
                        StockAfter = product.StockQty,
                        MovementDate = DateTime.UtcNow,
                        CreateBy = updatedBy,
                        CreateIp = ip
                    });
                }

                entity.VendorId = dto.VendorId;
                entity.VendorInvoiceNo = dto.VendorInvoiceNo;
                entity.InvoiceDate     = dto.InvoiceDate;
                entity.DueDate         = dto.DueDate;
                entity.FreightCharges  = dto.FreightCharges;
                entity.OtherCharges    = dto.OtherCharges;
                entity.DiscountAmount  = dto.DiscountAmount;
                entity.Subtotal        = dto.Subtotal;
                entity.CgstAmount      = dto.CgstAmount;
                entity.SgstAmount      = dto.SgstAmount;
                entity.IgstAmount      = dto.IgstAmount;
                entity.TotalGstAmount  = dto.TotalGstAmount;
                entity.RoundOff        = dto.RoundOff;
                entity.GrandTotal      = dto.GrandTotal;
                entity.OutstandingAmount = Math.Max(0m, dto.GrandTotal - entity.PaidAmount);
                entity.AmountInWords   = dto.AmountInWords;
                entity.SupplyPlace     = dto.SupplyPlace;
                entity.Remark          = dto.Remark;
                entity.Status          = entity.OutstandingAmount <= 0m ? "paid" : entity.PaidAmount > 0m ? "partial" : "pending";
                entity.UpdateBy        = updatedBy;
                entity.UpdateDate      = DateTime.UtcNow;
                entity.UpdateIp        = ip;

                _db.TblPurchaseInvoiceItems.RemoveRange(entity.Items);
                entity.Items = dto.Items.Select(item => new TblPurchaseInvoiceItem
                {
                    PiNumber = entity.PiNumber,
                    ProductId = item.ProductId,
                    ProductName = item.ProductName,
                    HsnSac = item.HsnSac,
                    Measurement = item.Measurement,
                    Quantity = item.Quantity,
                    Rate = item.Rate,
                    DiscountPct = item.DiscountPct,
                    DiscountAmt = item.DiscountAmt,
                    TaxableAmount = item.TaxableAmount,
                    CgstRate = item.CgstRate,
                    SgstRate = item.SgstRate,
                    IgstRate = item.IgstRate,
                    CgstAmount = item.CgstAmount,
                    SgstAmount = item.SgstAmount,
                    IgstAmount = item.IgstAmount,
                    TotalAmount = item.TotalAmount,
                    Remark = item.Remark
                }).ToList();

                var ledger = await _db.TblPurchaseLedgers.FirstOrDefaultAsync(row =>
                    row.CompanyId == entity.CompanyId
                    && row.ReferenceType == "PURCHASE_INVOICE"
                    && row.ReferenceNumber == entity.PiNumber
                    && row.IsActive);
                if (ledger != null)
                {
                    ledger.CreditAmount = dto.GrandTotal;
                    ledger.OutstandingAmount = entity.OutstandingAmount;
                    ledger.ReferenceDate = dto.InvoiceDate;
                    ledger.DueDate = dto.DueDate;
                    ledger.Description = $"Purchase Invoice {entity.PiNumber}";
                }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse { Result = "pass", ErrorMessage = "Purchase invoice updated" };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex, "[PURCHASE] UpdatePurchaseInvoice failed. PiNumber={PiNumber}, CompanyId={CompanyId}", dto?.PiNumber, dto?.CompanyId);
                var errorMessage = _hostEnvironment.IsDevelopment()
                    ? ex.GetBaseException().Message
                    : "Purchase invoice could not be updated. Please contact support.";
                return new APIResponse { Result = "fail", ErrorMessage = errorMessage };
            }
        }

        public async Task<APIResponse> CancelPurchaseInvoice(string piNumber, string companyId, string updatedBy)
        {
            using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                var entity = await _db.TblPurchaseInvoices.Include(i => i.Items)
                    .FirstOrDefaultAsync(i => i.PiNumber == piNumber && i.CompanyId == companyId);
                if (entity == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Invoice not found" };
                if (entity.Status == "cancelled")
                    return new APIResponse { Result = "fail", ErrorMessage = "Already cancelled" };

                entity.Status     = "cancelled";
                entity.OutstandingAmount = 0m;
                entity.UpdateBy   = updatedBy;
                entity.UpdateDate = DateTime.UtcNow;

                // Reverse ledger
                var ledger = await _db.TblPurchaseLedgers
                    .FirstOrDefaultAsync(l => l.ReferenceNumber == piNumber
                        && l.CompanyId == companyId
                        && l.ReferenceType == "PURCHASE_INVOICE");
                if (ledger != null)
                {
                    ledger.IsActive = false;
                    ledger.OutstandingAmount = 0m;
                }

                
                // Reverse stock
                foreach (var item in entity.Items)
                {
                    var product = await _db.TblProducts
                        .FirstOrDefaultAsync(p => p.UniqueKeyID == item.ProductId && p.CompanyId == companyId);

                    if (product != null)
                    {
                        // Handle nullable decimal safely
                        var before = product.StockQty ?? 0m;

                        // Ensure stock never goes negative
                        product.StockQty = Math.Max(0m, before - item.Quantity);

                        _db.TblStockMovements.Add(new TblStockMovement
                        {
                            CompanyId = companyId,
                            ProductId = item.ProductId,
                            MovementType = "OUT",
                            ReferenceType = "PURCHASE_INVOICE_CANCEL",
                            ReferenceNo = piNumber,
                            Quantity = item.Quantity,
                            StockBefore = before,
                            StockAfter = product.StockQty,
                            MovementDate = DateTime.UtcNow,
                            CreateBy = updatedBy
                        });
                    }
                }


                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse { Result = "pass", ErrorMessage = "Invoice cancelled and stock reversed" };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError($"[PURCHASE] CancelPurchaseInvoice error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // PURCHASE PAYMENT
        // ─────────────────────────────────────────────────────────────────────
        public async Task<APIResponse> GetPurchasePayments(string companyId, string? vendorId)
        {
            try
            {
                var q = _db.TblPurchasePayments.Where(p => p.CompanyId == companyId);
                if (!string.IsNullOrWhiteSpace(vendorId)) q = q.Where(p => p.VendorId == vendorId);
                var list = await q.AsNoTracking().OrderByDescending(p => p.PaymentDate).ToListAsync();
                var allocationTotals = await _db.TblPurchasePaymentAllocations
                    .Where(a => a.CompanyId == companyId)
                    .GroupBy(a => a.PaymentId)
                    .Select(g => new { PaymentId = g.Key, Amount = g.Sum(a => a.AllocatedAmount) })
                    .ToDictionaryAsync(a => a.PaymentId, a => a.Amount);

                var allVendors = await _db.TblVendors.Where(v => v.CompanyId == companyId)
                    .AsNoTracking().Select(v => new { v.VendorId, v.VendorName }).ToListAsync();
                var vmap = allVendors.ToDictionary(v => v.VendorId, v => v.VendorName, StringComparer.OrdinalIgnoreCase);

                var result = list.Select(p =>
                {
                    var allocated = allocationTotals.TryGetValue(p.PaymentId, out var amount) ? amount : 0m;
                    return new PurchasePaymentDto
                    {
                        PaymentId    = p.PaymentId,
                        PaymentNo    = p.PaymentNo,
                        CompanyId    = p.CompanyId,
                        VendorId     = p.VendorId,
                        VendorName   = vmap.TryGetValue(p.VendorId, out var vn) ? vn : p.VendorId,
                        PiNumber     = p.PiNumber,
                        PaymentDate  = p.PaymentDate,
                        PaymentMode  = p.PaymentMode,
                        PaymentType  = p.PaymentType,
                        Amount       = p.Amount,
                        BankRef      = p.BankRef,
                        ChequeNo     = p.ChequeNo,
                        ChequeDate   = p.ChequeDate,
                        BankName     = p.BankName,
                        TdsDeducted  = p.TdsDeducted,
                        NetPaid      = p.NetPaid,
                        AllocatedAmount = allocated,
                        AvailableAmount = Math.Max(0m, p.NetPaid - allocated),
                        Notes        = p.Notes,
                        IsReconciled = p.IsReconciled
                    };
                }).ToList();

                return new APIResponse { Result = "pass", Data = result };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] GetPurchasePayments error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> DeletePurchasePayment(long paymentId, string companyId)
        {
            await using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                var payment = await _db.TblPurchasePayments
                    .FirstOrDefaultAsync(p => p.PaymentId == paymentId && p.CompanyId == companyId);
                if (payment == null)
                {
                    await tx.RollbackAsync();
                    return new APIResponse { Result = "fail", ErrorMessage = "Payment not found" };
                }

                if (!string.IsNullOrWhiteSpace(payment.PiNumber))
                {
                    var invoice = await _db.TblPurchaseInvoices
                        .FirstOrDefaultAsync(i => i.PiNumber == payment.PiNumber && i.CompanyId == companyId);
                    if (invoice != null)
                    {
                        invoice.PaidAmount = Math.Max(0m, invoice.PaidAmount - payment.NetPaid);
                        await RefreshPurchaseInvoicePaymentState(invoice, payment.CreateBy, payment.CreateIp);
                    }
                }

                var allocations = await _db.TblPurchasePaymentAllocations
                    .Where(a => a.CompanyId == companyId && a.PaymentId == paymentId)
                    .ToListAsync();
                foreach (var group in allocations.GroupBy(a => a.PiNumber, StringComparer.OrdinalIgnoreCase))
                {
                    var invoice = await _db.TblPurchaseInvoices
                        .FirstOrDefaultAsync(i => i.CompanyId == companyId && i.PiNumber == group.Key);
                    if (invoice == null) continue;
                    invoice.PaidAmount = Math.Max(0m, invoice.PaidAmount - group.Sum(a => a.AllocatedAmount));
                    await RefreshPurchaseInvoicePaymentState(invoice, payment.CreateBy, payment.CreateIp);
                }
                _db.TblPurchasePaymentAllocations.RemoveRange(allocations);

                var ledgerEntries = await _db.TblPurchaseLedgers
                    .Where(l => l.CompanyId == companyId
                        && l.ReferenceType == "PAYMENT"
                        && l.ReferenceNumber == payment.PaymentNo)
                    .ToListAsync();
                _db.TblPurchaseLedgers.RemoveRange(ledgerEntries);
                var cashBankEntries = await _db.TblPurchaseCashBankLedgers
                    .Where(entry => entry.CompanyId == companyId
                        && entry.TransactionType == "PURCHASE_PAYMENT"
                        && entry.ReferenceNumber == payment.PaymentNo)
                    .ToListAsync();
                _db.TblPurchaseCashBankLedgers.RemoveRange(cashBankEntries);
                _db.TblPurchasePayments.Remove(payment);

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse { Result = "pass", ErrorMessage = "Payment deleted" };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError($"[PURCHASE] DeletePurchasePayment error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> CreatePurchasePayment(PurchasePaymentDto dto, string createdBy, string ip)
        {
            using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                if (dto.Amount <= 0m || dto.TdsDeducted < 0m || dto.TdsDeducted > dto.Amount)
                    return new APIResponse { Result = "fail", ErrorMessage = "Payment amount must be positive and TDS cannot exceed the payment amount." };

                var piNumber = string.IsNullOrWhiteSpace(dto.PiNumber) ? null : dto.PiNumber.Trim();
                TblPurchaseInvoice? linkedInvoice = null;
                if (piNumber != null)
                {
                    linkedInvoice = await _db.TblPurchaseInvoices
                        .FirstOrDefaultAsync(i => i.PiNumber == piNumber
                            && i.CompanyId == dto.CompanyId
                            && i.VendorId == dto.VendorId);
                    if (linkedInvoice == null)
                    {
                        await tx.RollbackAsync();
                        return new APIResponse
                        {
                            Result = "fail",
                            ErrorMessage = "The selected invoice does not belong to this vendor and company"
                        };
                    }
                }

                var payNo = await UniqueKeyGenerator.GenerateKeyAsync(_db, "PP");
                var net   = dto.Amount - dto.TdsDeducted;

                _db.TblPurchasePayments.Add(new TblPurchasePayment
                {
                    PaymentNo    = payNo,
                    CompanyId    = dto.CompanyId,
                    VendorId     = dto.VendorId,
                    PiNumber     = piNumber,
                    PaymentDate  = dto.PaymentDate,
                    PaymentMode  = dto.PaymentMode,
                    PaymentType  = piNumber == null ? "advance" : dto.PaymentType,
                    Amount       = dto.Amount,
                    BankRef      = dto.BankRef,
                    ChequeNo     = dto.ChequeNo,
                    ChequeDate   = dto.ChequeDate,
                    BankName     = dto.BankName,
                    TdsDeducted  = dto.TdsDeducted,
                    NetPaid      = net,
                    Notes        = dto.Notes,
                    IsReconciled = false,
                    CreateBy     = createdBy,
                    CreateDate   = DateTime.UtcNow,
                    CreateIp     = ip
                });

                // Ledger entry
                _db.TblPurchaseLedgers.Add(new TblPurchaseLedger
                {
                    CompanyId = dto.CompanyId, VendorId = dto.VendorId,
                    ReferenceType = "PAYMENT", ReferenceNumber = payNo,
                    ReferenceDate = dto.PaymentDate, DebitAmount = net, CreditAmount = 0m,
                    OutstandingAmount = -net, Description = $"Payment {payNo} via {dto.PaymentMode}",
                    IsActive = true, CreateBy = createdBy, CreateDate = DateTime.UtcNow, CreateIp = ip
                });

                _db.TblPurchaseCashBankLedgers.Add(new TblPurchaseCashBankLedger
                {
                    CompanyId = dto.CompanyId,
                    TransactionType = "PURCHASE_PAYMENT",
                    ReferenceNumber = payNo,
                    TransactionDate = dto.PaymentDate,
                    PaymentMode = dto.PaymentMode,
                    BankName = dto.BankName,
                    AccountName = GetCashBankAccountName(dto.PaymentMode, dto.BankName),
                    BankRef = dto.BankRef,
                    DebitAmount = 0m,
                    CreditAmount = net,
                    Description = $"Purchase payment {payNo}",
                    CreateBy = createdBy,
                    CreateDate = DateTime.UtcNow,
                    CreateIp = ip
                });

                // Update invoice outstanding if linked
                if (linkedInvoice != null)
                {
                    linkedInvoice.PaidAmount += net;
                    await RefreshPurchaseInvoicePaymentState(linkedInvoice, createdBy, ip);
                }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse { Result = "pass", Data = new { payNo }, ErrorMessage = "Payment recorded" };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError($"[PURCHASE] CreatePurchasePayment error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> GetPurchaseRefunds(string companyId, string? vendorId)
        {
            try
            {
                var query = _db.TblPurchaseRefunds.Where(refund => refund.CompanyId == companyId);
                if (!string.IsNullOrWhiteSpace(vendorId))
                    query = query.Where(refund => refund.VendorId == vendorId);

                var refunds = await query.AsNoTracking()
                    .OrderByDescending(refund => refund.RefundDate)
                    .ThenByDescending(refund => refund.RefundId)
                    .ToListAsync();
                var vendorIds = refunds.Select(refund => refund.VendorId).Distinct().ToList();
                var vendorNames = await _db.TblVendors
                    .Where(vendor => vendor.CompanyId == companyId && vendorIds.Contains(vendor.VendorId))
                    .AsNoTracking()
                    .ToDictionaryAsync(vendor => vendor.VendorId, vendor => vendor.VendorName);

                var result = refunds.Select(refund => new PurchaseRefundDto
                {
                    RefundId = refund.RefundId,
                    RefundNo = refund.RefundNo,
                    CompanyId = refund.CompanyId,
                    VendorId = refund.VendorId,
                    VendorName = vendorNames.TryGetValue(refund.VendorId, out var name) ? name : refund.VendorId,
                    RefundType = refund.RefundType,
                    PiNumber = refund.PiNumber,
                    ReturnNo = refund.ReturnNo,
                    RefundDate = refund.RefundDate,
                    PaymentMode = refund.PaymentMode,
                    RefundAmount = refund.RefundAmount,
                    BankRef = refund.BankRef,
                    ChequeNo = refund.ChequeNo,
                    ChequeDate = refund.ChequeDate,
                    BankName = refund.BankName,
                    Notes = refund.Notes
                }).ToList();

                return new APIResponse { Result = "pass", Data = result };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PURCHASE] GetPurchaseRefunds failed for company {CompanyId}", companyId);
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> GetPurchaseCashBankLedger(string companyId, string? paymentMode, string? bankName)
        {
            try
            {
                var query = _db.TblPurchaseCashBankLedgers
                    .Where(entry => entry.CompanyId == companyId);
                if (!string.IsNullOrWhiteSpace(paymentMode))
                    query = query.Where(entry => entry.PaymentMode == paymentMode);
                if (!string.IsNullOrWhiteSpace(bankName))
                    query = query.Where(entry => entry.BankName == bankName);

                var entries = await query.AsNoTracking()
                    .OrderByDescending(entry => entry.TransactionDate)
                    .ThenByDescending(entry => entry.LedgerId)
                    .Select(entry => new PurchaseCashBankLedgerDto
                    {
                        LedgerId = entry.LedgerId,
                        TransactionType = entry.TransactionType,
                        ReferenceNumber = entry.ReferenceNumber,
                        TransactionDate = entry.TransactionDate,
                        PaymentMode = entry.PaymentMode,
                        BankName = entry.BankName,
                        AccountName = entry.AccountName,
                        BankRef = entry.BankRef,
                        DebitAmount = entry.DebitAmount,
                        CreditAmount = entry.CreditAmount,
                        Description = entry.Description
                    })
                    .ToListAsync();

                return new APIResponse { Result = "pass", Data = entries };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PURCHASE] GetPurchaseCashBankLedger failed for company {CompanyId}", companyId);
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        private static string GetCashBankAccountName(string paymentMode, string? bankName)
        {
            if (string.Equals(paymentMode, "cash", StringComparison.OrdinalIgnoreCase))
                return "Cash";
            return string.IsNullOrWhiteSpace(bankName) ? paymentMode : bankName.Trim();
        }

        public async Task<APIResponse> CreatePurchaseRefund(PurchaseRefundDto dto, string createdBy, string ip)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            try
            {
                if (dto == null || string.IsNullOrWhiteSpace(dto.CompanyId) || string.IsNullOrWhiteSpace(dto.VendorId))
                    return new APIResponse { Result = "fail", ErrorMessage = "Company and vendor are required." };
                if (dto.RefundDate == default)
                    return new APIResponse { Result = "fail", ErrorMessage = "Refund date is required." };
                if (dto.RefundAmount <= 0m)
                    return new APIResponse { Result = "fail", ErrorMessage = "Refund amount must be greater than zero." };
                if (dto.RefundAmount != decimal.Round(dto.RefundAmount, 2))
                    return new APIResponse { Result = "fail", ErrorMessage = "Refund amount cannot have more than two decimal places." };
                if (string.IsNullOrWhiteSpace(dto.PaymentMode))
                    return new APIResponse { Result = "fail", ErrorMessage = "Refund mode is required." };
                if (!await _db.TblVendors.AnyAsync(vendor =>
                    vendor.CompanyId == dto.CompanyId && vendor.VendorId == dto.VendorId))
                    return new APIResponse { Result = "fail", ErrorMessage = "The selected vendor was not found for this company." };

                var refundType = (dto.RefundType ?? string.Empty).Trim().ToLowerInvariant();
                if (refundType is not ("against_invoice" or "against_debit_note" or "advance"))
                    return new APIResponse { Result = "fail", ErrorMessage = "Select a valid refund type." };

                var piNumber = string.IsNullOrWhiteSpace(dto.PiNumber) ? null : dto.PiNumber.Trim();
                var returnNo = string.IsNullOrWhiteSpace(dto.ReturnNo) ? null : dto.ReturnNo.Trim();
                TblPurchaseInvoice? linkedInvoice = null;
                TblPurchaseReturn? linkedReturn = null;

                if (refundType == "against_invoice")
                {
                    if (piNumber == null || returnNo != null)
                        return new APIResponse { Result = "fail", ErrorMessage = "Select exactly one purchase invoice for this refund." };
                    linkedInvoice = await _db.TblPurchaseInvoices.FirstOrDefaultAsync(invoice =>
                        invoice.CompanyId == dto.CompanyId
                        && invoice.VendorId == dto.VendorId
                        && invoice.PiNumber == piNumber);
                    if (linkedInvoice == null || string.Equals(linkedInvoice.Status, "cancelled", StringComparison.OrdinalIgnoreCase))
                        return new APIResponse { Result = "fail", ErrorMessage = "The selected purchase invoice is unavailable for this vendor." };
                    if (dto.RefundAmount > linkedInvoice.OutstandingAmount)
                        return new APIResponse
                        {
                            Result = "fail",
                            ErrorMessage = $"Refund amount exceeds the invoice outstanding balance of {linkedInvoice.OutstandingAmount:N2}."
                        };
                }
                else if (refundType == "against_debit_note")
                {
                    if (returnNo == null || piNumber != null)
                        return new APIResponse { Result = "fail", ErrorMessage = "Select exactly one purchase debit note for this refund." };
                    linkedReturn = await _db.TblPurchaseReturns.FirstOrDefaultAsync(purchaseReturn =>
                        purchaseReturn.CompanyId == dto.CompanyId
                        && purchaseReturn.VendorId == dto.VendorId
                        && purchaseReturn.ReturnNo == returnNo
                        && purchaseReturn.Status == "approved");
                    if (linkedReturn == null)
                        return new APIResponse { Result = "fail", ErrorMessage = "The selected approved debit note is unavailable for this vendor." };
                    var alreadyRefunded = await _db.TblPurchaseRefunds
                        .Where(refund => refund.CompanyId == dto.CompanyId && refund.ReturnNo == returnNo)
                        .SumAsync(refund => (decimal?)refund.RefundAmount) ?? 0m;
                    var refundableAmount = Math.Max(0m, linkedReturn.GrandTotal - alreadyRefunded);
                    if (dto.RefundAmount > refundableAmount)
                        return new APIResponse
                        {
                            Result = "fail",
                            ErrorMessage = $"Refund amount exceeds the debit note's remaining balance of {refundableAmount:N2}."
                        };
                }
                else if (piNumber != null || returnNo != null)
                {
                    return new APIResponse { Result = "fail", ErrorMessage = "Advance refunds cannot reference an invoice or debit note." };
                }

                var refundNo = await UniqueKeyGenerator.GenerateKeyAsync(_db, "PRF");
                while (await _db.TblPurchaseRefunds.AsNoTracking().AnyAsync(refund => refund.RefundNo == refundNo))
                    refundNo = await UniqueKeyGenerator.GenerateKeyAsync(_db, "PRF");

                var refund = new TblPurchaseRefund
                {
                    RefundNo = refundNo,
                    CompanyId = dto.CompanyId,
                    VendorId = dto.VendorId,
                    RefundType = refundType,
                    PiNumber = piNumber,
                    ReturnNo = returnNo,
                    RefundDate = dto.RefundDate,
                    PaymentMode = dto.PaymentMode.Trim(),
                    RefundAmount = dto.RefundAmount,
                    BankRef = dto.BankRef,
                    ChequeNo = dto.ChequeNo,
                    ChequeDate = dto.ChequeDate,
                    BankName = dto.BankName,
                    Notes = dto.Notes,
                    CreateBy = createdBy,
                    CreateDate = DateTime.UtcNow,
                    CreateIp = ip
                };
                _db.TblPurchaseRefunds.Add(refund);

                _db.TblPurchaseCashBankLedgers.Add(new TblPurchaseCashBankLedger
                {
                    CompanyId = dto.CompanyId,
                    TransactionType = "PURCHASE_REFUND",
                    ReferenceNumber = refundNo,
                    TransactionDate = dto.RefundDate,
                    PaymentMode = dto.PaymentMode.Trim(),
                    BankName = dto.BankName,
                    AccountName = GetCashBankAccountName(dto.PaymentMode, dto.BankName),
                    BankRef = dto.BankRef,
                    DebitAmount = dto.RefundAmount,
                    CreditAmount = 0m,
                    Description = $"Vendor refund {refundNo}",
                    CreateBy = createdBy,
                    CreateDate = DateTime.UtcNow,
                    CreateIp = ip
                });

                _db.TblPurchaseLedgers.Add(new TblPurchaseLedger
                {
                    CompanyId = dto.CompanyId,
                    VendorId = dto.VendorId,
                    ReferenceType = "REFUND",
                    ReferenceNumber = refundNo,
                    ReferenceDate = dto.RefundDate,
                    DebitAmount = dto.RefundAmount,
                    CreditAmount = 0m,
                    OutstandingAmount = -dto.RefundAmount,
                    Description = linkedInvoice != null
                        ? $"Vendor refund {refundNo} against invoice {linkedInvoice.PiNumber} via {dto.PaymentMode}"
                        : linkedReturn != null
                            ? $"Vendor refund {refundNo} against debit note {linkedReturn.ReturnNo} via {dto.PaymentMode}"
                            : $"Vendor advance refund {refundNo} via {dto.PaymentMode}",
                    IsActive = true,
                    CreateBy = createdBy,
                    CreateDate = DateTime.UtcNow,
                    CreateIp = ip
                });

                if (linkedInvoice != null)
                {
                    linkedInvoice.PaidAmount += dto.RefundAmount;
                    await RefreshPurchaseInvoicePaymentState(linkedInvoice, createdBy, ip);
                }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse
                {
                    Result = "pass",
                    Data = new { refundId = refund.RefundId, refundNo, invoiceOutstandingAmount = linkedInvoice?.OutstandingAmount },
                    ErrorMessage = "Vendor refund recorded"
                };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex, "[PURCHASE] CreatePurchaseRefund failed for company {CompanyId}, vendor {VendorId}", dto?.CompanyId, dto?.VendorId);
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> AllocateAdvancePayment(
            long paymentId,
            string companyId,
            PurchasePaymentAllocationRequest request,
            string createdBy,
            string ip)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            try
            {
                if (request?.Allocations == null || request.Allocations.Count == 0)
                    return new APIResponse { Result = "fail", ErrorMessage = "Select at least one invoice and enter an amount" };

                var payment = await _db.TblPurchasePayments
                    .FirstOrDefaultAsync(p => p.PaymentId == paymentId && p.CompanyId == companyId);
                if (payment == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Advance payment not found" };
                if (!string.IsNullOrWhiteSpace(payment.PiNumber)
                    || !string.Equals(payment.PaymentType, "advance", StringComparison.OrdinalIgnoreCase))
                    return new APIResponse { Result = "fail", ErrorMessage = "Only unlinked advance payments can be allocated" };

                if (request.Allocations.Any(a => string.IsNullOrWhiteSpace(a.PiNumber)
                    || a.Amount <= 0m
                    || a.Amount != decimal.Round(a.Amount, 2)))
                    return new APIResponse { Result = "fail", ErrorMessage = "Each allocation must have an invoice and a positive amount with at most two decimal places" };

                var allocations = request.Allocations
                    .Select(a => new PurchasePaymentAllocationItemDto { PiNumber = a.PiNumber.Trim(), Amount = a.Amount })
                    .ToList();
                if (allocations.Select(a => a.PiNumber).Distinct(StringComparer.OrdinalIgnoreCase).Count() != allocations.Count)
                    return new APIResponse { Result = "fail", ErrorMessage = "An invoice can only be selected once per allocation" };

                var existingAllocations = await _db.TblPurchasePaymentAllocations
                    .Where(a => a.CompanyId == companyId && a.PaymentId == paymentId)
                    .ToListAsync();
                var previouslyAllocated = existingAllocations.Sum(a => a.AllocatedAmount);
                var available = Math.Max(0m, payment.NetPaid - previouslyAllocated);
                var requestedTotal = allocations.Sum(a => a.Amount);
                if (requestedTotal > available)
                    return new APIResponse { Result = "fail", ErrorMessage = $"Allocation exceeds the available advance of {available:N2}" };

                var invoices = await _db.TblPurchaseInvoices
                    .Where(i => i.CompanyId == companyId
                        && i.VendorId == payment.VendorId
                        && (i.Status == "pending" || i.Status == "partial"))
                    .ToListAsync();
                var invoiceMap = invoices.ToDictionary(i => i.PiNumber, StringComparer.OrdinalIgnoreCase);

                foreach (var allocation in allocations)
                {
                    if (!invoiceMap.TryGetValue(allocation.PiNumber, out var invoice))
                        return new APIResponse
                        {
                            Result = "fail",
                            ErrorMessage = $"Invoice {allocation.PiNumber} is not an open invoice for this vendor"
                        };
                    if (invoice.OutstandingAmount <= 0m || allocation.Amount > invoice.OutstandingAmount)
                        return new APIResponse
                        {
                            Result = "fail",
                            ErrorMessage = $"Allocation for {allocation.PiNumber} exceeds its outstanding balance of {invoice.OutstandingAmount:N2}"
                        };
                }

                foreach (var allocation in allocations)
                {
                    var invoice = invoiceMap[allocation.PiNumber];
                    invoice.PaidAmount += allocation.Amount;
                    await RefreshPurchaseInvoicePaymentState(invoice, createdBy, ip);
                    var existingAllocation = existingAllocations.FirstOrDefault(a =>
                        string.Equals(a.PiNumber, invoice.PiNumber, StringComparison.OrdinalIgnoreCase));
                    if (existingAllocation != null)
                    {
                        existingAllocation.AllocatedAmount += allocation.Amount;
                    }
                    else
                    {
                        _db.TblPurchasePaymentAllocations.Add(new TblPurchasePaymentAllocation
                        {
                            CompanyId = companyId,
                            PaymentId = payment.PaymentId,
                            PaymentNo = payment.PaymentNo,
                            VendorId = payment.VendorId,
                            PiNumber = invoice.PiNumber,
                            AllocatedAmount = allocation.Amount,
                            CreateDate = DateTime.UtcNow,
                            CreateBy = createdBy,
                            CreateIp = ip
                        });
                    }
                }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse
                {
                    Result = "pass",
                    Data = new
                    {
                        allocatedAmount = requestedTotal,
                        availableAmount = available - requestedTotal
                    },
                    ErrorMessage = "Advance allocated to invoices"
                };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex, "[PURCHASE] AllocateAdvancePayment failed. PaymentId={PaymentId}, CompanyId={CompanyId}", paymentId, companyId);
                return new APIResponse { Result = "fail", ErrorMessage = "Advance allocation failed" };
            }
        }

        private async Task RefreshPurchaseInvoicePaymentState(TblPurchaseInvoice invoice, string? updatedBy, string? ip)
        {
            invoice.OutstandingAmount = Math.Max(0m, invoice.GrandTotal - invoice.PaidAmount);
            invoice.Status = invoice.OutstandingAmount <= 0m ? "paid"
                : invoice.PaidAmount > 0m ? "partial" : "pending";
            invoice.UpdateBy = updatedBy;
            invoice.UpdateDate = DateTime.UtcNow;
            invoice.UpdateIp = ip;

            var invoiceLedger = await _db.TblPurchaseLedgers.FirstOrDefaultAsync(l =>
                l.CompanyId == invoice.CompanyId
                && l.ReferenceType == "PURCHASE_INVOICE"
                && l.ReferenceNumber == invoice.PiNumber
                && l.IsActive);
            if (invoiceLedger != null)
                invoiceLedger.OutstandingAmount = invoice.OutstandingAmount;


            // Canceled return reversals represent the current balance adjustment. Keep them
            // synchronized when a later payment changes the invoice balance.
            var canceledReturnNos = await _db.TblPurchaseReturns
                .Where(row => row.CompanyId == invoice.CompanyId
                    && row.PiNumber == invoice.PiNumber
                    && row.Status == "cancelled")
                .Select(row => row.ReturnNo)
                .ToListAsync();
            if (canceledReturnNos.Count > 0)
            {
                var returnReversals = await _db.TblPurchaseLedgers
                    .Where(row => row.CompanyId == invoice.CompanyId
                        && row.ReferenceType == "RETURN_REVERSAL"
                        && canceledReturnNos.Contains(row.ReferenceNumber)
                        && row.IsActive)
                    .ToListAsync();
                foreach (var reversal in returnReversals)
                    reversal.OutstandingAmount = invoice.OutstandingAmount;
            }        }

        // ─────────────────────────────────────────────────────────────────────
        // PURCHASE RETURN
        // ─────────────────────────────────────────────────────────────────────
        public async Task<APIResponse> GetPurchaseReturns(string companyId, string? vendorId)
        {
            try
            {
                var q = _db.TblPurchaseReturns.Where(r => r.CompanyId == companyId);
                if (!string.IsNullOrWhiteSpace(vendorId)) q = q.Where(r => r.VendorId == vendorId);
                var list = await q.AsNoTracking().OrderByDescending(r => r.ReturnDate).ToListAsync();
                var returnNos = list.Select(r => r.ReturnNo).ToList();
                var items = await _db.TblPurchaseReturnItems
                    .Where(item => returnNos.Contains(item.ReturnNo))
                    .AsNoTracking()
                    .ToListAsync();
                var vendors = await _db.TblVendors
                    .Where(vendor => vendor.CompanyId == companyId)
                    .AsNoTracking()
                    .ToDictionaryAsync(vendor => vendor.VendorId, vendor => vendor.VendorName);
                var invoiceNumbers = list.Where(row => row.PiNumber != null)
                    .Select(row => row.PiNumber!)
                    .Distinct()
                    .ToList();
                var refundedTotals = await _db.TblPurchaseRefunds
                    .Where(refund => refund.CompanyId == companyId && refund.ReturnNo != null
                        && returnNos.Contains(refund.ReturnNo))
                    .AsNoTracking()
                    .GroupBy(refund => refund.ReturnNo!)
                    .Select(group => new { ReturnNo = group.Key, Amount = group.Sum(refund => refund.RefundAmount) })
                    .ToDictionaryAsync(group => group.ReturnNo, group => group.Amount);
                var invoices = await _db.TblPurchaseInvoices
                    .Where(invoice => invoice.CompanyId == companyId && invoiceNumbers.Contains(invoice.PiNumber))
                    .AsNoTracking()
                    .ToDictionaryAsync(invoice => invoice.PiNumber);
                var today = DateTime.UtcNow.Date;

                var result = list.Select(row =>
                {
                    invoices.TryGetValue(row.PiNumber ?? string.Empty, out var invoice);
                    refundedTotals.TryGetValue(row.ReturnNo, out var refundedAmount);
                    var isActiveReturn = string.Equals(row.Status, "pending", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(row.Status, "approved", StringComparison.OrdinalIgnoreCase);
                    var isOverdue = isActiveReturn && invoice != null
                        && invoice.DueDate.Date < today && invoice.OutstandingAmount > 0m;
                    return new PurchaseReturnDto
                    {
                        ReturnNo = row.ReturnNo,
                        CompanyId = row.CompanyId,
                        VendorId = row.VendorId,
                        VendorName = vendors.TryGetValue(row.VendorId, out var vendorName) ? vendorName : row.VendorId,
                        PiNumber = row.PiNumber,
                        ReturnDate = row.ReturnDate,
                        DueDate = invoice?.DueDate,
                        IsOverdue = isOverdue,
                        DaysOverdue = isOverdue ? (today - invoice!.DueDate.Date).Days : 0,
                        Reason = row.Reason,
                        Status = row.Status,
                        Subtotal = row.Subtotal,
                        TotalGstAmount = row.TotalGstAmount,
                        GrandTotal = row.GrandTotal,
                        RefundedAmount = refundedAmount,
                        OutstandingAmount = Math.Max(0m, row.GrandTotal - refundedAmount),
                        CreditNoteNo = row.CreditNoteNo,
                        Remark = row.Remark,
                        Items = items.Where(item => item.ReturnNo == row.ReturnNo)
                            .Select(item => new PurchaseReturnItemDto
                            {
                                ProductId = item.ProductId,
                                ProductName = item.ProductName,
                                Quantity = item.Quantity,
                                Rate = item.Rate,
                                TaxableAmount = item.TaxableAmount,
                                GstRate = item.GstRate,
                                GstAmount = item.GstAmount,
                                TotalAmount = item.TotalAmount
                            }).ToList()
                    };
                }).ToList();

                return new APIResponse { Result = "pass", Data = result };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] GetPurchaseReturns error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> CreatePurchaseReturn(PurchaseReturnDto dto, string createdBy, string ip)
        {
            using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            try
            {
                if (dto == null || string.IsNullOrWhiteSpace(dto.CompanyId)
                    || string.IsNullOrWhiteSpace(dto.VendorId)
                    || string.IsNullOrWhiteSpace(dto.PiNumber))
                    return new APIResponse { Result = "fail", ErrorMessage = "Company, vendor, and invoice are required." };
                if (string.IsNullOrWhiteSpace(dto.Reason) || dto.Reason.Trim().Length > 500)
                    return new APIResponse { Result = "fail", ErrorMessage = "A return reason of at most 500 characters is required." };
                if (dto.ReturnDate == default || dto.ReturnDate.Date > DateTime.UtcNow.Date)
                    return new APIResponse { Result = "fail", ErrorMessage = "Return date must be valid and cannot be in the future." };
                if (dto.Items == null || dto.Items.Count == 0)
                    return new APIResponse { Result = "fail", ErrorMessage = "Select at least one invoice item to return." };

                var vendor = await _db.TblVendors.AsNoTracking()
                    .FirstOrDefaultAsync(row => row.CompanyId == dto.CompanyId && row.VendorId == dto.VendorId);
                if (vendor == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Selected vendor was not found for this company." };

                var invoice = await _db.TblPurchaseInvoices
                    .Include(row => row.Items)
                    .FirstOrDefaultAsync(row => row.CompanyId == dto.CompanyId
                        && row.PiNumber == dto.PiNumber && row.VendorId == dto.VendorId);
                if (invoice == null || string.Equals(invoice.Status, "cancelled", StringComparison.OrdinalIgnoreCase))
                    return new APIResponse { Result = "fail", ErrorMessage = "Selected invoice was not found or has been cancelled." };

                var requestedQuantities = dto.Items
                    .GroupBy(item => item.ProductId?.Trim() ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => group.Sum(item => item.Quantity), StringComparer.OrdinalIgnoreCase);
                if (requestedQuantities.Any(item => string.IsNullOrWhiteSpace(item.Key) || item.Value <= 0m))
                    return new APIResponse { Result = "fail", ErrorMessage = "Return quantities must be greater than zero." };

                var invoiceLines = invoice.Items
                    .GroupBy(item => item.ProductId, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => new
                    {
                        Quantity = group.Sum(item => item.Quantity),
                        Taxable = group.Sum(item => item.TaxableAmount),
                        Gst = group.Sum(item => item.CgstAmount + item.SgstAmount + item.IgstAmount),
                        Name = group.Select(item => item.ProductName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
                    }, StringComparer.OrdinalIgnoreCase);

                var activeReturnNos = await _db.TblPurchaseReturns
                    .Where(row => row.CompanyId == dto.CompanyId && row.PiNumber == dto.PiNumber
                        && (row.Status == "pending" || row.Status == "approved"))
                    .Select(row => row.ReturnNo)
                    .ToListAsync();
                var reservedQuantities = await _db.TblPurchaseReturnItems
                    .Where(item => activeReturnNos.Contains(item.ReturnNo))
                    .GroupBy(item => item.ProductId)
                    .Select(group => new { ProductId = group.Key, Quantity = group.Sum(item => item.Quantity) })
                    .ToDictionaryAsync(row => row.ProductId, row => row.Quantity);

                var returnItems = new List<TblPurchaseReturnItem>();
                foreach (var requested in requestedQuantities)
                {
                    if (!invoiceLines.TryGetValue(requested.Key, out var invoiceLine))
                        return new APIResponse { Result = "fail", ErrorMessage = $"Product {requested.Key} is not on the selected invoice." };

                    var alreadyReserved = reservedQuantities.TryGetValue(requested.Key, out var reserved) ? reserved : 0m;
                    var availableQuantity = invoiceLine.Quantity - alreadyReserved;
                    if (requested.Value > availableQuantity)
                        return new APIResponse
                        {
                            Result = "fail",
                            ErrorMessage = $"Return quantity for {invoiceLine.Name ?? requested.Key} exceeds the remaining invoice quantity ({availableQuantity:0.###})."
                        };

                    var taxablePerUnit = invoiceLine.Quantity > 0m ? invoiceLine.Taxable / invoiceLine.Quantity : 0m;
                    var rate = decimal.Round(taxablePerUnit, 4, MidpointRounding.AwayFromZero);
                    var taxableAmount = decimal.Round(rate * requested.Value, 2, MidpointRounding.AwayFromZero);
                    var gstRate = invoiceLine.Taxable > 0m
                        ? decimal.Round(invoiceLine.Gst / invoiceLine.Taxable * 100m, 2, MidpointRounding.AwayFromZero)
                        : 0m;
                    var gstAmount = decimal.Round(taxableAmount * gstRate / 100m, 2, MidpointRounding.AwayFromZero);
                    var totalAmount = taxableAmount + gstAmount;
                    returnItems.Add(new TblPurchaseReturnItem
                    {
                        ProductId = requested.Key,
                        ProductName = invoiceLine.Name,
                        Quantity = requested.Value,
                        Rate = rate,
                        TaxableAmount = taxableAmount,
                        GstRate = gstRate,
                        GstAmount = gstAmount,
                        TotalAmount = totalAmount
                    });
                }

                var returnNo = await UniqueKeyGenerator.GenerateKeyAsync(_db, "PR");
                while (await _db.TblPurchaseReturns.AsNoTracking().AnyAsync(row => row.ReturnNo == returnNo))
                    returnNo = await UniqueKeyGenerator.GenerateKeyAsync(_db, "PR");
                var subtotal = returnItems.Sum(item => item.TaxableAmount);
                var totalGst = returnItems.Sum(item => item.GstAmount);
                var grandTotal = subtotal + totalGst;
                var entity = new TblPurchaseReturn
                {
                    ReturnNo       = returnNo,
                    CompanyId      = invoice.CompanyId,
                    VendorId       = invoice.VendorId,
                    PiNumber       = invoice.PiNumber,
                    ReturnDate     = dto.ReturnDate.Date,
                    Reason         = dto.Reason.Trim(),
                    Status         = "pending",
                    Subtotal       = subtotal,
                    TotalGstAmount = totalGst,
                    GrandTotal     = grandTotal,
                    Remark         = string.IsNullOrWhiteSpace(dto.Remark) ? null : dto.Remark.Trim(),
                    CreateBy       = createdBy,
                    CreateDate     = DateTime.UtcNow,
                    CreateIp       = ip
                };

                entity.Items = returnItems;
                foreach (var item in entity.Items) item.ReturnNo = returnNo;

                _db.TblPurchaseReturns.Add(entity);
                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse { Result = "pass", Data = new { returnNo }, ErrorMessage = "Purchase return created" };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError($"[PURCHASE] CreatePurchaseReturn error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> ApprovePurchaseReturn(string returnNo, string companyId, string approvedBy, string ip)
        {
            using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            try
            {
                var purchaseReturn = await _db.TblPurchaseReturns
                    .Include(row => row.Items)
                    .FirstOrDefaultAsync(row => row.ReturnNo == returnNo && row.CompanyId == companyId);
                if (purchaseReturn == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Purchase return was not found for this company." };
                if (!string.Equals(purchaseReturn.Status, "pending", StringComparison.OrdinalIgnoreCase))
                    return new APIResponse { Result = "fail", ErrorMessage = "Only pending purchase returns can be approved." };

                var invoice = await _db.TblPurchaseInvoices
                    .FirstOrDefaultAsync(row => row.CompanyId == companyId
                        && row.PiNumber == purchaseReturn.PiNumber
                        && row.VendorId == purchaseReturn.VendorId);
                if (invoice == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "The return's purchase invoice could not be found." };

                var otherReturnNos = await _db.TblPurchaseReturns
                    .Where(row => row.CompanyId == companyId && row.PiNumber == purchaseReturn.PiNumber
                        && row.ReturnNo != purchaseReturn.ReturnNo
                        && (row.Status == "pending" || row.Status == "approved"))
                    .Select(row => row.ReturnNo)
                    .ToListAsync();
                var reservedQuantities = await _db.TblPurchaseReturnItems
                    .Where(item => otherReturnNos.Contains(item.ReturnNo))
                    .GroupBy(item => item.ProductId)
                    .Select(group => new { ProductId = group.Key, Quantity = group.Sum(item => item.Quantity) })
                    .ToDictionaryAsync(row => row.ProductId, row => row.Quantity);

                foreach (var item in purchaseReturn.Items)
                {
                    var invoiceQuantity = await _db.TblPurchaseInvoiceItems
                        .Where(row => row.PiNumber == invoice.PiNumber && row.ProductId == item.ProductId)
                        .SumAsync(row => (decimal?)row.Quantity) ?? 0m;
                    var alreadyReserved = reservedQuantities.TryGetValue(item.ProductId, out var reserved) ? reserved : 0m;
                    if (item.Quantity + alreadyReserved > invoiceQuantity)
                        return new APIResponse { Result = "fail", ErrorMessage = $"Returned quantity for {item.ProductName ?? item.ProductId} exceeds the invoice quantity." };

                    var movementAlreadyApplied = await _db.TblStockMovements.AnyAsync(row =>
                        row.CompanyId == companyId
                        && row.ReferenceType == "PURCHASE_RETURN"
                        && row.ReferenceNo == purchaseReturn.ReturnNo
                        && row.ProductId == item.ProductId);
                    if (movementAlreadyApplied)
                        continue;

                    var product = await _db.TblProducts.FirstOrDefaultAsync(row =>
                        row.CompanyId == companyId && row.UniqueKeyID == item.ProductId);
                    if (product == null)
                        return new APIResponse { Result = "fail", ErrorMessage = $"Product {item.ProductName ?? item.ProductId} could not be found." };
                    var stockBefore = product.StockQty ?? 0m;
                    if (stockBefore < item.Quantity)
                        return new APIResponse { Result = "fail", ErrorMessage = $"Insufficient stock to approve the return for {item.ProductName ?? item.ProductId}." };

                    product.StockQty = stockBefore - item.Quantity;
                    _db.TblStockMovements.Add(new TblStockMovement
                    {
                        CompanyId = companyId,
                        ProductId = item.ProductId,
                        MovementType = "OUT",
                        ReferenceType = "PURCHASE_RETURN",
                        ReferenceNo = purchaseReturn.ReturnNo,
                        Quantity = item.Quantity,
                        Rate = item.Rate,
                        StockBefore = stockBefore,
                        StockAfter = product.StockQty,
                        MovementDate = DateTime.UtcNow,
                        CreateBy = approvedBy,
                        CreateIp = ip
                    });
                }

                invoice.OutstandingAmount = Math.Max(0m, invoice.OutstandingAmount - purchaseReturn.GrandTotal);
                invoice.Status = invoice.OutstandingAmount <= 0m
                    ? "paid"
                    : invoice.PaidAmount > 0m ? "partial" : "pending";
                invoice.UpdateBy = approvedBy;
                invoice.UpdateDate = DateTime.UtcNow;
                invoice.UpdateIp = ip;

                var invoiceLedger = await _db.TblPurchaseLedgers.FirstOrDefaultAsync(row =>
                    row.CompanyId == companyId
                    && row.ReferenceType == "PURCHASE_INVOICE"
                    && row.ReferenceNumber == invoice.PiNumber
                    && row.IsActive);
                if (invoiceLedger != null)
                    invoiceLedger.OutstandingAmount = invoice.OutstandingAmount;

                var existingReturnLedger = await _db.TblPurchaseLedgers.FirstOrDefaultAsync(row =>
                    row.CompanyId == companyId
                    && row.ReferenceType == "RETURN"
                    && row.ReferenceNumber == purchaseReturn.ReturnNo);
                if (existingReturnLedger == null)
                {
                    _db.TblPurchaseLedgers.Add(new TblPurchaseLedger
                    {
                        CompanyId = companyId,
                        VendorId = purchaseReturn.VendorId,
                        ReferenceType = "RETURN",
                        ReferenceNumber = purchaseReturn.ReturnNo,
                        ReferenceDate = purchaseReturn.ReturnDate,
                        DebitAmount = purchaseReturn.GrandTotal,
                        CreditAmount = 0m,
                        OutstandingAmount = invoice.OutstandingAmount,
                        Description = $"Purchase Return {purchaseReturn.ReturnNo}",
                        IsActive = true,
                        CreateBy = approvedBy,
                        CreateDate = DateTime.UtcNow,
                        CreateIp = ip
                    });
                }
                else
                {
                    existingReturnLedger.DebitAmount = purchaseReturn.GrandTotal;
                    existingReturnLedger.OutstandingAmount = invoice.OutstandingAmount;
                    existingReturnLedger.Description = $"Purchase Return {purchaseReturn.ReturnNo}";
                    existingReturnLedger.IsActive = true;
                }

                purchaseReturn.Status = "approved";
                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse
                {
                    Result = "pass",
                    Data = new { returnNo = purchaseReturn.ReturnNo, invoice.OutstandingAmount },
                    ErrorMessage = "Purchase return approved"
                };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex, "[PURCHASE] ApprovePurchaseReturn failed for {ReturnNo}", returnNo);
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> DeletePendingPurchaseReturn(string returnNo, string companyId, string deletedBy, string ip)
        {
            using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            try
            {
                var purchaseReturn = await _db.TblPurchaseReturns
                    .Include(row => row.Items)
                    .FirstOrDefaultAsync(row => row.ReturnNo == returnNo && row.CompanyId == companyId);
                if (purchaseReturn == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Purchase return was not found for this company." };
                if (!string.Equals(purchaseReturn.Status, "pending", StringComparison.OrdinalIgnoreCase))
                    return new APIResponse { Result = "fail", ErrorMessage = "Only pending purchase returns can be deleted." };

                // Older versions applied stock and ledger effects before approval; reverse any such effects.
                var priorStockMovements = await _db.TblStockMovements
                    .Where(row => row.CompanyId == companyId
                        && row.ReferenceType == "PURCHASE_RETURN"
                        && row.ReferenceNo == purchaseReturn.ReturnNo
                        && row.MovementType == "OUT")
                    .GroupBy(row => row.ProductId)
                    .Select(group => new { ProductId = group.Key, Quantity = group.Sum(row => row.Quantity) })
                    .ToListAsync();
                foreach (var movement in priorStockMovements)
                {
                    var product = await _db.TblProducts.FirstOrDefaultAsync(row =>
                        row.CompanyId == companyId && row.UniqueKeyID == movement.ProductId);
                    if (product == null)
                        return new APIResponse { Result = "fail", ErrorMessage = $"Cannot delete return because product {movement.ProductId} was not found." };

                    var stockBefore = product.StockQty ?? 0m;
                    product.StockQty = stockBefore + movement.Quantity;
                    _db.TblStockMovements.Add(new TblStockMovement
                    {
                        CompanyId = companyId,
                        ProductId = movement.ProductId,
                        MovementType = "IN",
                        ReferenceType = "PURCHASE_RETURN_DELETE_REVERSAL",
                        ReferenceNo = purchaseReturn.ReturnNo,
                        Quantity = movement.Quantity,
                        StockBefore = stockBefore,
                        StockAfter = product.StockQty,
                        MovementDate = DateTime.UtcNow,
                        CreateBy = deletedBy,
                        CreateIp = ip
                    });
                }

                var legacyLedger = await _db.TblPurchaseLedgers
                    .Where(row => row.CompanyId == companyId
                        && row.ReferenceType == "RETURN"
                        && row.ReferenceNumber == purchaseReturn.ReturnNo
                        && row.IsActive)
                    .ToListAsync();
                foreach (var ledgerEntry in legacyLedger)
                    ledgerEntry.IsActive = false;

                _db.TblPurchaseReturnItems.RemoveRange(purchaseReturn.Items);
                _db.TblPurchaseReturns.Remove(purchaseReturn);
                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse { Result = "pass", ErrorMessage = "Pending purchase return deleted." };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex, "[PURCHASE] DeletePendingPurchaseReturn failed for {ReturnNo}", returnNo);
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> CancelApprovedPurchaseReturn(string returnNo, string companyId, string cancelledBy, string ip)
        {
            using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            try
            {
                var purchaseReturn = await _db.TblPurchaseReturns
                    .Include(row => row.Items)
                    .FirstOrDefaultAsync(row => row.ReturnNo == returnNo && row.CompanyId == companyId);
                if (purchaseReturn == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Purchase return was not found for this company." };
                if (!string.Equals(purchaseReturn.Status, "approved", StringComparison.OrdinalIgnoreCase))
                    return new APIResponse { Result = "fail", ErrorMessage = "Only approved purchase returns can be cancelled." };

                var invoice = await _db.TblPurchaseInvoices
                    .FirstOrDefaultAsync(row => row.CompanyId == companyId
                        && row.PiNumber == purchaseReturn.PiNumber
                        && row.VendorId == purchaseReturn.VendorId);
                if (invoice == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "The return's purchase invoice could not be found." };

                foreach (var item in purchaseReturn.Items)
                {
                    var product = await _db.TblProducts.FirstOrDefaultAsync(row =>
                        row.CompanyId == companyId && row.UniqueKeyID == item.ProductId);
                    if (product == null)
                        return new APIResponse { Result = "fail", ErrorMessage = $"Cannot cancel return because product {item.ProductName ?? item.ProductId} was not found." };

                    var stockBefore = product.StockQty ?? 0m;
                    product.StockQty = stockBefore + item.Quantity;
                    _db.TblStockMovements.Add(new TblStockMovement
                    {
                        CompanyId = companyId,
                        ProductId = item.ProductId,
                        MovementType = "IN",
                        ReferenceType = "PURCHASE_RETURN_REVERSAL",
                        ReferenceNo = purchaseReturn.ReturnNo,
                        Quantity = item.Quantity,
                        Rate = item.Rate,
                        StockBefore = stockBefore,
                        StockAfter = product.StockQty,
                        MovementDate = DateTime.UtcNow,
                        CreateBy = cancelledBy,
                        CreateIp = ip
                    });
                }

                purchaseReturn.Status = "cancelled";
                var otherApprovedReturnTotal = await _db.TblPurchaseReturns
                    .Where(row => row.CompanyId == companyId
                        && row.PiNumber == invoice.PiNumber
                        && row.ReturnNo != purchaseReturn.ReturnNo
                        && row.Status == "approved")
                    .SumAsync(row => (decimal?)row.GrandTotal) ?? 0m;
                invoice.OutstandingAmount = Math.Max(0m, invoice.GrandTotal - invoice.PaidAmount - otherApprovedReturnTotal);
                invoice.Status = invoice.OutstandingAmount <= 0m
                    ? "paid"
                    : invoice.PaidAmount > 0m ? "partial" : "pending";
                invoice.UpdateBy = cancelledBy;
                invoice.UpdateDate = DateTime.UtcNow;
                invoice.UpdateIp = ip;

                var invoiceLedger = await _db.TblPurchaseLedgers.FirstOrDefaultAsync(row =>
                    row.CompanyId == companyId
                    && row.ReferenceType == "PURCHASE_INVOICE"
                    && row.ReferenceNumber == invoice.PiNumber
                    && row.IsActive);
                if (invoiceLedger != null)
                    invoiceLedger.OutstandingAmount = invoice.OutstandingAmount;

                var existingReversal = await _db.TblPurchaseLedgers.FirstOrDefaultAsync(row =>
                    row.CompanyId == companyId
                    && row.ReferenceType == "RETURN_REVERSAL"
                    && row.ReferenceNumber == purchaseReturn.ReturnNo
                    && row.IsActive);
                if (existingReversal == null)
                {
                    _db.TblPurchaseLedgers.Add(new TblPurchaseLedger
                    {
                        CompanyId = companyId,
                        VendorId = purchaseReturn.VendorId,
                        ReferenceType = "RETURN_REVERSAL",
                        ReferenceNumber = purchaseReturn.ReturnNo,
                        ReferenceDate = DateTime.UtcNow,
                        DebitAmount = 0m,
                        CreditAmount = purchaseReturn.GrandTotal,
                        OutstandingAmount = invoice.OutstandingAmount,
                        Description = $"Cancellation reversal for Purchase Return {purchaseReturn.ReturnNo}",
                        IsActive = true,
                        CreateBy = cancelledBy,
                        CreateDate = DateTime.UtcNow,
                        CreateIp = ip
                    });
                }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse
                {
                    Result = "pass",
                    Data = new { returnNo = purchaseReturn.ReturnNo, invoice.OutstandingAmount },
                    ErrorMessage = "Approved purchase return cancelled and reversed."
                };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex, "[PURCHASE] CancelApprovedPurchaseReturn failed for {ReturnNo}", returnNo);
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // REPORTS
        // ─────────────────────────────────────────────────────────────────────
        public async Task<APIResponse> GetPurchaseRegister(string companyId, DateTime from, DateTime to)
        {
            try
            {
                var startDate = from.Date;
                var endExclusive = to.Date.AddDays(1);
                var invoices = await _db.TblPurchaseInvoices
                    .Where(invoice => invoice.CompanyId == companyId &&
                                      invoice.InvoiceDate >= startDate && invoice.InvoiceDate < endExclusive)
                    .AsNoTracking()
                    .OrderByDescending(invoice => invoice.InvoiceDate)
                    .ThenByDescending(invoice => invoice.PiNumber)
                    .ToListAsync();

                var vendorIds = invoices.Select(invoice => invoice.VendorId).Distinct().ToList();
                var vendorNames = await _db.TblVendors
                    .Where(vendor => vendor.CompanyId == companyId && vendorIds.Contains(vendor.VendorId))
                    .AsNoTracking()
                    .Select(vendor => new { vendor.VendorId, vendor.VendorName })
                    .ToDictionaryAsync(vendor => vendor.VendorId, vendor => vendor.VendorName);

                var rows = invoices.Select(invoice => new PurchaseRegisterRowDto
                {
                    PiNumber = invoice.PiNumber,
                    InvoiceDate = invoice.InvoiceDate,
                    VendorName = vendorNames.TryGetValue(invoice.VendorId, out var vendorName)
                        ? vendorName
                        : invoice.VendorId,
                    Subtotal = invoice.Subtotal,
                    TotalGstAmount = invoice.TotalGstAmount,
                    GrandTotal = invoice.GrandTotal,
                    PaidAmount = invoice.PaidAmount,
                    OutstandingAmount = invoice.OutstandingAmount,
                    Status = invoice.Status
                }).ToList();

                return new APIResponse { Result = "pass", Data = rows };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PURCHASE-REPORT] GetPurchaseRegister failed for company {CompanyId}", companyId);
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> GetVendorOutstanding(string companyId)
        {
            try
            {
                var invoices = await _db.TblPurchaseInvoices
                    .Where(invoice => invoice.CompanyId == companyId && invoice.Status.ToLower() != "cancelled")
                    .AsNoTracking()
                    .ToListAsync();
                var vendorIds = invoices.Select(invoice => invoice.VendorId).Distinct().ToList();
                var vendors = await _db.TblVendors
                    .Where(vendor => vendor.CompanyId == companyId && vendorIds.Contains(vendor.VendorId))
                    .AsNoTracking()
                    .ToDictionaryAsync(vendor => vendor.VendorId);
                var today = DateTime.UtcNow.Date;

                var rows = invoices
                    .GroupBy(invoice => invoice.VendorId)
                    .Select(group =>
                    {
                        var openInvoices = group.Where(invoice => invoice.OutstandingAmount > 0m).ToList();
                        var overdueInvoices = openInvoices
                            .Where(invoice => invoice.DueDate.Date < today)
                            .ToList();
                        vendors.TryGetValue(group.Key, out var vendor);
                        return new VendorOutstandingDto
                        {
                            VendorId = group.Key,
                            VendorName = vendor?.VendorName ?? group.Key,
                            Gstin = vendor?.Gstin,
                            TotalPurchased = group.Sum(invoice => invoice.GrandTotal),
                            TotalPaid = group.Sum(invoice => invoice.PaidAmount),
                            OutstandingAmount = openInvoices.Sum(invoice => invoice.OutstandingAmount),
                            OverdueAmount = overdueInvoices.Sum(invoice => invoice.OutstandingAmount),
                            OverdueInvoices = overdueInvoices.Count,
                            OldestDueDate = overdueInvoices.Count > 0
                                ? overdueInvoices.Min(invoice => (DateTime?)invoice.DueDate)
                                : null
                        };
                    })
                    .Where(row => row.OutstandingAmount > 0m)
                    .OrderBy(row => row.VendorName)
                    .ToList();

                return new APIResponse { Result = "pass", Data = rows };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PURCHASE-REPORT] GetVendorOutstanding failed for company {CompanyId}", companyId);
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> GetPurchaseStockSummary(string companyId)
        {
            try
            {
                var products = await _db.TblProducts
                    .Where(product => product.CompanyId == companyId)
                    .AsNoTracking()
                    .ToListAsync();
                var rows = products.Select(product =>
                {
                    var stockQty = product.StockQty ?? 0m;
                    var reorderLevel = product.ReorderLevel ?? 0m;
                    return new PurchaseStockSummaryDto
                    {
                        ProductId = product.UniqueKeyID,
                        ProductName = product.ProductName,
                        StockQty = stockQty,
                        MinStockQty = product.MinStockQty ?? 0m,
                        ReorderLevel = reorderLevel,
                        LastPurchaseRate = product.LastPurchaseRate,
                        LastPurchaseDate = product.LastPurchaseDate,
                        IsBelowReorder = reorderLevel > 0m && stockQty <= reorderLevel,
                        IsOutOfStock = stockQty <= 0m
                    };
                }).OrderBy(row => row.ProductName).ToList();

                return new APIResponse { Result = "pass", Data = rows };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PURCHASE-REPORT] GetPurchaseStockSummary failed for company {CompanyId}", companyId);
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // Private mappers
        // ─────────────────────────────────────────────────────────────────────
        private static VendorDto MapToDto(TblVendor v) => new VendorDto
        {
            VendorId = v.VendorId, CompanyId = v.CompanyId, VendorName = v.VendorName,
            ContactPerson = v.ContactPerson, Email = v.Email, Phone = v.Phone, Mobile = v.Mobile,
            Address = v.Address, City = v.City, StateName = v.StateName, StateCode = v.StateCode,
            CountryName = v.CountryName, Pincode = v.Pincode, Gstin = v.Gstin, Pan = v.Pan,
            PaymentTermsDays = v.PaymentTermsDays, BankName = v.BankName,
            BankAccountNo = v.BankAccountNo, BankIfsc = v.BankIfsc,
            OpeningBalance = v.OpeningBalance, CreditLimit = v.CreditLimit,
            Rating = v.Rating, IsActive = v.IsActive, Notes = v.Notes
        };

        private static PurchaseOrderDto MapPoToDto(TblPurchaseOrder po, string? vendorName) => new PurchaseOrderDto
        {
            PoNumber = po.PoNumber, CompanyId = po.CompanyId, VendorId = po.VendorId,
            VendorName = vendorName, PoDate = po.PoDate, ExpectedDate = po.ExpectedDate,
            Status = po.Status, ReferenceNo = po.ReferenceNo, DeliveryAddress = po.DeliveryAddress,
            PaymentTerms = po.PaymentTerms, ShippingTerms = po.ShippingTerms,
            FreightCharges = po.FreightCharges, OtherCharges = po.OtherCharges,
            DiscountAmount = po.DiscountAmount, Subtotal = po.Subtotal,
            CgstAmount = po.CgstAmount, SgstAmount = po.SgstAmount, IgstAmount = po.IgstAmount,
            TotalGstAmount = po.TotalGstAmount, GrandTotal = po.GrandTotal,
            AmountInWords = po.AmountInWords, Remark = po.Remark,
            ApprovedBy = po.ApprovedBy, ApprovedDate = po.ApprovedDate,
            Items = po.Items.Select(i => new PurchaseOrderItemDto
            {
                RecId = i.RecId, ProductId = i.ProductId, ProductName = i.ProductName,
                HsnSac = i.HsnSac, Measurement = i.Measurement, OrderedQty = i.OrderedQty,
                ReceivedQty = i.ReceivedQty, Rate = i.Rate, DiscountPct = i.DiscountPct,
                DiscountAmt = i.DiscountAmt, TaxableAmount = i.TaxableAmount,
                CgstRate = i.CgstRate, SgstRate = i.SgstRate, IgstRate = i.IgstRate,
                CgstAmount = i.CgstAmount, SgstAmount = i.SgstAmount, IgstAmount = i.IgstAmount,
                TotalAmount = i.TotalAmount, Remark = i.Remark
            }).ToList()
        };

        private static PurchaseInvoiceDto MapPiToDto(TblPurchaseInvoice pi, string? vendorName) => new PurchaseInvoiceDto
        {
            PiNumber = pi.PiNumber, CompanyId = pi.CompanyId, VendorId = pi.VendorId,
            VendorName = vendorName, PoNumber = pi.PoNumber, VendorInvoiceNo = pi.VendorInvoiceNo,
            InvoiceDate = pi.InvoiceDate, DueDate = pi.DueDate, Status = pi.Status,
            FreightCharges = pi.FreightCharges, OtherCharges = pi.OtherCharges,
            DiscountAmount = pi.DiscountAmount, Subtotal = pi.Subtotal,
            CgstAmount = pi.CgstAmount, SgstAmount = pi.SgstAmount, IgstAmount = pi.IgstAmount,
            TotalGstAmount = pi.TotalGstAmount, RoundOff = pi.RoundOff, GrandTotal = pi.GrandTotal,
            PaidAmount = pi.PaidAmount, OutstandingAmount = pi.OutstandingAmount,
            AmountInWords = pi.AmountInWords, SupplyPlace = pi.SupplyPlace, Remark = pi.Remark,
            Items = pi.Items.Select(i => new PurchaseInvoiceItemDto
            {
                RecId = i.RecId, ProductId = i.ProductId, ProductName = i.ProductName,
                HsnSac = i.HsnSac, Measurement = i.Measurement, Quantity = i.Quantity,
                Rate = i.Rate, DiscountPct = i.DiscountPct, DiscountAmt = i.DiscountAmt,
                TaxableAmount = i.TaxableAmount, CgstRate = i.CgstRate, SgstRate = i.SgstRate,
                IgstRate = i.IgstRate, CgstAmount = i.CgstAmount, SgstAmount = i.SgstAmount,
                IgstAmount = i.IgstAmount, TotalAmount = i.TotalAmount, Remark = i.Remark
            }).ToList()
        };
    }
}
