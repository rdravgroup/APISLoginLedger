using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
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
            this.service      = service;
            this._ledgerService = ledgerService;
            this.environment  = environment;
            this._logger      = logger;
        }

        // ── Role helpers ──────────────────────────────────────────────────────

        /// <summary>
        /// Resolves role flags from the JWT claim.
        /// super_duper_admin = read-only, sees all companies without selecting.
        /// super_admin       = acts on behalf of a selected company.
        /// </summary>
        private (bool isSuper, bool isSuperDuper, string? tokenCompanyId) GetRoleInfo()
        {
            var tokenCompanyId = User.FindFirst("CompanyId")?.Value;
            var role = (User.FindFirst(ClaimTypes.Role)?.Value ?? "").ToLowerInvariant().Replace("-", "_");
            bool isSuperDuper = role == "super_duper_admin" || role == "superduper";
            bool isSuper      = isSuperDuper || role == "super_admin" || role == "superadmin";
            return (isSuper, isSuperDuper, tokenCompanyId);
        }

        private string? EffectiveCompanyIdForRead(string? requestedCompanyId, bool isSuper, string? tokenCompanyId)
        {
            if (isSuper)
                return !string.IsNullOrWhiteSpace(requestedCompanyId) ? requestedCompanyId : null;
            return tokenCompanyId;
        }

        // ── Endpoints ─────────────────────────────────────────────────────────

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll(string companyId = null)
        {
            var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
            // super_duper: returns all companies when no filter; super_admin: same; regular: own company only
            var effectiveCompanyId = EffectiveCompanyIdForRead(companyId, isSuper, tokenCompanyId);
            var data = await this.service.Getall(effectiveCompanyId, isSuper);
            if (data == null || data.Count == 0) return NotFound();
            return Ok(data);
        }

        [HttpPost("EnsureCashCustomer")]
        public async Task<IActionResult> EnsureCashCustomer(string companyId = null)
        {
            var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
            if (isSuperDuper)
                return Ok(new { Result = "fail", Message = "super_duper_admin role is read-only." });

            var effectiveCompanyId = isSuper ? companyId : tokenCompanyId;
            if (string.IsNullOrWhiteSpace(effectiveCompanyId))
                return Ok(new { Result = "fail", Message = "A company is required." });

            return Ok(await service.EnsureCashCustomer(effectiveCompanyId));
        }

        [DisableRateLimiting]
        [HttpGet("GetByUniqueKeyID")]
        public async Task<IActionResult> GetByUniqueKeyID(string code, string companyId = null)
        {
            var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
            var effectiveCompanyId = EffectiveCompanyIdForRead(companyId, isSuper, tokenCompanyId);
            var data = await this.service.GetByUniqueKeyID(code, effectiveCompanyId, isSuper);
            if (data == null) return NotFound();
            return Ok(data);
        }

        [HttpPost("Create")]
        public async Task<IActionResult> Create(CustomerDTO _data, string companyId = null)
        {
            var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();

            // super_duper_admin is read-only
            if (isSuperDuper)
                return Ok(new { Result = "fail", Message = "super_duper_admin role is read-only. Customer creation is not permitted." });

            // super_admin must provide a company for writes
            if (isSuper && string.IsNullOrWhiteSpace(companyId))
                return Ok(new { Result = "fail", Message = "super_admin must select a company before creating customers" });

            var effectiveCompanyId = isSuper ? companyId : tokenCompanyId;
            var result = await this.service.Create(_data, effectiveCompanyId);
            return Ok(result);
        }

        [HttpPut("Update")]
        public async Task<IActionResult> Update(CustomerDTO _data, string code, string companyId = null)
        {
            var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();

            if (isSuperDuper)
                return Ok(new { Result = "fail", Message = "super_duper_admin role is read-only. Customer update is not permitted." });

            var effectiveCompanyId = EffectiveCompanyIdForRead(companyId, isSuper, tokenCompanyId);
            var data = await this.service.Update(_data, code, effectiveCompanyId, isSuper);
            return Ok(data);
        }

        [HttpDelete("Remove")]
        public async Task<IActionResult> Remove(string code, string companyId = null)
        {
            var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();

            if (isSuperDuper)
                return Ok(new { Result = "fail", Message = "super_duper_admin role is read-only. Customer deletion is not permitted." });

            if (isSuper && string.IsNullOrWhiteSpace(companyId))
                return Ok(new { Result = "fail", Message = "super_admin must select a company before deleting customers" });

            var effectiveCompanyId = isSuper ? companyId : tokenCompanyId;
            var data = await this.service.Remove(code, effectiveCompanyId, isSuper);
            return Ok(data);
        }

        /// <summary>
        /// FIXED: Was calling Getall(null, true) — leaked all companies' data to any authenticated user.
        /// Now respects the caller's effective company scope.
        /// </summary>
        [HttpGet("Exportexcel")]
        public async Task<IActionResult> Exportexcel(string companyId = null)
        {
            try
            {
                var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();
                // Use effective company — non-super users only export their own company's customers
                var effectiveCompanyId = EffectiveCompanyIdForRead(companyId, isSuper, tokenCompanyId);
                var data = await this.service.Getall(effectiveCompanyId, isSuper);

                string filepath  = GetFilePath();
                string excelpath = filepath + "\\Customer.xlsx";

                DataTable dt = new DataTable();
                dt.Columns.Add("UniqueKeyID",     typeof(string));
                dt.Columns.Add("Name",            typeof(string));
                dt.Columns.Add("Email",           typeof(string));
                dt.Columns.Add("Phone",           typeof(string));
                dt.Columns.Add("IsActive",        typeof(int));
                dt.Columns.Add("AddressDetails",  typeof(string));
                dt.Columns.Add("CountryCode",     typeof(string));
                dt.Columns.Add("CountryName",     typeof(string));
                dt.Columns.Add("StateCode",       typeof(string));
                dt.Columns.Add("StateName",       typeof(string));
                dt.Columns.Add("MobileNo",        typeof(string));
                dt.Columns.Add("AlternateMobile", typeof(string));
                dt.Columns.Add("CustomerCompany", typeof(string));
                dt.Columns.Add("GstNumber",       typeof(string));
                dt.Columns.Add("CreateDate",      typeof(DateTime));
                dt.Columns.Add("CreateIp",        typeof(string));
                dt.Columns.Add("UpdateDate",      typeof(DateTime));
                dt.Columns.Add("UpdateIp",        typeof(string));

                if (data != null && data.Count > 0)
                {
                    data.ForEach(item => dt.Rows.Add(
                        item.UniqueKeyID, item.Name, item.Email, item.Phone,
                        item.IsActive,
                        item.AddressDetails, item.CountryCode, item.CountryName,
                        item.StateCode, item.StateName,
                        item.MobileNo, item.AlternateMobile,
                        item.customer_company, item.gst_number,
                        item.CreateDate, item.CreateIp,
                        item.UpdateDate, item.UpdateIp));
                }

                using (XLWorkbook wb = new XLWorkbook())
                {
                    wb.Worksheets.Add(dt, "Customer");
                    using (MemoryStream stream = new MemoryStream())
                    {
                        wb.SaveAs(stream);
                        if (System.IO.File.Exists(excelpath)) System.IO.File.Delete(excelpath);
                        wb.SaveAs(excelpath);
                        stream.Close();
                        return File(stream.ToArray(),
                            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                            "Customer.xlsx");
                    }
                }
            }
            catch (Exception)
            {
                return NotFound();
            }
        }

        [NonAction]
        private string GetFilePath() => this.environment.WebRootPath + "\\Export";
    }
}
