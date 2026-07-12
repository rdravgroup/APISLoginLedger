using AutoMapper;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Models;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Repos.Models.InvoiceListWithItems;
using store_app_apis.Modal;
using store_app_apis.Helper; // ✅ Ensure this is included


namespace store_app_apis.Container
{
    //https://www.youtube.com/watch?v=t_dSvSZ0f1A

    public class InvoiceContainer : IInvoiceContainer
    {
        private readonly Repos.StoreAppContext _DBContext;
        private readonly IMapper mapper;
        private readonly ILogger<InvoiceContainer> _logger;
        public InvoiceContainer(Repos.StoreAppContext dBContext, IMapper mapper, ILogger<InvoiceContainer> _logger)
        {
            this._DBContext = dBContext;
            this.mapper = mapper;
            this._logger = _logger;
        }


        public async Task<bool> IsCompanySubscriptionActive(string? companyId)
        {
            if (string.IsNullOrWhiteSpace(companyId)) return false;

            var subscription = await (
                from p in _DBContext.CompanySubscriptionStatuses // mapped to your view
                where p.CompanyId == companyId
                select p
            ).FirstOrDefaultAsync();

            return subscription != null && subscription.SubscriptionStatus == "Active";
        }

        public async Task<List<InvoiceFlatDto>> GetAllInvoicesWithCompanyCustomer(string? companyId, bool isSuperAdmin = false)
        {
            using var perfTracker = LogHelper.TrackPerformance(_logger, "GetAllInvoicesWithCompanyCustomer");
            
            try
            {
                LogHelper.LogDbOperation(_logger, "SELECT", "tbl_Invoice JOIN tbl_company JOIN tbl_customer");
                
                var query = (
                    from a in _DBContext.TblInvoicesHeaders.AsNoTracking()
                    join b in _DBContext.TblCompaniesImproved on a.CompanyId equals b.CompanyId
                    join c in _DBContext.TblCustomers on a.CustomerId equals c.UniqueKeyID
                    where a.IsInactive == false // Only active invoices
                    select new InvoiceFlatDto
                    {
                        // Company
                        CoName = b.Name,
                        CoAddr = b.AddressDetails,
                        CoGST = b.GstNumber,
                        CntryCode = b.CountryCode,
                        CntryName = b.CountryName,
                        StCode = b.StateCode,
                        StName = b.StateName,
                        AccNum = b.AccountNumber,
                        IFSC = b.Ifsc,
                        AccAddr = b.AccountAddress,
                        CoEmail = b.EmailId,
                        CoMob = b.MobileNo,
                        CoAltMob = b.AlternateMobile,
                        CoStatus = b.Status,

                        // Customer
                        CuName = c.Name,
                        CuEmail = c.Email,
                        CuPhone = c.Phone,
                        CuStatus = c.IsActive,
                        CuAddr = c.AddressDetails,
                        CuCntryCode = c.CountryCode,
                        CuCntryName = c.CountryName,
                        CuStCode = c.StateCode,
                        CuStName = c.StateName,
                        CuMob = c.MobileNo,
                        CuAltMob = c.AlternateMobile,

                        // Invoice
                        InvYear = a.InvoiceYear,
                        InvNum = a.DisplayInvNumber,
                        InvoiceNumber = a.InvoiceNumber,
                        InvDate = a.InvoiceDate,
                        CoID = a.CompanyId,
                        CuID = a.CustomerId,
                        Dest = a.Destination,
                        DispThrough = a.DispatchedThrough,
                        DelNote = a.DeliveryNote,
                        Remark = a.Remark,
                        TotalAmt = a.TotalAmount,

                        // Approve / Lock — NEW
                        IsApproved = a.IsApproved,
                        ApprovedBy = a.ApprovedBy,
                        ApprovedDate = a.ApprovedDate,
                        IsLocked = a.IsLocked,
                        LockedBy = a.LockedBy,
                        LockedDate = a.LockedDate,
                        LockReason = a.LockReason,
                        TotalReturns = a.TotalReturns
                    }).ToListAsync();

                // Apply company filter if not super admin
                List<InvoiceFlatDto> result;
                if (!isSuperAdmin)
                {
                    if (string.IsNullOrWhiteSpace(companyId)) return new List<InvoiceFlatDto>();
                    result = (await query).Where(x => x.CoID == companyId).ToList();
                }
                else
                {
                    result = await query;
                }

                LogHelper.LogInfo(_logger, "Retrieved invoices successfully", "GET_ALL_INVOICES", new { count = result.Count });
                return result;
            }
            catch (Exception ex)
            {
                LogHelper.LogError(_logger, ex, "Failed to retrieve invoices", "GET_ALL_INVOICES");
                throw;
            }
        }

