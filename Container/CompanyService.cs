using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using store_app_apis.Helper;
using store_app_apis.Modal;  // Contains CompanyRequestDTO and response DTOs
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace store_app_apis.Container;

/// <summary>
/// Company Management Service
/// Handles all company CRUD operations (Create, Read, Update, Inactivate)
/// No hard deletion - uses soft delete via Status column
/// </summary>
public interface ICompanyService
{
    Task<APIResponse> CreateCompany(CreateCompanyRequest request, string createdByUsername, string clientIp);
    Task<APIResponse> UpdateCompany(UpdateCompanyRequest request, string updatedByUsername, string clientIp);
    Task<APIResponse> ChangeCompanyStatus(ChangeCompanyStatusRequest request, string changedByUsername, string clientIp);
    Task<APIResponse> GetCompanyById(string companyId);
    Task<APIResponse> GetAllCompanies(bool includeInactive = false, string? searchByName = null);
    Task<APIResponse> GetActiveCompanies();
    // Get companies according to requesting user's permissions
    Task<APIResponse> GetCompaniesForUser(string username, bool includeInactive = false, string? searchByName = null);
    // Get a single company while enforcing requesting user's permissions
    Task<APIResponse> GetCompanyByIdForUser(string companyId, string username);
    // Company declaration CRUD
    Task<APIResponse> CreateCompanyDeclaration(CreateCompanyDeclarationRequest request, string createdByUsername, string clientIp);
    Task<APIResponse> UpdateCompanyDeclaration(UpdateCompanyDeclarationRequest request, string updatedByUsername, string clientIp);
    Task<APIResponse> DeleteCompanyDeclaration(int recId, string deletedByUsername, string clientIp);
    Task<APIResponse> GetCompanyDeclarations(string companyId);
}

public class CompanyService : ICompanyService
{
    private readonly StoreAppContext _context;
    private readonly ILogger<CompanyService>? _logger;

