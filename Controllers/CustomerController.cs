using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using store_app_apis.Modal;
using store_app_apis.Repos.Models;
using store_app_apis.Service;
using System.Data;
using System.IO;
using System.Security.Claims;

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class CustomerController : ControllerBase
    {
        private readonly ICustomerService service;
        private readonly ICustomerLedgerService _ledgerService;
        private readonly IWebHostEnvironment environment;
        private readonly ILogger<CustomerController> _logger;

        public CustomerController(
            ICustomerService service, 
            ICustomerLedgerService ledgerService,
            IWebHostEnvironment environment,
            ILogger<CustomerController> logger)
        {
            this.service = service;
            this._ledgerService = ledgerService;
            this.environment = environment;
            this._logger = logger;
        }
        // This is syncronuous programming  
        //[HttpGet]
        //public IActionResult Get()
        //{
        //    var data = this.service.Getall();
        //    if (data == null || data.Count == 0)
        //    {
        //        return NotFound();
        //    }
        //    return Ok(data);
        //}
        // This is Asynchronous Programming
        // If we want to impliment for a perticular action method 
        // [AllowAnonymous] // Site is not secure : It is just like a open API
        //[EnableCors("corspolicy1")]
        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll()
        {
            var companyId = User.FindFirst("CompanyId")?.Value;
            var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);
            var data = await this.service.Getall(companyId, isSuper);
            if (data == null || data.Count == 0)
            {
                return NotFound();
            }
            return Ok(data);
        }

        [DisableRateLimiting]
        [HttpGet("GetByUniqueKeyID")]
        public async Task<IActionResult> GetByUniqueKeyID(string code)
        {
            var companyId = User.FindFirst("CompanyId")?.Value;
            var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);
            var data = await this.service.GetByUniqueKeyID(code, companyId, isSuper);
            if (data == null)
            {
                return NotFound();
            }
            return Ok(data);
        }

        //[Authorize(Roles = "admin,super_admin")]
        [HttpPost("Create")]
        public async Task<IActionResult> Create(CustomerDTO _data)
        {
            // Block super_admin from creating customers
            var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            if (string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase))
            {
                var errorResult = new { Result = "fail", Message = "super_admin role cannot create customers" };
                return Ok(errorResult);
            }

            var companyId = User.FindFirst("CompanyId")?.Value;
            var result = await this.service.Create(_data, companyId);
            return Ok(result);
        }

        //[Authorize(Roles = "admin,super_admin")]
        [HttpPut("Update")]
        public async Task<IActionResult> Update(CustomerDTO _data, string code)
        {
            var companyId = User.FindFirst("CompanyId")?.Value;
            var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);
            var data = await this.service.Update(_data, code, companyId, isSuper);
            return Ok(data);
        }

        [HttpDelete("Remove")]
        public async Task<IActionResult> Remove(string code)
        {
            var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);
            
            // Block super_admin from deleting customers
            if (isSuper)
            {
                var errorResult = new { Result = "fail", Message = "super_admin role cannot delete customers" };
                return Ok(errorResult);
            }

            var companyId = User.FindFirst("CompanyId")?.Value;
            var data = await this.service.Remove(code, companyId, isSuper);
            return Ok(data);
        }
        [HttpGet("Exportexcel")]
        public async Task<IActionResult> Exportexcel()
        {
            try
            {
                string filepath = GetFilePath();
                string excelpath = filepath + "\\Customer.xlsx";
                DataTable dt = new DataTable();
                dt.Columns.Add("UniqueKeyID", typeof(string));
                dt.Columns.Add("Name", typeof(string));
                dt.Columns.Add("Email", typeof(string));
                dt.Columns.Add("Phone", typeof(string));
                dt.Columns.Add("IsActive", typeof(int));
                dt.Columns.Add("AddressDetails", typeof(string));
                dt.Columns.Add("CountryCode", typeof(string));
                dt.Columns.Add("CountryName", typeof(string));
                dt.Columns.Add("StateCode", typeof(string));
                dt.Columns.Add("StateName", typeof(string));
                dt.Columns.Add("MobileNo", typeof(string));
                dt.Columns.Add("AlternateMobile", typeof(string));
                dt.Columns.Add("CustomerCompany", typeof(string));
                dt.Columns.Add("GstNumber", typeof(string));
                dt.Columns.Add("CreateDate", typeof(DateTime));
                dt.Columns.Add("CreateIp", typeof(string));
                dt.Columns.Add("UpdateDate", typeof(DateTime));
                dt.Columns.Add("UpdateIp", typeof(string));
                var data = await this.service.Getall(null, true);
                if (data != null && data.Count > 0)
                {
                    data.ForEach(item =>
                    {
                        dt.Rows.Add(
                            item.UniqueKeyID,
                            item.Name,
                            item.Email,
                            item.Phone,
                            item.IsActive,
                            item.AddressDetails,
                            item.CountryName,
                            item.StateName,
                            item.MobileNo,
                            item.AlternateMobile,
                            item.customer_company,
                            item.gst_number,
                            item.CreateDate,
                            item.UpdateIp
                        );
                    });
                }
                using (XLWorkbook wb = new XLWorkbook())
                {
                    wb.Worksheets.Add(dt, "Customer");
                    using (MemoryStream stream = new MemoryStream())
                    {
                        wb.SaveAs(stream);
                        if (System.IO.File.Exists(excelpath))
                        {
                            System.IO.File.Delete(excelpath);
                        }
                        wb.SaveAs(excelpath);
                        stream.Close(); // Explicitly close the stream
                        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Customer.xlsx");
                    }
                }
            }
            catch (Exception ex)
            {
                return NotFound();
            }
        }

        [NonAction]
        private string GetFilePath()
        {
            return this.environment.WebRootPath + "\\Export" ;
        }
    }
}
