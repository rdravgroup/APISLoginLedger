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

            // Create new company
            var company = new TblCompanyImproved
            {
                CompanyId = companyId,
                Name = request.Name,
                Status = "active",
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
                CreatedDate = DateTime.UtcNow,
                CreateIp = clientIp
            };

            await _context.TblCompaniesImproved.AddAsync(company);
            await _context.SaveChangesAsync();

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

            // Update fields (only if provided)
            if (!string.IsNullOrWhiteSpace(request.Name))
                company.Name = request.Name;
            if (!string.IsNullOrWhiteSpace(request.EmailId))
                company.EmailId = request.EmailId;
            if (!string.IsNullOrWhiteSpace(request.MobileNo))
                company.MobileNo = request.MobileNo;
            if (!string.IsNullOrWhiteSpace(request.AlternateMobile))
                company.AlternateMobile = request.AlternateMobile;
            if (!string.IsNullOrWhiteSpace(request.AddressDetails))
                company.AddressDetails = request.AddressDetails;
            if (!string.IsNullOrWhiteSpace(request.CountryCode))
                company.CountryCode = request.CountryCode;
            if (!string.IsNullOrWhiteSpace(request.CountryName))
                company.CountryName = request.CountryName;
            if (!string.IsNullOrWhiteSpace(request.StateCode))
                company.StateCode = request.StateCode;
            if (!string.IsNullOrWhiteSpace(request.StateName))
                company.StateName = request.StateName;
            if (!string.IsNullOrWhiteSpace(request.GstNumber))
                company.GstNumber = request.GstNumber;
            if (!string.IsNullOrWhiteSpace(request.BankName))
                company.BankName = request.BankName;
            if (!string.IsNullOrWhiteSpace(request.AccountNumber))
                company.AccountNumber = request.AccountNumber;
            if (!string.IsNullOrWhiteSpace(request.Ifsc))
                company.Ifsc = request.Ifsc;
            if (!string.IsNullOrWhiteSpace(request.AccountAddress))
                company.AccountAddress = request.AccountAddress;

            company.UpdatedDate = DateTime.UtcNow;
            company.UpdateIp = clientIp;

            await _context.SaveChangesAsync();

            _logger?.LogInformation($"[COMPANY-UPDATE] Company updated successfully: {request.CompanyId}");
            response.Result = "pass";
            response.ErrorMessage = $"Company '{company.Name}' updated successfully";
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
                _logger?.LogWarning($"[COMPANY-STATUS] Invalid company ID");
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

            // Validate status value
            if (request.Status != "active" && request.Status != "inactive")
            {
                _logger?.LogWarning($"[COMPANY-STATUS] Invalid status: {request.Status}");
                response.Result = "fail";
                response.ErrorMessage = "Status must be 'active' or 'inactive'";
                return response;
            }

            // Check if already in desired status
            if (company.Status == request.Status)
            {
                _logger?.LogInformation($"[COMPANY-STATUS] Company already in {request.Status} status");
                response.Result = "fail";
                response.ErrorMessage = $"Company is already {request.Status}";
                return response;
            }

            company.Status = request.Status;
            company.UpdatedDate = DateTime.UtcNow;
            company.UpdateIp = clientIp;

            await _context.SaveChangesAsync();

            _logger?.LogInformation($"[COMPANY-STATUS] Company status changed to {request.Status}: {request.CompanyId}");
            response.Result = "pass";
            response.ErrorMessage = $"Company status changed to '{request.Status}' successfully";
            return response;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[COMPANY-STATUS] Exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
            response.Result = "fail";
            response.ErrorMessage = $"Failed to change company status: {ex.Message}";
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
            CreatedDate = company.CreatedDate,
            UpdatedDate = company.UpdatedDate,
            UniqueKeyID = company.UniqueKeyID
        };
    }
}
