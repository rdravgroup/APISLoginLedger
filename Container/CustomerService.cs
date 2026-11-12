using AutoMapper;
using DocumentFormat.OpenXml.InkML;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using store_app_apis.Service;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace store_app_apis.Container
{
    /// <summary>
    ///  This is Implimentation class of ICustomerService
    /// </summary>
    public class CustomerService : ICustomerService
    {



        ////await UniqueKeyGenerator.ResetKeyCounterAsync(context, "CUST"); // Resets Customer Key
        ////await UniqueKeyGenerator.ResetKeyCounterAsync(context, "EMP");  // Resets Employee Key


        private readonly StoreAppContext context;
        private readonly IMapper mapper;
        private readonly ILogger<CustomerService> logger;  // Inject Illoger for logging
        // Constractor 
        public CustomerService(StoreAppContext _context, IMapper mapper, ILogger<CustomerService> logger)
        {
            this.context = _context;
            this.mapper = mapper;
            this.logger = logger;
        }
        public async Task<APIResponse> Create(CustomerDTO data, string? companyId)
        {
            APIResponse response = new APIResponse();
            try
            {
                this.logger.LogInformation("Create Method Called");

                var newCustomer = new TblCustomer
                {
                    Name = data.Name,
                    Email = data.Email,
                    Phone = data.Phone,
                    IsActive = data.IsActive,
                    AddressDetails = data.AddressDetails,
                    UpdateDate = data.UpdateDate,
                    UpdateIp = data.UpdateIp,
                    CreateIp = data.CreateIp,
                    UniqueKeyID = await UniqueKeyGenerator.GenerateKeyAsync(context, "CUST"),
                    CountryCode = data.CountryCode,
                    CountryName = data.CountryName,
                    StateCode = data.StateCode,
                    StateName = data.StateName,
                    MobileNo = data.MobileNo,
                    AlternateMobile = data.AlternateMobile,
                    customer_company = data.customer_company,
                    gst_number = data.gst_number
                    ,CompanyId = companyId
                };

                await this.context.TblCustomers.AddAsync(newCustomer);  // ✅ Use correct entity name
                await this.context.SaveChangesAsync();

                response.responseCode = 201;
                response.Result = "pass";
                response.Data = new
                {
                    uniqueKeyID = newCustomer.UniqueKeyID,
                    name = newCustomer.Name,
                    customer_company = newCustomer.customer_company,
                    mobileNo = newCustomer.MobileNo,
                    phone = newCustomer.Phone,
                    email = newCustomer.Email,
                    addressDetails = newCustomer.AddressDetails,
                    companyId = newCustomer.CompanyId
                };
            }
            catch (Exception ex)
            {
                response.responseCode = 400;
                response.ErrorMessage = ex.Message;
                this.logger.LogError(ex.Message, ex);
            }
            return response;
        }

        public async Task<APIResponse> EnsureCashCustomer(string companyId)
        {
            var response = new APIResponse();
            try
            {
                var normalizedCompanyId = companyId.Trim().ToUpperInvariant();
                var cashCode = $"{normalizedCompanyId}-CASH";
                var customer = await context.TblCustomers
                    .FirstOrDefaultAsync(c => c.CompanyId == companyId && c.UniqueKeyID == cashCode);

                if (customer == null)
                {
                    customer = new TblCustomer
                    {
                        UniqueKeyID = cashCode,
                        Name = cashCode,
                        customer_company = cashCode,
                        CompanyId = companyId,
                        IsActive = true,
                        CreateDate = DateTime.UtcNow,
                        UpdateDate = DateTime.UtcNow
                    };
                    await context.TblCustomers.AddAsync(customer);
                    await context.SaveChangesAsync();
                }

                response.responseCode = 200;
                response.Result = "pass";
                response.Data = new
                {
                    uniqueKeyID = customer.UniqueKeyID,
                    name = customer.Name,
                    customer_company = customer.customer_company,
                    companyId = customer.CompanyId
                };
            }
            catch (Exception ex)
            {
                response.responseCode = 400;
                response.ErrorMessage = ex.Message;
                logger.LogError(ex, "Error ensuring CASH customer for company {CompanyId}", companyId);
            }
            return response;
        }

        public async Task<List<CustomerDTO>> Getall(string? companyId, bool isSuperAdmin = false)
        {
            try
            {
                this.logger.LogInformation("Getall Method Called");
                IQueryable<TblCustomer> query = this.context.TblCustomers.AsNoTracking();
                if (!isSuperAdmin)
                {
                    if (string.IsNullOrWhiteSpace(companyId))
                    {
                        return new List<CustomerDTO>();
                    }
                    query = query.Where(c => c.CompanyId == companyId);
                }

                var _data = await query.ToListAsync();

                var _response = _data.Select(c => new CustomerDTO
                {
                    Rec_Id = c.Rec_Id,
                    Name = c.Name,
                    Email = c.Email,
                    Phone = c.Phone,
                    IsActive = c.IsActive,
                    AddressDetails = c.AddressDetails,
                    CountryCode = c.CountryCode,
                    CountryName = c.CountryName,
                    StateCode = c.StateCode,
                    StateName = c.StateName,
                    MobileNo = c.MobileNo,
                    AlternateMobile = c.AlternateMobile,
                    customer_company = c.customer_company,
                    gst_number = c.gst_number,
                    CreateDate = c.CreateDate,
                    UpdateDate = c.UpdateDate,
                    CreateIp = c.CreateIp,
                    UpdateIp = c.UpdateIp,
                    UniqueKeyID = c.UniqueKeyID
                }).ToList();

                return _response;
            }
            catch (Exception ex)
            {
                this.logger.LogError(ex, "Error in CustomerService.Getall");
                return new List<CustomerDTO>();
            }
        }
        public async Task<CustomerDTO> GetByUniqueKeyID(string UKID, string? companyId, bool isSuperAdmin = false)
        {
            try
            {
                this.logger.LogInformation($"Fetching customer with UniqueKeyID: {UKID}");
                IQueryable<TblCustomer> query = this.context.TblCustomers.Where(c => c.UniqueKeyID == UKID);
                if (!isSuperAdmin)
                {
                    if (string.IsNullOrWhiteSpace(companyId)) return new CustomerDTO();
                    query = query.Where(c => c.CompanyId == companyId);
                }
                var entity = await query.FirstOrDefaultAsync();
                var dto = this.mapper.Map<CustomerDTO>(entity);
                return dto;
            }
            catch (Exception ex)
            {
                this.logger.LogError(ex, "Error in CustomerService.GetByUniqueKeyID for UKID: {UKID}", UKID);
                return new CustomerDTO();
            }
        }

        public async Task<APIResponse> Remove(string code, string? companyId, bool isSuperAdmin = false)
        {
            APIResponse response = new APIResponse();
            try
            {
                //TblCustomer _customer = this.mapper.Map<Customermodal, TblCustomer>(data);
                //await this.context.TblCustomers.AddAsync(_customer);
                //await this.context.SaveChangesAsync();
                IQueryable<TblCustomer> query = this.context.TblCustomers.Where(c => c.UniqueKeyID == code);
                if (!isSuperAdmin)
                {
                    if (string.IsNullOrWhiteSpace(companyId))
                    {
                        response.responseCode = 404;
                        response.ErrorMessage = "Data Not Found";
                        return response;
                    }
                    query = query.Where(c => c.CompanyId == companyId);
                }
                var _customer = await query.FirstOrDefaultAsync();
                ;
                if (_customer != null)
                {
                    this.context.TblCustomers.Remove(_customer);
                    await this.context.SaveChangesAsync();

                    response.responseCode = 200;
                    response.Result = "pass";
                }
                else
                {
                    response.responseCode = 404;
                    response.ErrorMessage = "Data Not Found";
                }

                // return new APIResponse { Status = true, Message = "Record Created Successfully" };
            }
            catch (System.Exception ex)
            {
                this.logger.LogError(ex, "Error in CustomerService.Remove for code: {Code}", code);
                response.responseCode = 400;
                response.ErrorMessage = ex.Message;
            }
            return response;
        }

        public async Task<APIResponse> Update(CustomerDTO data, string UKID, string? companyId, bool isSuperAdmin = false)
        {
            APIResponse response = new APIResponse();
            try
            {
                //TblCustomer _customer = this.mapper.Map<Customermodal, TblCustomer>(data);
                //await this.context.TblCustomers.AddAsync(_customer);
                //await this.context.SaveChangesAsync();
                //var _customer = await this.context.TblCustomers.FindAsync(UKID);
                IQueryable<TblCustomer> query = this.context.TblCustomers.Where(c => c.UniqueKeyID == UKID);
                if (!isSuperAdmin)
                {
                    if (string.IsNullOrWhiteSpace(companyId))
                    {
                        response.responseCode = 404;
                        response.ErrorMessage = "Data Not Found";
                        return response;
                    }
                    query = query.Where(c => c.CompanyId == companyId);
                }
                var _customer = await query.FirstOrDefaultAsync();
                if (_customer != null)
                {
                    _customer.Name = data.Name;
                    _customer.Email = data.Email;
                    _customer.Phone = data.Phone;
                    _customer.IsActive = data.IsActive;
                    _customer.AddressDetails = data.AddressDetails;
                    _customer.CountryCode = data.CountryCode;
                    _customer.CountryName = data.CountryName;
                    _customer.StateCode = data.StateCode;
                    _customer.StateName = data.StateName;
                    _customer.MobileNo = data.MobileNo;
                    _customer.AlternateMobile = data.AlternateMobile;
                    _customer.customer_company = data.customer_company;
                    _customer.gst_number = data.gst_number;
                    _customer.CreateIp = data.CreateIp; // Assuming CreateIp is not updated
                    _customer.CreateDate = data.CreateDate; // Assuming CreateDate is not updated
                    // Update only the fields that are allowed to be updated
                    _customer.UpdateDate = data.UpdateDate ?? DateTime.UtcNow; // Use provided date or current date (UTC)
                    _customer.UpdateIp = data.UpdateIp;
                    await this.context.SaveChangesAsync();

                    response.responseCode = 200;
                    response.Result = "pass";
                }
                else
                {
                    response.responseCode = 404;
                    response.ErrorMessage = "Data Not Found";
                }

                // return new APIResponse { Status = true, Message = "Record Created Successfully" };
            }
            catch (System.Exception ex)
            {
                this.logger.LogError(ex, "Error in CustomerService.Update for UKID: {UKID}", UKID);
                response.responseCode = 400;
                response.ErrorMessage = ex.Message;
            }
            return response;
        }
    }
}
