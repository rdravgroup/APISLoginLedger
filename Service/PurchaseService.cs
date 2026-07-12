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

        public PurchaseService(StoreAppContext db, ILogger<PurchaseService> logger)
        {
            _db     = db;
            _logger = logger;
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
                        g => g.Sum(l => l.OutstandingAmount),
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
                var outstanding = ledgerRows.Sum(l => l.OutstandingAmount);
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

                var dtos = rows.Select(l => new PurchaseLedgerDto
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
                    Description       = l.Description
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
                var piNumber = await UniqueKeyGenerator.GenerateKeyAsync(_db, "PI");
                var entity = new TblPurchaseInvoice
                {
                    PiNumber          = piNumber,
                    CompanyId         = dto.CompanyId,
                    VendorId          = dto.VendorId,
                    PoNumber          = dto.PoNumber,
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
                        var before = product.StockQty;
                        product.StockQty           += item.Quantity;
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
                if (!string.IsNullOrWhiteSpace(dto.PoNumber))
                {
                    var po = await _db.TblPurchaseOrders.FirstOrDefaultAsync(
                        o => o.PoNumber == dto.PoNumber && o.CompanyId == dto.CompanyId);
                    if (po != null) { po.Status = "received"; po.UpdateBy = createdBy; po.UpdateDate = DateTime.UtcNow; }
                }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return new APIResponse { Result = "pass", Data = new { piNumber }, ErrorMessage = "Purchase invoice created" };
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError($"[PURCHASE] CreatePurchaseInvoice error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> UpdatePurchaseInvoice(PurchaseInvoiceDto dto, string updatedBy, string ip)
        {
            try
            {
                var entity = await _db.TblPurchaseInvoices
                    .FirstOrDefaultAsync(i => i.PiNumber == dto.PiNumber && i.CompanyId == dto.CompanyId);
                if (entity == null)
                    return new APIResponse { Result = "fail", ErrorMessage = "Invoice not found" };
                if (entity.Status == "cancelled")
                    return new APIResponse { Result = "fail", ErrorMessage = "Cannot edit a cancelled invoice" };

                entity.VendorInvoiceNo = dto.VendorInvoiceNo;
                entity.InvoiceDate     = dto.InvoiceDate;
                entity.DueDate         = dto.DueDate;
                entity.SupplyPlace     = dto.SupplyPlace;
                entity.Remark          = dto.Remark;
                entity.UpdateBy        = updatedBy;
                entity.UpdateDate      = DateTime.UtcNow;
                entity.UpdateIp        = ip;

                await _db.SaveChangesAsync();
                return new APIResponse { Result = "pass", ErrorMessage = "Purchase invoice updated" };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] UpdatePurchaseInvoice error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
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
                entity.UpdateBy   = updatedBy;
                entity.UpdateDate = DateTime.UtcNow;

                // Reverse ledger
                var ledger = await _db.TblPurchaseLedgers
                    .FirstOrDefaultAsync(l => l.ReferenceNumber == piNumber && l.CompanyId == companyId);
                if (ledger != null) ledger.IsActive = false;

                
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

                var allVendors = await _db.TblVendors.Where(v => v.CompanyId == companyId)
                    .AsNoTracking().Select(v => new { v.VendorId, v.VendorName }).ToListAsync();
                var vmap = allVendors.ToDictionary(v => v.VendorId, v => v.VendorName, StringComparer.OrdinalIgnoreCase);

                var result = list.Select(p => new PurchasePaymentDto
                {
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
                    Notes        = p.Notes,
                    IsReconciled = p.IsReconciled
                }).ToList();

                return new APIResponse { Result = "pass", Data = result };
            }
            catch (Exception ex)
            {
                _logger.LogError($"[PURCHASE] GetPurchasePayments error: {ex.Message}");
                return new APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<APIResponse> CreatePurchasePayment(PurchasePaymentDto dto, string createdBy, string ip)
        {
            using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                var payNo = await UniqueKeyGenerator.GenerateKeyAsync(_db, "PP");
                var net   = dto.Amount - dto.TdsDeducted;

                _db.TblPurchasePayments.Add(new TblPurchasePayment
                {
                    PaymentNo    = payNo,
                    CompanyId    = dto.CompanyId,
                    VendorId     = dto.VendorId,
                    PiNumber     = dto.PiNumber,
                    PaymentDate  = dto.PaymentDate,
                    PaymentMode  = dto.PaymentMode,
                    PaymentType  = dto.PaymentType,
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

                // Update invoice outstanding if linked
                if (!string.IsNullOrWhiteSpace(dto.PiNumber))
                {
                    var inv = await _db.TblPurchaseInvoices
                        .FirstOrDefaultAsync(i => i.PiNumber == dto.PiNumber && i.CompanyId == dto.CompanyId);
                    if (inv != null)
                    {
                        inv.PaidAmount        += net;
                        inv.OutstandingAmount  = Math.Max(0, inv.GrandTotal - inv.PaidAmount);
                        inv.Status             = inv.OutstandingAmount <= 0 ? "paid" : "partial";
                        inv.UpdateBy           = createdBy;
                        inv.UpdateDate         = DateTime.UtcNow;
                    }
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

                var allVendors = await _db.TblVendors.Where(v => v.CompanyId == companyId)
                    .AsNoTracking().Select(v => new { v.VendorId, v.VendorName }).ToListAsync();
                var vmap = allVendors.ToDictionary(v => v.VendorId, v => v.VendorName, StringComparer.OrdinalIgnoreCase);

                var result = list.Select(r => new PurchaseReturnDto
                {
                    ReturnNo       = r.ReturnNo,
                    CompanyId      = r.CompanyId,
                    VendorId       = r.VendorId,
                    PiNumber       = r.PiNumber,
                    ReturnDate     = r.ReturnDate,
                    Reason         = r.Reason,
                    Status         = r.Status,
                    Subtotal       = r.Subtotal,
                    TotalGstAmount = r.TotalGstAmount,
                    GrandTotal     = r.GrandTotal,
                    CreditNoteNo   = r.CreditNoteNo,
                    Remark         = r.Remark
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
            using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                var returnNo = await UniqueKeyGenerator.GenerateKeyAsync(_db, "PR");
                var entity = new TblPurchaseReturn
                {
                    ReturnNo       = returnNo,
                    CompanyId      = dto.CompanyId,
                    VendorId       = dto.VendorId,
                    PiNumber       = dto.PiNumber,
                    ReturnDate     = dto.ReturnDate,
                    Reason         = dto.Reason,
                    Status         = "pending",
                    Subtotal       = dto.Subtotal,
                    TotalGstAmount = dto.TotalGstAmount,
                    GrandTotal     = dto.GrandTotal,
                    Remark         = dto.Remark,
                    CreateBy       = createdBy,
                    CreateDate     = DateTime.UtcNow,
                    CreateIp       = ip
                };

                entity.Items = dto.Items.Select(i => new TblPurchaseReturnItem
                {
                    ReturnNo = returnNo, ProductId = i.ProductId, ProductName = i.ProductName,
                    Quantity = i.Quantity, Rate = i.Rate, TaxableAmount = i.TaxableAmount,
                    GstRate = i.GstRate, GstAmount = i.GstAmount, TotalAmount = i.TotalAmount
                }).ToList();

                _db.TblPurchaseReturns.Add(entity);

                // Ledger entry
                _db.TblPurchaseLedgers.Add(new TblPurchaseLedger
                {
                    CompanyId = dto.CompanyId, VendorId = dto.VendorId,
                    ReferenceType = "RETURN", ReferenceNumber = returnNo,
                    ReferenceDate = dto.ReturnDate, DebitAmount = dto.GrandTotal, CreditAmount = 0m,
                    OutstandingAmount = -dto.GrandTotal, Description = $"Purchase Return {returnNo}",
                    IsActive = true, CreateBy = createdBy, CreateDate = DateTime.UtcNow
                });

                // Reverse stock
                //foreach (var item in dto.Items)
                //{
                //    var product = await _db.TblProducts
                //        .FirstOrDefaultAsync(p => p.UniqueKeyID == item.ProductId && p.CompanyId == dto.CompanyId);
                //    if (product != null)
                //    {
                //        var before = product.StockQty;
                //        product.StockQty = Math.Max(0, product.StockQty-item.Quantity);
                //        _db.TblStockMovements.Add(new TblStockMovement
                //        {
                //            CompanyId = dto.CompanyId, ProductId = item.ProductId,
                //            MovementType = "OUT", ReferenceType = "PURCHASE_RETURN",
                //            ReferenceNo = returnNo, Quantity = item.Quantity,
                //            StockBefore = before, StockAfter = product.StockQty,
                //            MovementDate = DateTime.UtcNow, CreateBy = createdBy, CreateIp = ip
                //        });
                //    }
                //}

                foreach (var item in dto.Items)
                {
                    var product = await _db.TblProducts
                        .FirstOrDefaultAsync(p => p.UniqueKeyID == item.ProductId && p.CompanyId == dto.CompanyId);

                    if (product != null)
                    {
                        // Handle nullable decimal safely
                        var before = product.StockQty ?? 0m;

                        // Ensure stock never goes negative
                        product.StockQty = Math.Max(0m, before - item.Quantity);

                        _db.TblStockMovements.Add(new TblStockMovement
                        {
                            CompanyId = dto.CompanyId,
                            ProductId = item.ProductId,
                            MovementType = "OUT",
                            ReferenceType = "PURCHASE_RETURN",
                            ReferenceNo = returnNo,
                            Quantity = item.Quantity,
                            StockBefore = before,
                            StockAfter = product.StockQty,
                            MovementDate = DateTime.UtcNow,
                            CreateBy = createdBy,
                            CreateIp = ip
                        });
                    }
                }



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
