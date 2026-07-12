using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Helper;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Security.Claims;

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ProductController : ControllerBase
    {
        private readonly IProductService      _container;
        private readonly IWebHostEnvironment  environment;
        private readonly Repos.StoreAppContext context;

        public ProductController(
            IWebHostEnvironment environment,
            Repos.StoreAppContext context,
            IProductService container)
        {
            this.environment = environment;
            this.context     = context;
            _container       = container;
        }

        // ── Role helpers ──────────────────────────────────────────────────────

        /// <summary>
        /// Resolves role flags from the JWT claim.
        /// super_duper_admin = read-only, sees all companies without selecting one.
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

        /// <summary>
        /// Effective company for READ operations.
        /// - super / super_duper with explicit companyId → filter to that company.
        /// - super / super_duper with no companyId     → null (return all companies).
        /// - regular user                               → always their own company.
        /// </summary>
        private string? EffectiveCompanyIdForRead(string? requestedCompanyId, bool isSuper, string? tokenCompanyId)
        {
            if (isSuper)
                return !string.IsNullOrWhiteSpace(requestedCompanyId) ? requestedCompanyId : null;
            return tokenCompanyId;
        }

        // ── CRUD endpoints ────────────────────────────────────────────────────

        [HttpGet("GetAll")]
        public async Task<List<ProductDTO>> GetAll(string companyId = null)
        {
            var (isSuper, _, tokenCompanyId) = GetRoleInfo();
            var effectiveCompanyId = EffectiveCompanyIdForRead(companyId, isSuper, tokenCompanyId);
            return await _container.Getall(effectiveCompanyId, isSuper);
        }

        [HttpGet("GetByCode")]
        public async Task<ProductDTO> GetByCode(string Code, string companyId = null)
        {
            var (isSuper, _, tokenCompanyId) = GetRoleInfo();
            var effectiveCompanyId = EffectiveCompanyIdForRead(companyId, isSuper, tokenCompanyId);
            return await _container.Getbycode(Code, effectiveCompanyId, isSuper);
        }

        [HttpGet("Getbyname")]
        public async Task<List<ProductDTO>> Getbyname(string name, string companyId = null)
        {
            var (isSuper, _, tokenCompanyId) = GetRoleInfo();
            var effectiveCompanyId = EffectiveCompanyIdForRead(companyId, isSuper, tokenCompanyId);
            return await _container.Getbyname(name, effectiveCompanyId, isSuper);
        }

        [HttpPost("SaveProduct")]
        public async Task<APIResponse> SaveProduct([FromBody] ProductDTO _product, string companyId = null)
        {
            var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();

            // super_duper_admin is read-only — cannot create/update products
            if (isSuperDuper)
                return new APIResponse { Result = "fail", ErrorMessage = "super_duper_admin role is read-only. Product creation/update is not permitted." };

            // super_admin must explicitly select a company before writing
            if (isSuper && string.IsNullOrWhiteSpace(companyId))
                return new APIResponse { Result = "fail", ErrorMessage = "super_admin must select a company before creating or saving products" };

            var effectiveCompanyId = isSuper ? companyId : tokenCompanyId;
            return await _container.SaveProduct(_product, effectiveCompanyId);
        }

        [HttpDelete("RemoveProduct")]
        public async Task<IActionResult> RemoveProduct(string code, string companyId = null)
        {
            var (isSuper, isSuperDuper, tokenCompanyId) = GetRoleInfo();

            // super_duper_admin is read-only — cannot delete products
            if (isSuperDuper)
                return Ok(new { Result = "fail", Message = "super_duper_admin role is read-only. Product deletion is not permitted." });

            if (isSuper && string.IsNullOrWhiteSpace(companyId))
                return Ok(new { Result = "fail", Message = "super_admin must select a company before deleting products" });

            var effectiveCompanyId = isSuper ? companyId : tokenCompanyId;
            var data = await _container.RemoveProduct(code, effectiveCompanyId, isSuper);
            return Ok(data);
        }

        // ── Image endpoints — preserved verbatim from original ────────────────

        [Authorize(Roles = "admin,super_admin")]
        [HttpPut("UploadImage")]
        public async Task<IActionResult> UploadImage(IFormFile formFile, string productcode)
        {
            APIResponse response = new APIResponse();
            try
            {
                string Filepath = GetFilePath(productcode);
                if (!System.IO.Directory.Exists(Filepath)) Directory.CreateDirectory(Filepath);
                string imagepath = Filepath + "\\" + productcode + ".png";
                if (System.IO.File.Exists(imagepath)) System.IO.File.Delete(imagepath);
                using (FileStream stream = System.IO.File.Create(imagepath))
                {
                    await formFile.CopyToAsync(stream);
                    response.responseCode = 200;
                    response.Result       = "pass";
                }
            }
            catch (Exception ex) { response.responseCode = 500; response.ErrorMessage = ex.Message; }
            return Ok(response);
        }

        [Authorize(Roles = "admin,super_admin")]
        [HttpPut("MultiUploadImage")]
        public async Task<IActionResult> MultiUploadImage(IFormFileCollection filecollection, string productcode)
        {
            APIResponse response = new APIResponse();
            int passcount = 0, errorcount = 0;
            try
            {
                string Filepath = GetFilePath(productcode);
                if (!System.IO.Directory.Exists(Filepath)) Directory.CreateDirectory(Filepath);
                foreach (var file in filecollection)
                {
                    string imagepath = Filepath + "\\" + file.FileName;
                    if (System.IO.File.Exists(imagepath)) System.IO.File.Delete(imagepath);
                    using (FileStream stream = System.IO.File.Create(imagepath))
                    {
                        await file.CopyToAsync(stream);
                        passcount++;
                    }
                }
            }
            catch (Exception ex) { errorcount++; response.responseCode = 500; response.ErrorMessage = ex.Message; }
            response.responseCode = 200;
            response.Result       = passcount + "File Uploaded &" + errorcount + "File Failed ";
            return Ok(response);
        }

        [Authorize(Roles = "admin,super_admin")]
        [HttpPut("DBMultiUploadImage")]
        public async Task<IActionResult> DBMultiUploadImage(IFormFileCollection filecollection, string productcode)
        {
            APIResponse response = new APIResponse();
            int passcount = 0, errorcount = 0;
            try
            {
                foreach (var file in filecollection)
                {
                    using (MemoryStream memoryStream = new MemoryStream())
                    {
                        await file.CopyToAsync(memoryStream);
                        this.context.TblProductimages.Add(
                            new Repos.Models.TblProductimage { Productcode = productcode, Productimage = memoryStream.ToArray() });
                        await this.context.SaveChangesAsync();
                        passcount++;
                    }
                }
            }
            catch (Exception ex) { errorcount++; response.responseCode = 500; response.ErrorMessage = ex.Message; }
            response.responseCode = 200;
            response.Result       = passcount + "File Uploaded &" + errorcount + "File Failed ";
            return Ok(response);
        }

        [HttpGet("GetImage")]
        public IActionResult GetImage(string productcode)
        {
            string hosturl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
            try
            {
                string imagepath = GetFilePath(productcode) + "\\" + productcode + ".png";
                if (!System.IO.File.Exists(imagepath)) return NotFound();
                return Ok(hosturl + "/upload/product/" + productcode + "/" + productcode + ".png");
            }
            catch { return NotFound(); }
        }

        [HttpGet("GetMultiImage")]
        public IActionResult GetMultiImage(string productcode)
        {
            List<string> urls = new List<string>();
            string hosturl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
            try
            {
                string Filepath = GetFilePath(productcode);
                if (!System.IO.Directory.Exists(Filepath)) return NotFound();
                foreach (FileInfo fi in new DirectoryInfo(Filepath).GetFiles())
                {
                    string imagepath = Filepath + "\\" + fi.Name;
                    if (System.IO.File.Exists(imagepath))
                        urls.Add(hosturl + "/upload/product/" + productcode + "/" + fi.Name);
                }
            }
            catch { return NotFound(); }
            return Ok(urls);
        }

        [HttpGet("GetDBMultiImage")]
        public IActionResult GetDBMultiImage(string productcode)
        {
            List<string> urls = new List<string>();
            try
            {
                var images = context.TblProductimages.Where(i => i.Productcode == productcode).ToList();
                if (images == null || images.Count == 0) return NotFound();
                foreach (var item in images)
                    urls.Add("data:image/png;base64," + Convert.ToBase64String(item.Productimage ?? Array.Empty<byte>()));
            }
            catch { return NotFound(); }
            return Ok(urls);
        }

        [HttpGet("downloadimage")]
        public async Task<IActionResult> download(string productcode)
        {
            try
            {
                string imagepath = GetFilePath(productcode) + "\\" + productcode + ".png";
                if (!System.IO.File.Exists(imagepath)) return NotFound();
                MemoryStream ms = new MemoryStream();
                using (FileStream stream = new FileStream(imagepath, FileMode.Open))
                    await stream.CopyToAsync(ms);
                ms.Position = 0;
                return File(ms, "application/octet-stream", productcode + ".png");
            }
            catch { return NotFound(); }
        }

        [HttpGet("dbdownloadimage")]
        public async Task<IActionResult> dbdownload(string productcode)
        {
            try
            {
                var img = await context.TblProductimages.FirstOrDefaultAsync(i => i.Productcode == productcode);
                if (img == null) return NotFound();
                return File(img.Productimage ?? Array.Empty<byte>(), "application/octet-stream", productcode + ".png");
            }
            catch { return NotFound(); }
        }

        [HttpDelete("removeimage")]
        public IActionResult remove(string productcode)
        {
            try
            {
                string imagepath = GetFilePath(productcode) + "\\" + productcode + ".png";
                if (!System.IO.File.Exists(imagepath)) return NotFound();
                System.IO.File.Delete(imagepath);
                return Ok("pass");
            }
            catch { return NotFound(); }
        }

        [HttpDelete("multiremoveimage")]
        public IActionResult multiremove(string productcode)
        {
            try
            {
                string Filepath = GetFilePath(productcode);
                if (!System.IO.Directory.Exists(Filepath)) return NotFound();
                foreach (FileInfo fi in new DirectoryInfo(Filepath).GetFiles()) fi.Delete();
                return Ok("pass");
            }
            catch { return NotFound(); }
        }

        [NonAction]
        private string GetFilePath(string productcode)
            => environment.WebRootPath + "\\upload\\product\\" + productcode;

        [NonAction]
        private string GetImagebyProduct(string productcode)
        {
            string HostUrl  = "https://localhost:7118/";
            string Filepath = GetFilePath(productcode);
            string Imagepath = Filepath + "\\image.png";
            return !System.IO.File.Exists(Imagepath)
                ? HostUrl + "/uploads/common/noimage.png"
                : HostUrl + "/uploads/Product/" + productcode + "/image.png";
        }
    }
}