        public async Task<Invoice_Header_DTO> GetInvoiceHeaderDetailsByNumber(string invoiceno, string? companyId, bool isSuperAdmin = false)
        {
            using var perfTracker = LogHelper.TrackPerformance(_logger, "GetInvoiceHeaderDetailsByNumber");
            
            try
            {
                if (string.IsNullOrWhiteSpace(invoiceno) || invoiceno.Length > 20)
                {
                    LogHelper.LogValidationError(_logger, "invoiceno", "Invalid invoice number", 
                        new { invoiceno, length = invoiceno?.Length ?? 0 });
                    return new Invoice_Header_DTO();
                }

                LogHelper.LogDbOperation(_logger, "SELECT", "tbl_Invoice", new { invoiceno });
                
                IQueryable<TblInvoiceHeader> query = this._DBContext.TblInvoicesHeaders.AsNoTracking()
                    .Where(item => item.InvoiceNumber == invoiceno && item.IsInactive == false); // Only active invoices
                if (!isSuperAdmin)
                {
                    if (string.IsNullOrWhiteSpace(companyId)) return new Invoice_Header_DTO();
                    query = query.Where(i => i.CompanyId == companyId);
                }
                var _data = await query.FirstOrDefaultAsync();
                    
                if (_data != null)
                {
                    LogHelper.LogInfo(_logger, "Invoice header found", "GET_INVOICE_HEADER", 
                        new { invoiceno, invoiceNumber = _data.InvoiceNumber });
                    return this.mapper.Map<TblInvoiceHeader, Invoice_Header_DTO>(_data);
                }
                else
                {
                    LogHelper.LogWarn(_logger, "Invoice header not found", "GET_INVOICE_HEADER", 
                        new { invoiceno });
                }
            }
            catch (Exception ex)
            {
                LogHelper.LogError(_logger, ex, "Error retrieving invoice header", "GET_INVOICE_HEADER", 
                    new { invoiceno });
            }

            return new Invoice_Header_DTO();
        }