    public CompanyService(StoreAppContext context, ILogger<CompanyService>? logger = null)
    {
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// Create a new company
    /// Only SuperAdmin can create companies
    /// </summary>
    public async Task<APIResponse> CreateCompany(CreateCompanyRequest request, string createdByUsername, string clientIp)
    {
        var response = new APIResponse();
        _logger?.LogInformation($"[COMPANY-CREATE] Request received for company: {request.Name}");

        try
        {
            // Validate request
            if (request == null)
            {
                _logger?.LogWarning($"[COMPANY-CREATE] Request is null");
                response.Result = "fail";
                response.ErrorMessage = "Company request is required";
                return response;
            }

            // Validate required fields
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                _logger?.LogWarning($"[COMPANY-CREATE] Name is required");
                response.Result = "fail";
                response.ErrorMessage = "Company name is required";
                return response;
            }

            if (string.IsNullOrWhiteSpace(request.EmailId))
            {
                _logger?.LogWarning($"[COMPANY-CREATE] Email is required");
                response.Result = "fail";
                response.ErrorMessage = "Email is required";
                return response;
            }

            if (string.IsNullOrWhiteSpace(request.GstNumber))
            {
                _logger?.LogWarning($"[COMPANY-CREATE] GST number is required");
                response.Result = "fail";
                response.ErrorMessage = "GST number is required";
                return response;
            }

            if (string.IsNullOrWhiteSpace(request.MobileNo))
            {
                _logger?.LogWarning($"[COMPANY-CREATE] Mobile number is required");
                response.Result = "fail";
                response.ErrorMessage = "Mobile number is required";
                return response;
            }

            // Permission: if requester is admin they may create only one company
            var requester = await _context.TblUsers.FirstOrDefaultAsync(u => u.Email == createdByUsername || u.Username == createdByUsername);
            if (requester != null && string.Equals(requester.Role, "admin", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(requester.CompanyId))
                {
                    _logger?.LogWarning($"[COMPANY-CREATE] Admin user already associated with a company: {requester.CompanyId}");
                    response.Result = "fail";
                    response.ErrorMessage = "Admin user can create only one company and is already associated with a company";
                    return response;
                }
            }

            // Check if email already exists
            var existingEmail = await _context.TblCompaniesImproved
                .FirstOrDefaultAsync(x => x.EmailId == request.EmailId);
            if (existingEmail != null)
            {
                _logger?.LogWarning($"[COMPANY-CREATE] Email already exists: {request.EmailId}");
                response.Result = "fail";
                response.ErrorMessage = $"Email '{request.EmailId}' is already registered";
                return response;
            }

            // Check if GST number already exists
            var existingGst = await _context.TblCompaniesImproved
                .FirstOrDefaultAsync(x => x.GstNumber == request.GstNumber);
            if (existingGst != null)
            {
                _logger?.LogWarning($"[COMPANY-CREATE] GST number already exists: {request.GstNumber}");
                response.Result = "fail";
                response.ErrorMessage = $"GST number '{request.GstNumber}' is already registered";
                return response;
            }

            // Check if mobile number already exists
            var existingMobile = await _context.TblCompaniesImproved
                .FirstOrDefaultAsync(x => x.MobileNo == request.MobileNo);
            if (existingMobile != null)
            {
                _logger?.LogWarning($"[COMPANY-CREATE] Mobile number already exists: {request.MobileNo}");
                response.Result = "fail";
                response.ErrorMessage = $"Mobile number '{request.MobileNo}' is already registered";
                return response;
            }

            // Generate new CompanyId using UniqueKeyTracker
            var companyId = await GenerateCompanyId();
            if (string.IsNullOrEmpty(companyId))
            {
                _logger?.LogError($"[COMPANY-CREATE] Failed to generate company ID");
                response.Result = "fail";
                response.ErrorMessage = "Failed to generate company ID";
                return response;
            }

            // Create new company - default to INACTIVE until explicitly activated
            var company = new TblCompanyImproved
            {
                CompanyId = companyId,
                Name = request.Name,
                Status = "inactive",
                EmailId = request.EmailId,
                MobileNo = request.MobileNo,
                AlternateMobile = request.AlternateMobile,
                AddressDetails = request.AddressDetails,
                CountryCode = request.CountryCode,
                CountryName = request.CountryName,
                StateCode = request.StateCode,
                StateName = request.StateName,
                GstNumber = request.GstNumber,
                BankName = request.BankName,
                AccountNumber = request.AccountNumber,
                Ifsc = request.Ifsc,
                AccountAddress = request.AccountAddress,
                SalesInvoiceRateMode = NormalizeSalesInvoiceRateMode(request.SalesInvoiceRateMode),
                DefaultProductCategoryCode = request.DefaultProductCategoryCode,
                InvoiceDisplayNumberMode = NormalizeInvoiceDisplayNumberMode(request.InvoiceDisplayNumberMode),
                InvoiceDisplayNumberPrefix = NormalizeInvoiceDisplayNumberPrefix(request.InvoiceDisplayNumberPrefix, companyId),
                DiscountMode = NormalizeDiscountMode(request.DiscountMode),
                DiscountType = NormalizeDiscountType(request.DiscountType),
                DiscountValue = Math.Max(0m, request.DiscountValue),
                CurrencyNumberFormat = NormalizeCurrencyNumberFormat(request.CurrencyNumberFormat),
                InvoicePdfFileNameFormat = NormalizeInvoicePdfFileNameFormat(request.InvoicePdfFileNameFormat),
                ShowActionPreview = request.ShowActionPreview,
                ShowActionPdf = request.ShowActionPdf,
                ShowActionPosPrint = request.ShowActionPosPrint,
                ShowActionPosPreview = request.ShowActionPosPreview,
                ShowActionEmail = request.ShowActionEmail,
                ShowActionWhatsApp = request.ShowActionWhatsApp,
                ShowActionStatement = request.ShowActionStatement,
                CreatedDate = DateTime.UtcNow,
                CreateIp = clientIp,
                // Ensure no update audit values on initial create
                UpdatedDate = null,
                UpdateIp = null
            };

            await _context.TblCompaniesImproved.AddAsync(company);
            await _context.SaveChangesAsync();

            // If requester is admin or guest, associate the created company with the user.
            // Guests are promoted to 'admin' when they create their first company.
            try
            {
                if (requester != null)
                {
                    if (string.Equals(requester.Role, "admin", StringComparison.OrdinalIgnoreCase))
                    {
                        requester.CompanyId = companyId;
                    }
                    else if (string.Equals(requester.Role, "guest", StringComparison.OrdinalIgnoreCase))
                    {
                        // Promote guest to admin and associate the new company
                        requester.CompanyId = companyId;
                        requester.Role = "admin";
                    }
                    await _context.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"[COMPANY-CREATE] Failed to associate company with user: {ex.Message}");
            }
            _logger?.LogInformation($"[COMPANY-CREATE] Company created successfully with ID: {companyId}");
            var createdCompanyResponse = MapToResponse(company);
            response.Result = "pass";
            response.ErrorMessage = $"Company '{request.Name}' created successfully with ID: {companyId}";
            response.Data = createdCompanyResponse;  // Return created company data
            return response;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMPANY-CREATE] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to create company: {ex.Message}";
            return response;
        }
    }

    /// <summary>
    /// Update existing company details
    /// Only SuperAdmin can update companies
    /// </summary>
    public async Task<APIResponse> UpdateCompany(UpdateCompanyRequest request, string updatedByUsername, string clientIp)
    {
        var response = new APIResponse();
        _logger?.LogInformation($"[COMPANY-UPDATE] Request received for company: {request.CompanyId}");

        try
        {
            if (request == null || string.IsNullOrWhiteSpace(request.CompanyId))
            {
                _logger?.LogWarning($"[COMPANY-UPDATE] Invalid company ID");
                response.Result = "fail";
                response.ErrorMessage = "Company ID is required";
                return response;
            }

            // Get company
            var company = await _context.TblCompaniesImproved
                .FirstOrDefaultAsync(x => x.CompanyId == request.CompanyId);
            if (company == null)
            {
                _logger?.LogWarning($"[COMPANY-UPDATE] Company not found: {request.CompanyId}");
                response.Result = "fail";
                response.ErrorMessage = "Company not found";
                return response;
            }

            // Permission: admin can update only their own company
            var requester = await _context.TblUsers.FirstOrDefaultAsync(u => u.Email == updatedByUsername || u.Username == updatedByUsername);
            if (requester == null)
            {
                response.Result = "fail";
                response.ErrorMessage = "Requester not found";
                return response;
            }

            if (string.Equals(requester.Role, "admin", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(requester.CompanyId, request.CompanyId, StringComparison.OrdinalIgnoreCase))
            {
                response.Result = "fail";
                response.ErrorMessage = "Permission denied: admin can update only their company";
                return response;
            }

            // Check if new email already exists (if changing email)
            if (!string.IsNullOrWhiteSpace(request.EmailId) && request.EmailId != company.EmailId)
            {
                var existingEmail = await _context.TblCompaniesImproved
                    .FirstOrDefaultAsync(x => x.EmailId == request.EmailId && x.CompanyId != request.CompanyId);
                if (existingEmail != null)
                {
                    _logger?.LogWarning($"[COMPANY-UPDATE] Email already exists: {request.EmailId}");
                    response.Result = "fail";
                    response.ErrorMessage = $"Email '{request.EmailId}' is already registered";
                    return response;
                }
            }

            // Check if new GST number already exists (if changing GST)
            if (!string.IsNullOrWhiteSpace(request.GstNumber) && request.GstNumber != company.GstNumber)
            {
                var existingGst = await _context.TblCompaniesImproved
                    .FirstOrDefaultAsync(x => x.GstNumber == request.GstNumber && x.CompanyId != request.CompanyId);
                if (existingGst != null)
                {
                    _logger?.LogWarning($"[COMPANY-UPDATE] GST number already exists: {request.GstNumber}");
                    response.Result = "fail";
                    response.ErrorMessage = $"GST number '{request.GstNumber}' is already registered";
                    return response;
                }
            }

            // Restriction: only super-admin may update core identity values (company name, GST, address).
            var isSuperAdmin = string.Equals(requester.Role, "super_admin", StringComparison.OrdinalIgnoreCase);
            var isAdmin = string.Equals(requester.Role, "admin", StringComparison.OrdinalIgnoreCase);
            if (isAdmin && !isSuperAdmin && (request.Name != null || request.GstNumber != null || request.AddressDetails != null))
            {
                response.Result = "fail";
                response.ErrorMessage = "Only super_admin can update company name, GST number, and address.";
                return response;
            }

            // FIX: null = skip field, non-null (even "") = update
            if (request.Name != null) company.Name = request.Name;
            if (request.EmailId != null) company.EmailId = request.EmailId;
            if (request.MobileNo != null) company.MobileNo = request.MobileNo;
            if (request.AlternateMobile != null) company.AlternateMobile = request.AlternateMobile;
            if (request.AddressDetails != null) company.AddressDetails = request.AddressDetails;
            if (request.CountryCode != null) company.CountryCode = request.CountryCode;
            if (request.CountryName != null) company.CountryName = request.CountryName;
            if (request.StateCode != null) company.StateCode = request.StateCode;
            if (request.StateName != null) company.StateName = request.StateName;
            if (request.GstNumber != null) company.GstNumber = request.GstNumber;
            if (request.BankName != null) company.BankName = request.BankName;
            if (request.AccountNumber != null) company.AccountNumber = request.AccountNumber;
            if (request.Ifsc != null) company.Ifsc = request.Ifsc;
            if (request.AccountAddress != null) company.AccountAddress = request.AccountAddress;
            if (request.SalesInvoiceRateMode != null) company.SalesInvoiceRateMode = NormalizeSalesInvoiceRateMode(request.SalesInvoiceRateMode);
            if (request.DefaultProductCategoryCode != null) company.DefaultProductCategoryCode = request.DefaultProductCategoryCode;
            if (request.InvoiceDisplayNumberMode != null) company.InvoiceDisplayNumberMode = NormalizeInvoiceDisplayNumberMode(request.InvoiceDisplayNumberMode);
            if (request.InvoiceDisplayNumberPrefix != null) company.InvoiceDisplayNumberPrefix = NormalizeInvoiceDisplayNumberPrefix(request.InvoiceDisplayNumberPrefix, company.CompanyId);
            if (request.DiscountMode != null) company.DiscountMode = NormalizeDiscountMode(request.DiscountMode);
            if (request.DiscountType != null) company.DiscountType = NormalizeDiscountType(request.DiscountType);
            if (request.DiscountValue.HasValue) company.DiscountValue = Math.Max(0m, request.DiscountValue.Value);
            if (request.CurrencyNumberFormat != null) company.CurrencyNumberFormat = NormalizeCurrencyNumberFormat(request.CurrencyNumberFormat);
            if (request.InvoicePdfFileNameFormat != null) company.InvoicePdfFileNameFormat = NormalizeInvoicePdfFileNameFormat(request.InvoicePdfFileNameFormat);
            if (request.ShowActionPreview.HasValue) company.ShowActionPreview = request.ShowActionPreview.Value;
            if (request.ShowActionPdf.HasValue) company.ShowActionPdf = request.ShowActionPdf.Value;
            if (request.ShowActionPosPrint.HasValue) company.ShowActionPosPrint = request.ShowActionPosPrint.Value;
            if (request.ShowActionPosPreview.HasValue) company.ShowActionPosPreview = request.ShowActionPosPreview.Value;
            if (request.ShowActionEmail.HasValue) company.ShowActionEmail = request.ShowActionEmail.Value;
            if (request.ShowActionWhatsApp.HasValue) company.ShowActionWhatsApp = request.ShowActionWhatsApp.Value;
            if (request.ShowActionStatement.HasValue) company.ShowActionStatement = request.ShowActionStatement.Value;

            company.UpdatedDate = DateTime.UtcNow;
            company.UpdateIp = clientIp;

            await _context.SaveChangesAsync();

            _logger?.LogInformation($"[COMPANY-UPDATE] Updated: {request.CompanyId}");
            // FIX: return updated entity so frontend refreshes without a second GET
            var updatedData = MapToResponse(company);
            response.Result = "pass";
            response.ErrorMessage = $"Company '{company.Name}' updated successfully";
            response.Data = updatedData;
            return response;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMPANY-UPDATE] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to update company: {ex.Message}";
            return response;
        }
    }

    /// <summary>
    /// Change company status (active/inactive)
    /// Soft delete - no hard deletion
    /// </summary>
    public async Task<APIResponse> ChangeCompanyStatus(ChangeCompanyStatusRequest request, string changedByUsername, string clientIp)
    {
        var response = new APIResponse();
        _logger?.LogInformation($"[COMPANY-STATUS] Request received for company: {request.CompanyId}, Status: {request.Status}");

        try
        {
            if (request == null || string.IsNullOrWhiteSpace(request.CompanyId))
            {
                _logger?.LogWarning("[COMPANY-STATUS] Invalid company ID");
                response.Result = "fail";
                response.ErrorMessage = "Company ID is required";
                return response;
            }

            // Get company
            var company = await _context.TblCompaniesImproved
                .FirstOrDefaultAsync(x => x.CompanyId == request.CompanyId);
            if (company == null)
            {
                _logger?.LogWarning($"[COMPANY-STATUS] Company not found: {request.CompanyId}");
                response.Result = "fail";
                response.ErrorMessage = "Company not found";
                return response;
            }

            // Permission: only admin (for their own company) or super_admin can change status
            var requester = await _context.TblUsers.FirstOrDefaultAsync(u => u.Email == changedByUsername || u.Username == changedByUsername);
            if (requester == null)
            {
                response.Result = "fail";
                response.ErrorMessage = "Requester not found";
                return response;
            }

            var isSuperAdmin = string.Equals(requester.Role, "super_admin", StringComparison.OrdinalIgnoreCase);
            var isAdmin = string.Equals(requester.Role, "admin", StringComparison.OrdinalIgnoreCase);
            if (isAdmin && !string.Equals(requester.CompanyId, request.CompanyId, StringComparison.OrdinalIgnoreCase) && !isSuperAdmin)
            {
                response.Result = "fail";
                response.ErrorMessage = "Permission denied: admin can change status only for their company";
                return response;
            }

            // Validate status
            if (request.Status != "active" && request.Status != "inactive")
            {
                _logger?.LogWarning($"[COMPANY-STATUS] Invalid status: {request.Status}");
                response.Result = "fail";
                response.ErrorMessage = "Status must be 'active' or 'inactive'";
                return response;
            }

            // PAYMENT GATE: must have a valid subscription to go active (skip check for super_admin)
            if (string.Equals(request.Status, "active", StringComparison.OrdinalIgnoreCase) && !isSuperAdmin)
            {
                var hasPayment = await _context.TblSubscriptionPayments
                    .AnyAsync(p => p.CompanyId == request.CompanyId
                               && p.PaymentStatus == "captured"
                               && p.AccessExpiryDate > DateTime.UtcNow);
                if (!hasPayment)
                {
                    response.Result = "fail";
                    response.ErrorMessage = "payment_required";
                    response.Data = new { requiresPayment = true, companyId = request.CompanyId };
                    return response;
                }
            }

            // Check if already in desired status
            if (string.Equals(company.Status, request.Status, StringComparison.OrdinalIgnoreCase))
            {
                response.Result = "fail";
                response.ErrorMessage = $"Company is already {request.Status}";
                return response;
            }

            // Wrap status-change and related payment/voucher handling in a DB transaction to ensure atomicity
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                company.Status = request.Status;

                // If super_admin is deactivating the company, clear update audit and reset subscription payments
                if (string.Equals(request.Status, "inactive", StringComparison.OrdinalIgnoreCase) && isSuperAdmin)
                {
                    company.UpdatedDate = null;
                    company.UpdateIp = null;

                    // Reset subscription payment records for this company (don't delete)
                    var payments = await _context.TblSubscriptionPayments
                        .Where(p => p.CompanyId == request.CompanyId)
                        .ToListAsync();
                    if (payments != null && payments.Count > 0)
                    {
                        var now = DateTime.UtcNow;
                        foreach (var p in payments)
                        {
                            p.PaymentStatus = "reset";
                            p.VerificationStatus = "pending";
                            p.GatewayOrderId = null;
                            p.GatewayPaymentId = null;
                            p.GatewaySignature = null;
                            p.FailureReason = null;
                            p.PaymentDate = null;
                            p.AccessStartDate = null;
                            p.AccessExpiryDate = null;
                            p.UpdatedDate = now;
                            p.Notes = (p.Notes ?? string.Empty) + " | reset by super_admin";
                        }
                    }

                    // Do NOT delete voucher usage records. Keep audit trail intact.
                }
                else
                {
                    company.UpdatedDate = DateTime.UtcNow;
                    company.UpdateIp = clientIp;
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                _logger?.LogInformation($"[COMPANY-STATUS] Company status changed to {request.Status}: {request.CompanyId}");
                response.Result = "pass";
                response.ErrorMessage = $"Company status changed to '{request.Status}' successfully";
                return response;
            }
            catch (Exception exTrans)
            {
                try { await transaction.RollbackAsync(); } catch { }
                _logger?.LogError($"[COMPANY-STATUS] Transaction failed: {exTrans}");
                response.Result = "fail";
                response.ErrorMessage = $"Failed to change company status (transaction): {exTrans.Message}. {exTrans.InnerException?.Message ?? string.Empty}";
                response.Data = null;
                return response;
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMPANY-STATUS] Exception: {ex}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to change company status: {ex.Message}. {ex.InnerException?.Message ?? string.Empty}";
            return response;
        }
    }

    /// <summary>
    /// Get company by ID
    /// </summary>
    public async Task<APIResponse> GetCompanyById(string companyId)
    {
        var response = new APIResponse();
        _logger?.LogInformation($"[COMPANY-GET] Request for company: {companyId}");

        try
        {
            if (string.IsNullOrWhiteSpace(companyId))
            {
                response.Result = "fail";
                response.ErrorMessage = "Company ID is required";
                return response;
            }

            var company = await _context.TblCompaniesImproved
                .FirstOrDefaultAsync(x => x.CompanyId == companyId);

            if (company == null)
            {
                _logger?.LogWarning($"[COMPANY-GET] Company not found: {companyId}");
                response.Result = "fail";
                response.ErrorMessage = "Company not found";
                return response;
            }

            var companyResponse = MapToResponse(company);
            response.Result = "pass";
            response.ErrorMessage = "Company retrieved successfully";
            response.Data = companyResponse;  // Fixed: Add the company data to response
            return response;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMPANY-GET] Exception: {ex.Message}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to retrieve company: {ex.Message}";
            return response;
        }
    }

    /// <summary>
    /// Get all companies (active and/or inactive) with optional search by name
    /// </summary>
    public async Task<APIResponse> GetAllCompanies(bool includeInactive = false, string? searchByName = null)
    {
        var response = new APIResponse();
        _logger?.LogInformation($"[COMPANY-LIST-ALL] Request received, includeInactive: {includeInactive}, searchByName: {searchByName}");

        try
        {
            IQueryable<TblCompanyImproved> query = _context.TblCompaniesImproved;

            if (!includeInactive)
            {
                query = query.Where(x => x.Status == "active");
            }

            // Filter by company name if provided
            if (!string.IsNullOrWhiteSpace(searchByName))
            {
                query = query.Where(x => x.Name.Contains(searchByName));
                _logger?.LogInformation($"[COMPANY-LIST-ALL] Filtering by company name: {searchByName}");
            }

            var companies = await query
                .OrderByDescending(x => x.CreatedDate)
                .ToListAsync();

            var companyList = companies.Select(c => new CompanyListResponse
            {
                CompanyId = c.CompanyId,
                Name = c.Name,
                Status = c.Status,
                EmailId = c.EmailId,
                MobileNo = c.MobileNo,
                GstNumber = c.GstNumber,
                CreatedDate = c.CreatedDate
            }).ToList();

            response.Result = "pass";
            response.ErrorMessage = $"Retrieved {companyList.Count} companies";
            response.Data = companyList;  // Fixed: Add the company list to response data
            return response;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMPANY-LIST-ALL] Exception: {ex.Message}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to retrieve companies: {ex.Message}";
            return response;
        }
    }

    /// <summary>
    /// Get only active companies
    /// </summary>
    public async Task<APIResponse> GetActiveCompanies()
    {
        return await GetAllCompanies(includeInactive: false);
    }

    /// <summary>
    /// Get companies according to requesting user's permissions
    /// - super_admin: returns all companies (delegates to GetAllCompanies)
    /// - admin: returns only the company associated with the admin user
    /// </summary>
    public async Task<APIResponse> GetCompaniesForUser(string username, bool includeInactive = false, string? searchByName = null)
    {
        var response = new APIResponse();
        try
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                response.Result = "fail";
                response.ErrorMessage = "Requester username is required";
                return response;
            }

            var requester = await _context.TblUsers.FirstOrDefaultAsync(u => u.Email == username || u.Username == username);
            if (requester == null)
            {
                response.Result = "fail";
                response.ErrorMessage = "Requester not found";
                return response;
            }

            if (string.Equals(requester.Role, "super_admin", StringComparison.OrdinalIgnoreCase))
            {
                // Super admin: return all companies
                return await GetAllCompanies(includeInactive, searchByName);
            }

            // If guest user: return the demo company only (COMP00000)
            if (string.Equals(requester.Role, "guest", StringComparison.OrdinalIgnoreCase))
            {
                const string demoCompanyId = "COMP00000";
                var demo = await _context.TblCompaniesImproved.FirstOrDefaultAsync(c => c.CompanyId == demoCompanyId);
                if (demo == null)
                {
                    response.Result = "pass";
                    response.ErrorMessage = "Demo company not found";
                    response.Data = new List<CompanyListResponse>();
                    return response;
                }

                var list = new List<CompanyListResponse>
                {
                    new CompanyListResponse
                    {
                        CompanyId = demo.CompanyId,
                        Name = demo.Name,
                        Status = demo.Status,
                        EmailId = demo.EmailId,
                        MobileNo = demo.MobileNo,
                        GstNumber = demo.GstNumber,
                        CreatedDate = demo.CreatedDate
                    }
                };

                response.Result = "pass";
                response.ErrorMessage = $"Retrieved {list.Count} companies";
                response.Data = list;
                return response;
            }

            // Admin: return only their associated company
            if (!string.Equals(requester.Role, "admin", StringComparison.OrdinalIgnoreCase))
            {
                response.Result = "fail";
                response.ErrorMessage = "Permission denied";
                return response;
            }

            if (string.IsNullOrWhiteSpace(requester.CompanyId))
            {
                response.Result = "pass";
                response.ErrorMessage = "No company associated with admin user";
                response.Data = new List<CompanyListResponse>();
                return response;
            }

            var company = await _context.TblCompaniesImproved.FirstOrDefaultAsync(c => c.CompanyId == requester.CompanyId);
            if (company == null)
            {
                response.Result = "pass";
                response.ErrorMessage = "No company found for admin user";
                response.Data = new List<CompanyListResponse>();
                return response;
            }

            // Apply name filter if provided
            if (!string.IsNullOrWhiteSpace(searchByName) && !company.Name.Contains(searchByName, StringComparison.OrdinalIgnoreCase))
            {
                response.Result = "pass";
                response.ErrorMessage = "No companies match the search criteria";
                response.Data = new List<CompanyListResponse>();
                return response;
            }

            var companyList = new List<CompanyListResponse>
            {
                new CompanyListResponse
                {
                    CompanyId = company.CompanyId,
                    Name = company.Name,
                    Status = company.Status,
                    EmailId = company.EmailId,
                    MobileNo = company.MobileNo,
                    GstNumber = company.GstNumber,
                    CreatedDate = company.CreatedDate
                }
            };

            response.Result = "pass";
            response.ErrorMessage = $"Retrieved {companyList.Count} companies";
            response.Data = companyList;
            return response;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMPANY-LIST-FOR-USER] Exception: {ex.Message}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to retrieve companies for user: {ex.Message}";
            return response;
        }
    }

    /// <summary>
    /// Get single company while enforcing requesting user's permissions
    /// - super_admin: allowed for any company
    /// - admin: allowed only for their own company
    /// </summary>
    public async Task<APIResponse> GetCompanyByIdForUser(string companyId, string username)
    {
        var response = new APIResponse();
        try
        {
            if (string.IsNullOrWhiteSpace(companyId))
            {
                response.Result = "fail";
                response.ErrorMessage = "Company ID is required";
                return response;
            }

            if (string.IsNullOrWhiteSpace(username))
            {
                response.Result = "fail";
                response.ErrorMessage = "Requester username is required";
                return response;
            }

            var requester = await _context.TblUsers.FirstOrDefaultAsync(u => u.Email == username || u.Username == username);
            if (requester == null)
            {
                response.Result = "fail";
                response.ErrorMessage = "Requester not found";
                return response;
            }

            if (string.Equals(requester.Role, "super_admin", StringComparison.OrdinalIgnoreCase))
            {
                return await GetCompanyById(companyId);
            }

            // Allow guest users to view the demo company only
            if (string.Equals(requester.Role, "guest", StringComparison.OrdinalIgnoreCase))
            {
                const string demoCompanyId = "COMP00000";
                if (string.Equals(companyId, demoCompanyId, StringComparison.OrdinalIgnoreCase))
                {
                    return await GetCompanyById(companyId);
                }
                response.Result = "fail";
                response.ErrorMessage = "Permission denied";
                return response;
            }

            // Admin users may view only their associated company
            if (!string.Equals(requester.Role, "admin", StringComparison.OrdinalIgnoreCase))
            {
                response.Result = "fail";
                response.ErrorMessage = "Permission denied";
                return response;
            }

            if (string.IsNullOrWhiteSpace(requester.CompanyId) || !string.Equals(requester.CompanyId, companyId, StringComparison.OrdinalIgnoreCase))
            {
                response.Result = "fail";
                response.ErrorMessage = "Permission denied: admin can view only their company";
                return response;
            }

            return await GetCompanyById(companyId);
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMPANY-GET-FOR-USER] Exception: {ex.Message}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to retrieve company: {ex.Message}";
            return response;
        }
    }

    /// <summary>
    /// Create a declaration for a company
    /// </summary>
    public async Task<APIResponse> CreateCompanyDeclaration(CreateCompanyDeclarationRequest request, string createdByUsername, string clientIp)
    {
        var response = new APIResponse();
        _logger?.LogInformation($"[COMP-DECL-CREATE] Request for company: {request?.CompanyId}");

        try
        {
            if (request == null || string.IsNullOrWhiteSpace(request.CompanyId) || string.IsNullOrWhiteSpace(request.Declaration))
            {
                response.Result = "fail";
                response.ErrorMessage = "CompanyId and Declaration are required";
                return response;
            }

            var companyExists = await _context.TblCompaniesImproved.AnyAsync(x => x.CompanyId == request.CompanyId);
            if (!companyExists)
            {
                response.Result = "fail";
                response.ErrorMessage = "Company not found";
                return response;
            }

            var entity = new TblCompanyDeclaration
            {
                CompanyId = request.CompanyId,
                Declaration = request.Declaration,
                Active = string.IsNullOrWhiteSpace(request.Active) ? "Y" : request.Active,
                CreatedDate = DateTime.UtcNow,
                CreateIp = clientIp
            };

            await _context.TblCompanyDeclarations.AddAsync(entity);
            await _context.SaveChangesAsync();

            response.Result = "pass";
            response.ErrorMessage = "Declaration created successfully";
            response.Data = new CompanyDeclarationResponse
            {
                RecId = entity.Rec_Id,
                CompanyId = entity.CompanyId,
                Declaration = entity.Declaration,
                Active = entity.Active,
                CreatedDate = entity.CreatedDate
            };

            return response;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMP-DECL-CREATE] Exception: {ex.Message}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to create declaration: {ex.Message}";
            return response;
        }
    }

    /// <summary>
    /// Update a company declaration
    /// </summary>
    public async Task<APIResponse> UpdateCompanyDeclaration(UpdateCompanyDeclarationRequest request, string updatedByUsername, string clientIp)
    {
        var response = new APIResponse();
        _logger?.LogInformation($"[COMP-DECL-UPDATE] Request for RecId: {request?.RecId}");

        try
        {
            if (request == null || request.RecId <= 0)
            {
                response.Result = "fail";
                response.ErrorMessage = "Valid RecId is required";
                return response;
            }

            var entity = await _context.TblCompanyDeclarations.FirstOrDefaultAsync(x => x.Rec_Id == request.RecId);
            if (entity == null)
            {
                response.Result = "fail";
                response.ErrorMessage = "Declaration not found";
                return response;
            }

            if (!string.IsNullOrWhiteSpace(request.Declaration)) entity.Declaration = request.Declaration;
            if (!string.IsNullOrWhiteSpace(request.Active)) entity.Active = request.Active;

            entity.UpdatedDate = DateTime.UtcNow;
            entity.UpdateIp = clientIp;

            await _context.SaveChangesAsync();

            response.Result = "pass";
            response.ErrorMessage = "Declaration updated successfully";
            return response;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMP-DECL-UPDATE] Exception: {ex.Message}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to update declaration: {ex.Message}";
            return response;
        }
    }

    /// <summary>
    /// Delete a company declaration
    /// </summary>
    public async Task<APIResponse> DeleteCompanyDeclaration(int recId, string deletedByUsername, string clientIp)
    {
        var response = new APIResponse();
        _logger?.LogInformation($"[COMP-DECL-DELETE] Request for RecId: {recId}");

        try
        {
            if (recId <= 0)
            {
                response.Result = "fail";
                response.ErrorMessage = "Valid RecId is required";
                return response;
            }

            var entity = await _context.TblCompanyDeclarations.FirstOrDefaultAsync(x => x.Rec_Id == recId);
            if (entity == null)
            {
                response.Result = "fail";
                response.ErrorMessage = "Declaration not found";
                return response;
            }

            _context.TblCompanyDeclarations.Remove(entity);
            await _context.SaveChangesAsync();

            response.Result = "pass";
            response.ErrorMessage = "Declaration deleted successfully";
            return response;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMP-DECL-DELETE] Exception: {ex.Message}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to delete declaration: {ex.Message}";
            return response;
        }
    }

    /// <summary>
    /// Get declarations for a company
    /// </summary>
    public async Task<APIResponse> GetCompanyDeclarations(string companyId)
    {
        var response = new APIResponse();
        _logger?.LogInformation($"[COMP-DECL-LIST] Request for company: {companyId}");

        try
        {
            if (string.IsNullOrWhiteSpace(companyId))
            {
                response.Result = "fail";
                response.ErrorMessage = "Company ID is required";
                return response;
            }

            var list = await _context.TblCompanyDeclarations
                .Where(x => x.CompanyId == companyId)
                // Order by CreatedDate nulls last
                .OrderByDescending(x => x.CreatedDate.HasValue)
                .ThenByDescending(x => x.CreatedDate)
                .ToListAsync();

            var dtoList = list.Select(d => new CompanyDeclarationResponse
            {
                RecId = d.Rec_Id,
                CompanyId = d.CompanyId,
                Declaration = d.Declaration,
                Active = d.Active,
                CreatedDate = d.CreatedDate,
                UpdatedDate = d.UpdatedDate
            }).ToList();

            response.Result = "pass";
            response.ErrorMessage = $"Retrieved {dtoList.Count} declarations";
            response.Data = dtoList;
            return response;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMP-DECL-LIST] Exception: {ex.Message}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to retrieve declarations: {ex.Message}";
            return response;
        }
    }

    // Helper Methods

    /// <summary>
    /// Generate new company ID using UniqueKeyTracker
    /// Format: COMP001, COMP002, etc.
    /// </summary>
    private async Task<string> GenerateCompanyId()
    {
        try
        {
            var tracker = await _context.TblUniqueKeyGenerators
                .FirstOrDefaultAsync(x => x.Prefix == "COMP");

            if (tracker == null)
            {
                _logger?.LogError($"[COMPANY-ID-GEN] COMP prefix not found in UniqueKeyTracker");
                return null;
            }

            tracker.LastNumber += 1;
            await _context.SaveChangesAsync();

            return $"COMP{tracker.LastNumber}";
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMPANY-ID-GEN] Exception: {ex.Message}");
            return null;
        }
    }
    private static string NormalizeSalesInvoiceRateMode(string? value)
    {
        return string.Equals(value, "with_tax", StringComparison.OrdinalIgnoreCase)
            ? "with_tax"
            : "without_tax";
    }

    private static string NormalizeInvoiceDisplayNumberMode(string? value)
        => string.Equals(value, "auto", StringComparison.OrdinalIgnoreCase) ? "auto" : "manual";

    private static string NormalizeInvoiceDisplayNumberPrefix(string? value, string companyId)
        => string.IsNullOrWhiteSpace(value) ? companyId : new string(value.Trim().ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static string NormalizeDiscountMode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "none";
        var normalized = value.Trim();
        return normalized.ToLowerInvariant() switch
        {
            "itemwise" => "itemwise",
            "invoicewise" => "invoicewise",
            "both" => "both",
            _ => "none"
        };
    }

    private static string NormalizeDiscountType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "percentage";
        return value.Trim().Equals("manual", StringComparison.OrdinalIgnoreCase) ? "manual" : "percentage";
    }

    private static string NormalizeCurrencyNumberFormat(string? value)
        => string.Equals(value, "en-US", StringComparison.OrdinalIgnoreCase) ? "en-US" : "en-IN";

    private static string NormalizeInvoicePdfFileNameFormat(string? value)
        => string.Equals(value, "company_invoice_unique", StringComparison.OrdinalIgnoreCase)
            ? "company_invoice_unique"
            : "company_year_display";

    /// <summary>
    /// Map TblCompanyImproved to CompanyResponse DTO
    /// </summary>
    private CompanyResponse MapToResponse(TblCompanyImproved company)
    {
        return new CompanyResponse
        {
            CompanyId = company.CompanyId,
            Name = company.Name,
            Status = company.Status,
            EmailId = company.EmailId,
            MobileNo = company.MobileNo,
            AlternateMobile = company.AlternateMobile,
            AddressDetails = company.AddressDetails,
            CountryCode = company.CountryCode,
            CountryName = company.CountryName,
            StateCode = company.StateCode,
            StateName = company.StateName,
            GstNumber = company.GstNumber,
            BankName = company.BankName,
            AccountNumber = company.AccountNumber,
            Ifsc = company.Ifsc,
            AccountAddress = company.AccountAddress,
            SalesInvoiceRateMode = NormalizeSalesInvoiceRateMode(company.SalesInvoiceRateMode),
            DefaultProductCategoryCode = company.DefaultProductCategoryCode,
            InvoiceDisplayNumberMode = NormalizeInvoiceDisplayNumberMode(company.InvoiceDisplayNumberMode),
            InvoiceDisplayNumberPrefix = NormalizeInvoiceDisplayNumberPrefix(company.InvoiceDisplayNumberPrefix, company.CompanyId),
            DiscountMode = NormalizeDiscountMode(company.DiscountMode),
            DiscountType = NormalizeDiscountType(company.DiscountType),
            DiscountValue = company.DiscountValue,
            CurrencyNumberFormat = NormalizeCurrencyNumberFormat(company.CurrencyNumberFormat),
            InvoicePdfFileNameFormat = NormalizeInvoicePdfFileNameFormat(company.InvoicePdfFileNameFormat),
            ShowActionPreview = company.ShowActionPreview,
            ShowActionPdf = company.ShowActionPdf,
            ShowActionPosPrint = company.ShowActionPosPrint,
            ShowActionPosPreview = company.ShowActionPosPreview,
            ShowActionEmail = company.ShowActionEmail,
            ShowActionWhatsApp = company.ShowActionWhatsApp,
            ShowActionStatement = company.ShowActionStatement,
            CreatedDate = company.CreatedDate,
            UpdatedDate = company.UpdatedDate,
            UniqueKeyID = company.UniqueKeyID
        };
    }
}