        public async Task<List<SalesProductDTO>> GetSalesItemListByInvoiceNumber(string invoiceno, string? companyId, bool isSuperAdmin = false)
        {
            using var perfTracker = LogHelper.TrackPerformance(_logger, "GetSalesItemListByInvoiceNumber");
            
            try
            {
                if (string.IsNullOrWhiteSpace(invoiceno) || invoiceno.Length > 20)
                {
                    LogHelper.LogValidationError(_logger, "invoiceno", "Invalid invoice number", 
                        new { invoiceno, length = invoiceno?.Length ?? 0 });
                    return new List<SalesProductDTO>();
                }

                LogHelper.LogDbOperation(_logger, "SELECT", "tbl_sales_productinfo JOIN Tbl_product", new { invoiceno });

                var joinedQuery = from sp in _DBContext.TblSalesProductinfo_S
                                  join p in _DBContext.TblProducts on sp.ProductId equals p.UniqueKeyID
                                  join h in _DBContext.TblInvoicesHeaders on sp.InvoiceNumber equals h.InvoiceNumber
                                  where sp.InvoiceNumber == invoiceno 
                                    && sp.IsInactive == false // Only active items
                                    && h.IsInactive == false // Only active invoices
                                    && (isSuperAdmin || h.CompanyId == companyId)
                                  select new SalesProductDTO
                                  {
                                      InvoiceNumber = invoiceno,
                                      ProductId = sp.ProductId,
                                      ProductName = p.ProductName,
                                      Quantity = sp.Quantity,
                                      RateWithTax = sp.RateWithTax,
                                      Amount = sp.Amount,
                                      CreateDate = sp.CreateDate,
                                      Measurement = p.Measurement,
                                      HsnSacNumber = p.HsnSacNumber,
                                      TotalGstRate = p.TotalGstRate,
                                      CgstRate = p.CgstRate,
                                      ScgstRate = p.ScgstRate,
                                      CategoryCode = p.CategoryCode
                                  };

                var joinedData = await joinedQuery.ToListAsync();
                if (joinedData != null && joinedData.Count > 0)
                {
                    LogHelper.LogInfo(_logger, "Invoice items retrieved successfully", "GET_INVOICE_ITEMS",
                        new { invoiceno, itemCount = joinedData.Count });
                    return joinedData;
                }
                else
                {
                    LogHelper.LogWarn(_logger, "No items found for invoice", "GET_INVOICE_ITEMS", 
                        new { invoiceno });
                }
            }
            catch (Exception ex)
            {
                LogHelper.LogError(_logger, ex, "Error retrieving invoice items", "GET_INVOICE_ITEMS", 
                    new { invoiceno });
            }
            return new List<SalesProductDTO>();
        }
                            // Simplified SAVE implementation to restore compile-time correctness.
                            // Full transactional behavior preserved where possible.
                            public async Task<ResponseType> Save(InvoiceCreateDTO invoiceEntity, string? companyId, bool isSuperAdmin = false)
                            {
                                var response = new ResponseType { Result = ResponseConstants.Failure };

                                if (invoiceEntity == null)
                                {
                                    return response;
                                }

                                // Lock guard: a locked invoice cannot be edited until explicitly unlocked.
                                // Only applies to edits (InvoiceNumber already set) — new invoice creation
                                // is never blocked since there is nothing to lock yet.
                                if (!string.IsNullOrWhiteSpace(invoiceEntity.InvoiceNumber))
                                {
                                    var lockCheck = await _DBContext.TblInvoicesHeaders.AsNoTracking()
                                        .Where(h => h.InvoiceNumber == invoiceEntity.InvoiceNumber)
                                        .Select(h => new { h.IsLocked, h.LockReason })
                                        .FirstOrDefaultAsync();
                                    if (lockCheck != null && lockCheck.IsLocked)
                                    {
                                        LogHelper.LogWarn(_logger, "Attempt to edit a locked invoice", "SAVE_INVOICE",
                                            new { invoiceNumber = invoiceEntity.InvoiceNumber, lockReason = lockCheck.LockReason });
                                        response.Result = ResponseConstants.Failure;
                                        response.Message = string.IsNullOrWhiteSpace(lockCheck.LockReason)
                                            ? "This invoice is locked and cannot be edited."
                                            : $"This invoice is locked and cannot be edited. Reason: {lockCheck.LockReason}";
                                        return response;
                                    }
                                }

                                await using var dbTransaction = await _DBContext.Database.BeginTransactionAsync();
                                try
                                {
                                    // Ensure invoiceEntity has company set when provided
                                    if (!string.IsNullOrWhiteSpace(companyId)) invoiceEntity.CompanyId = companyId;

                                    LogHelper.LogDbOperation(_logger, "BEGIN_TRANSACTION", "tbl_Invoice", new { companyId = invoiceEntity.CompanyId, displayInvNumber = invoiceEntity.DisplayInvNumber });

                                    // Year-scoped duplicate check for display invoice number (prevent duplicate numbers within same financial year)
                                    // 2025/001 can exist in year 2025, but 2026/001 can exist in year 2026 (different years)
                                    // When editing, exclude the current invoice from duplicate check
                                    if (!string.IsNullOrWhiteSpace(invoiceEntity.DisplayInvNumber))
                                    {
                                        var dup = await _DBContext.TblInvoicesHeaders
                                            .AsNoTracking()
                                            .FirstOrDefaultAsync(h => h.DisplayInvNumber == invoiceEntity.DisplayInvNumber 
                                                && h.InvoiceYear == invoiceEntity.InvoiceYear
                                                && h.IsInactive == false // Only check active invoices
                                                && (string.IsNullOrEmpty(invoiceEntity.InvoiceNumber) || h.InvoiceNumber != invoiceEntity.InvoiceNumber)); // Exclude the invoice being edited
                                        if (dup != null)
                                        {
                                            LogHelper.LogWarn(_logger, "Duplicate display invoice number detected for year", "SAVE_INVOICE", 
                                                new { displayInvNumber = invoiceEntity.DisplayInvNumber, invoiceYear = invoiceEntity.InvoiceYear, editingInvoiceNumber = invoiceEntity.InvoiceNumber });
                                            await dbTransaction.RollbackAsync();
                                            response.Result = ResponseConstants.Failure;
                                            response.Message = $"Display invoice number '{invoiceEntity.DisplayInvNumber}' already exists for year {invoiceEntity.InvoiceYear}.";
                                            return response;
                                        }
                                    }

                                    string invoiceKey = await SaveHeader(invoiceEntity);
                                    if (string.IsNullOrEmpty(invoiceKey))
                                    {
                                        await dbTransaction.RollbackAsync();
                                        response.Message = "Invoice number duplicate or save failed";
                                        return response;
                                    }

                                    int processCount = 0;
                                    if (invoiceEntity.Products != null && invoiceEntity.Products.Count > 0)
                                    {
                                        foreach (var item in invoiceEntity.Products)
                                        {
                                            item.InvoiceNumber = invoiceKey;
                                            item.InvoiceYear = invoiceEntity.InvoiceYear;
                                            var saved = await SaveDetail(item, invoiceEntity.CreateBy);
                                            if (saved) processCount++;
                                        }
                                    }

                                    if (invoiceEntity.Products == null || processCount == invoiceEntity.Products.Count)
                                    {
                                        await _DBContext.SaveChangesAsync();
                                        await dbTransaction.CommitAsync();
                                        response.Result = ResponseConstants.Success;
                                        response.KyValue = invoiceKey;
                                    }
                                    else
                                    {
                                        await dbTransaction.RollbackAsync();
                                        response.Result = ResponseConstants.Failure;
                                    }
                                }
                                catch (Exception ex)
                                {
                                    LogHelper.LogError(_logger, ex, "Error saving invoice", "SAVE_INVOICE");
                                    await dbTransaction.RollbackAsync();
                                    response.Result = ResponseConstants.Failure;
                                    response.Message = "Failed to save invoice.";
                                }

                                return response;
                            }

        private async Task<string> SaveHeader(InvoiceCreateDTO invoiceHeader)
        {
            try
            {
                LogHelper.LogInfo(_logger, "SaveHeader called", "SAVE_HEADER", 
                    new { 
                        invoiceNumber = invoiceHeader?.InvoiceNumber,
                        displayInvNumber = invoiceHeader?.DisplayInvNumber,
                        invoiceDate = invoiceHeader?.InvoiceDate,
                        invoiceYear = invoiceHeader?.InvoiceYear
                    });
                
                TblInvoiceHeader? existingHeader = null;
                
                // Check if updating existing invoice by InvoiceNumber
                if (!string.IsNullOrEmpty(invoiceHeader.InvoiceNumber))
                {
                    existingHeader = await _DBContext.TblInvoicesHeaders
                        .FirstOrDefaultAsync(item => item.InvoiceNumber == invoiceHeader.InvoiceNumber);
                }

                if (existingHeader != null)
                {
                    LogHelper.LogInfo(_logger, "Existing invoice found - UPDATE mode", "SAVE_HEADER", 
                        new { 
                            existingInvoiceDate = existingHeader.InvoiceDate,
                            newInvoiceDate = invoiceHeader.InvoiceDate
                        });
                    
                    // EDIT MODE: Only check for duplicate if DisplayInvNumber is being changed
                    // Check duplicate only against OTHER invoices in the same year (not inactive ones)
                    if (existingHeader.DisplayInvNumber != invoiceHeader.DisplayInvNumber && !string.IsNullOrWhiteSpace(invoiceHeader.DisplayInvNumber))
                    {
                        var duplicateCheck = await _DBContext.TblInvoicesHeaders
                            .FirstOrDefaultAsync(item => 
                                item.DisplayInvNumber == invoiceHeader.DisplayInvNumber 
                                && item.InvoiceNumber != existingHeader.InvoiceNumber // Don't match itself
                                && item.InvoiceYear == invoiceHeader.InvoiceYear // Check within same year
                                && item.IsInactive == false); // Only check active invoices
                        
                        if (duplicateCheck != null)
                        {
                            LogHelper.LogWarn(_logger, "Duplicate display invoice number when editing", "SAVE_HEADER", 
                                new { displayInvNumber = invoiceHeader.DisplayInvNumber, invoiceYear = invoiceHeader.InvoiceYear });
                            return string.Empty;
                        }
                    }
                    
                    LogHelper.LogInfo(_logger, "Updating existing invoice", "SAVE_HEADER", 
                        new { invoiceNumber = invoiceHeader.InvoiceNumber });
                    
                    // Delete old items (will be committed with transaction)
                    var existingDetails = await _DBContext.TblSalesProductinfo_S
                        .Where(item => item.InvoiceNumber == existingHeader.InvoiceNumber)
                        .ToListAsync();

                    if (existingDetails.Any())
                    {
                        LogHelper.LogDbOperation(_logger, "DELETE", "tbl_sales_productinfo", 
                            new { invoiceNumber = existingHeader.InvoiceNumber, count = existingDetails.Count });
                        _DBContext.TblSalesProductinfo_S.RemoveRange(existingDetails);
                    }
                    
                    // Truncate string fields to avoid truncation errors
                    existingHeader.DisplayInvNumber = TruncateString(invoiceHeader?.DisplayInvNumber, 20);
                    existingHeader.Destination = TruncateString(invoiceHeader?.Destination, 500);
                    existingHeader.DispatchedThrough = TruncateString(invoiceHeader?.DispatchedThrough, 200);
                    existingHeader.DeliveryNote = TruncateString(invoiceHeader?.DeliveryNote, 200);
                    existingHeader.Remark = TruncateString(invoiceHeader?.Remark, 200);
                    existingHeader.UpdateBy = TruncateString(invoiceHeader?.UpdateBy, 20);
                    existingHeader.UpdateIp = TruncateString(invoiceHeader?.UpdateIp, 20);
                    
                    // Update other fields
                    existingHeader.InvoiceDate = invoiceHeader.InvoiceDate;
                    existingHeader.CustomerId = invoiceHeader.CustomerId;
                    existingHeader.CompanyId = invoiceHeader.CompanyId;
                    existingHeader.UpdateDate = DateTime.UtcNow;
                    existingHeader.TotalAmount = invoiceHeader.TotalAmount;
                    
                    LogHelper.LogInfo(_logger, "Invoice fields updated", "SAVE_HEADER", 
                        new { 
                            invoiceNumber = existingHeader.InvoiceNumber,
                            updatedInvoiceDate = existingHeader.InvoiceDate
                        });
                    
                    // Mark specific fields as modified
                    _DBContext.Entry(existingHeader).Property(e => e.InvoiceDate).IsModified = true;
                    _DBContext.Entry(existingHeader).Property(e => e.DisplayInvNumber).IsModified = true;
                    _DBContext.Entry(existingHeader).Property(e => e.CustomerId).IsModified = true;
                    _DBContext.Entry(existingHeader).Property(e => e.Destination).IsModified = true;
                    _DBContext.Entry(existingHeader).Property(e => e.DispatchedThrough).IsModified = true;
                    _DBContext.Entry(existingHeader).Property(e => e.DeliveryNote).IsModified = true;
                    _DBContext.Entry(existingHeader).Property(e => e.Remark).IsModified = true;
                    _DBContext.Entry(existingHeader).Property(e => e.UpdateBy).IsModified = true;
                    _DBContext.Entry(existingHeader).Property(e => e.UpdateDate).IsModified = true;
                    _DBContext.Entry(existingHeader).Property(e => e.TotalAmount).IsModified = true;
                    
                    // Ensure primary/identity keys are NOT modified
                    _DBContext.Entry(existingHeader).Property(e => e.InvoiceNumber).IsModified = false;
                    _DBContext.Entry(existingHeader).Property(e => e.InvoiceYear).IsModified = false;
                    _DBContext.Entry(existingHeader).Property(e => e.RecId).IsModified = false;
                    
                    return existingHeader.InvoiceNumber;
                }
                else
                {
                    // CREATE MODE: Always check for duplicate DisplayInvNumber within the same year
                    var duplicateCheck = await _DBContext.TblInvoicesHeaders
                        .FirstOrDefaultAsync(item => 
                            item.DisplayInvNumber == invoiceHeader.DisplayInvNumber 
                            && item.InvoiceYear == invoiceHeader.InvoiceYear
                            && item.IsInactive == false); // Only check active invoices
                    
                    if (duplicateCheck != null)
                    {
                        LogHelper.LogWarn(_logger, "Duplicate display invoice number", "SAVE_HEADER", 
                            new { displayInvNumber = invoiceHeader.DisplayInvNumber, invoiceYear = invoiceHeader.InvoiceYear });
                        return string.Empty;
                    }
                    
                    LogHelper.LogInfo(_logger, "Creating new invoice", "SAVE_HEADER");
                    
                    string generatedInvoiceNumber = await UniqueKeyGenerator.GenerateKeyAsync(_DBContext, PrefixConstants.Invoice);
                    
                    var newHeader = mapper.Map<InvoiceCreateDTO, TblInvoiceHeader>(invoiceHeader);
                    newHeader.InvoiceNumber = generatedInvoiceNumber;
                    
                    // Truncate string fields to avoid truncation errors
                    newHeader.DisplayInvNumber = TruncateString(newHeader.DisplayInvNumber, 20);
                    newHeader.Destination = TruncateString(newHeader.Destination, 500);
                    newHeader.DispatchedThrough = TruncateString(newHeader.DispatchedThrough, 200);
                    newHeader.DeliveryNote = TruncateString(newHeader.DeliveryNote ?? string.Empty, 200);
                    newHeader.Remark = TruncateString(newHeader.Remark, 200);
                    newHeader.UpdateBy = TruncateString(newHeader.UpdateBy, 20);
                    newHeader.CreateBy = TruncateString(newHeader.CreateBy, 20);
                    newHeader.CreateIp = TruncateString(newHeader.CreateIp, 20);
                    newHeader.UpdateIp = TruncateString(newHeader.UpdateIp, 20);
                    newHeader.IsInactive = false; // New invoices are always active
                    
                    LogHelper.LogDbOperation(_logger, "INSERT", "tbl_Invoice", 
                        new { invoiceNumber = generatedInvoiceNumber });
                    await _DBContext.TblInvoicesHeaders.AddAsync(newHeader);
                    
                    return generatedInvoiceNumber;
                }
            }
            catch (Exception ex)
            {
                LogHelper.LogError(_logger, ex, "Error saving invoice header", "SAVE_HEADER", 
                    new { invoiceNumber = invoiceHeader?.InvoiceNumber });
                return string.Empty;
            }
        }

        private async Task<bool> SaveDetail(InvoiceItemCreateDTO invoiceDetail, string createdBy)
        {
            try
            {
                LogHelper.LogDbOperation(_logger, "INSERT", "tbl_sales_productinfo", 
                    new { invoiceNumber = invoiceDetail.InvoiceNumber, productId = invoiceDetail.ProductId });
                
                var detail = mapper.Map<InvoiceItemCreateDTO, TblSalesProductinfo>(invoiceDetail);
                
                // Truncate all string fields to match database column length constraints
                // StringLength constraints from TblSalesProductinfo model
                detail.InvoiceYear = TruncateString(detail.InvoiceYear ?? string.Empty, 4);
                detail.InvoiceNumber = TruncateString(detail.InvoiceNumber ?? string.Empty, 20);
                detail.ProductId = TruncateString(detail.ProductId ?? string.Empty, 50);
                detail.CreateBy = TruncateString(createdBy ?? string.Empty, 20);
                detail.CreateIp = TruncateString(invoiceDetail.CreateIp ?? string.Empty, 20);
                detail.UpdateIp = TruncateString(invoiceDetail.UpdateIp ?? string.Empty, 20);
                detail.UpdateBy = TruncateString(invoiceDetail.UpdateBy ?? string.Empty, 20);
                detail.CreateDate = DateTime.UtcNow;
                detail.UpdateDate = null; // Will be set on updates
                detail.IsInactive = false; // New items are always active

                await _DBContext.TblSalesProductinfo_S.AddAsync(detail);
                return true;
            }
            catch (Exception ex)
            {
                LogHelper.LogError(_logger, ex, "Error saving invoice detail", "SAVE_DETAIL", 
                    new { invoiceNumber = invoiceDetail?.InvoiceNumber, productId = invoiceDetail?.ProductId });
                return false;
            }
        }

        /// <summary>
        /// Helper method to truncate strings to a maximum length
        /// </summary>
        private string? TruncateString(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
                return null;
            
            return value.Length > maxLength ? value.Substring(0, maxLength) : value;
        }

        public async Task<ResponseType> Remove(string invoiceno, string? companyId, bool isSuperAdmin = false)
        {
            using var perfTracker = LogHelper.TrackPerformance(_logger, "RemoveInvoice");
            
            try
            {
                if (string.IsNullOrWhiteSpace(invoiceno) || invoiceno.Length > 20)
                {
                    LogHelper.LogValidationError(_logger, "invoiceno", "Invalid invoice number for removal", 
                        new { invoiceno, length = invoiceno?.Length ?? 0 });
                    return new ResponseType() { Result = "fail", KyValue = invoiceno };
                }

                LogHelper.LogInfo(_logger, "Starting invoice removal", "REMOVE_INVOICE", 
                    new { invoiceno, isSuperAdmin });
                LogHelper.LogDbOperation(_logger, "BEGIN_TRANSACTION", "tbl_Invoice");

                await using (var dbtransaction = await this._DBContext.Database.BeginTransactionAsync())
                {
                    var _data = await this._DBContext.TblInvoicesHeaders.FirstOrDefaultAsync(item => item.InvoiceNumber == invoiceno);
                    
                    // Authorization check: non-admin cannot delete invoices from other companies
                    if (_data != null && !isSuperAdmin && !string.IsNullOrWhiteSpace(companyId) && _data.CompanyId != companyId)
                    {
                        LogHelper.LogWarn(_logger, "Attempt to remove invoice from different company", "REMOVE_INVOICE", 
                            new { invoiceno, companyId });
                        await dbtransaction.RollbackAsync();
                        return new ResponseType() { Result = ResponseConstants.Failure, KyValue = invoiceno, Message = "Unauthorized" };
                    }

                    // Lock guard: a locked invoice cannot be deleted until explicitly unlocked.
                    if (_data != null && _data.IsLocked)
                    {
                        LogHelper.LogWarn(_logger, "Attempt to remove a locked invoice", "REMOVE_INVOICE",
                            new { invoiceno, lockReason = _data.LockReason });
                        await dbtransaction.RollbackAsync();
                        return new ResponseType()
                        {
                            Result = ResponseConstants.Failure,
                            KyValue = invoiceno,
                            Message = string.IsNullOrWhiteSpace(_data.LockReason)
                                ? "This invoice is locked and cannot be deleted."
                                : $"This invoice is locked and cannot be deleted. Reason: {_data.LockReason}"
                        };
                    }


                    if (_data != null)
                    {
                        if (isSuperAdmin)
                        {
                            // SUPER_ADMIN: Permanent (hard) delete only allowed for inactive invoices
                            if (!_data.IsInactive)
                            {
                                LogHelper.LogWarn(_logger, "Super admin attempt to permanently delete active invoice", "REMOVE_INVOICE", 
                                    new { invoiceno, isInactive = _data.IsInactive });
                                await dbtransaction.RollbackAsync();
                                return new ResponseType() 
                                { 
                                    Result = ResponseConstants.Failure, 
                                    KyValue = invoiceno, 
                                    Message = "Can only permanently delete invoices marked as inactive" 
                                };
                            }

                            LogHelper.LogInfo(_logger, "Super admin performing PERMANENT hard delete of invoice", "REMOVE_INVOICE", 
                                new { invoiceno, isInactive = _data.IsInactive });
                            
                            // Hard delete: Remove invoice header
                            LogHelper.LogDbOperation(_logger, "DELETE", "tbl_Invoice", 
                                new { invoiceNumber = invoiceno });
                            this._DBContext.TblInvoicesHeaders.Remove(_data);

                            // Hard delete: Remove invoice items
                            var _detdata = await this._DBContext.TblSalesProductinfo_S
                                .Where(item => item.InvoiceNumber == _data.InvoiceNumber)
                                .ToListAsync();
                            if (_detdata != null && _detdata.Count > 0)
                            {
                                LogHelper.LogDbOperation(_logger, "DELETE", "tbl_sales_productinfo", 
                                    new { invoiceNumber = _data.InvoiceNumber, itemCount = _detdata.Count });
                                this._DBContext.TblSalesProductinfo_S.RemoveRange(_detdata);
                            }
                        }
                        else
                        {
                            // REGULAR USER: Soft delete - mark invoice and its items as inactive
                            LogHelper.LogInfo(_logger, "Regular user performing SOFT delete (marking inactive) of invoice", "REMOVE_INVOICE", 
                                new { invoiceno });
                            
                            _data.IsInactive = true;
                            _data.UpdateDate = DateTime.UtcNow;
                            
                            LogHelper.LogDbOperation(_logger, "UPDATE", "tbl_Invoice", 
                                new { invoiceNumber = invoiceno, isInactive = true });
                            _DBContext.Entry(_data).Property(e => e.IsInactive).IsModified = true;
                            _DBContext.Entry(_data).Property(e => e.UpdateDate).IsModified = true;

                            // Also mark all items as inactive
                            var _detdata = await this._DBContext.TblSalesProductinfo_S
                                .Where(item => item.InvoiceNumber == _data.InvoiceNumber && item.IsInactive == false)
                                .ToListAsync();
                            
                            if (_detdata != null && _detdata.Count > 0)
                            {
                                LogHelper.LogDbOperation(_logger, "UPDATE", "tbl_sales_productinfo", 
                                    new { invoiceNumber = _data.InvoiceNumber, itemCount = _detdata.Count, isInactive = true });
                                
                                foreach (var item in _detdata)
                                {
                                    item.IsInactive = true;
                                    item.UpdateDate = DateTime.UtcNow;
                                    _DBContext.Entry(item).Property(e => e.IsInactive).IsModified = true;
                                    _DBContext.Entry(item).Property(e => e.UpdateDate).IsModified = true;
                                }
                            }
                        }
                        
                        await this._DBContext.SaveChangesAsync();
                        await dbtransaction.CommitAsync();
                        
                        LogHelper.LogInfo(_logger, "Invoice removal completed successfully", "REMOVE_INVOICE", 
                            new { invoiceno, isSuperAdmin, deletionType = isSuperAdmin ? "hard_delete" : "soft_delete" });
                    }
                    else
                    {
                        LogHelper.LogWarn(_logger, "Invoice not found for removal", "REMOVE_INVOICE", 
                            new { invoiceno });
                        return new ResponseType() { Result = ResponseConstants.Failure, KyValue = invoiceno, Message = "Invoice not found" };
                    }
                }
            }
            catch (Exception ex)
            {
                LogHelper.LogError(_logger, ex, "Error removing invoice", "REMOVE_INVOICE", 
                    new { invoiceno });
            }
            return new ResponseType() { Result = ResponseConstants.Success, KyValue = invoiceno };
        }
    }
}
