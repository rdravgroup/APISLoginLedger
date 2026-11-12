using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClosedXML.Excel;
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

        [HttpGet("ExportExcel")]
        public async Task<IActionResult> ExportExcel(
            string? companyId = null,
            string? search = null,
            string? categoryCode = null,
            string? status = null)
        {
            var (isSuper, _, tokenCompanyId) = GetRoleInfo();
            var effectiveCompanyId = EffectiveCompanyIdForRead(companyId, isSuper, tokenCompanyId);
            if (string.IsNullOrWhiteSpace(effectiveCompanyId) && !isSuper)
                return Forbid();

            var products = context.TblProducts.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(effectiveCompanyId))
                products = products.Where(product => product.CompanyId == effectiveCompanyId);

            if (!string.IsNullOrWhiteSpace(categoryCode) &&
                !string.Equals(categoryCode, "all", StringComparison.OrdinalIgnoreCase))
                products = products.Where(product => product.CategoryCode == categoryCode);

            if (string.Equals(status, "active", StringComparison.OrdinalIgnoreCase))
                products = products.Where(product => product.IsActive == true);
            else if (string.Equals(status, "inactive", StringComparison.OrdinalIgnoreCase))
                products = products.Where(product => product.IsActive == false || product.IsActive == null);

            var term = search?.Trim();
            if (!string.IsNullOrWhiteSpace(term))
            {
                products = products.Where(product =>
                    (product.UniqueKeyID != null && product.UniqueKeyID.Contains(term))
                    || (product.ProductName != null && product.ProductName.Contains(term))
                    || (product.HsnSacNumber != null && product.HsnSacNumber.Contains(term))
                    || (product.CategoryCode != null && product.CategoryCode.Contains(term))
                    || (product.Measurement != null && product.Measurement.Contains(term))
                    || (product.Remark != null && product.Remark.Contains(term)));
            }

            const int maxProductRows = 1_048_575;
            var productRows = await (
                from product in products
                join category in context.TblCategories.AsNoTracking()
                    on product.CategoryCode equals category.UniqueKeyID into categoryJoin
                from category in categoryJoin.DefaultIfEmpty()
                orderby product.UniqueKeyID
                select new
                {
                    Product = product,
                    CategoryName = category == null ? null : category.Name
                })
                .Take(maxProductRows + 1)
                .ToListAsync();

            if (productRows.Count > maxProductRows)
                return StatusCode(StatusCodes.Status413PayloadTooLarge,
                    $"Excel export supports up to {maxProductRows:N0} products per file.");

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Products");
            var headers = new[]
            {
                "Product ID", "Product Name", "HSN/SAC", "Category",
                "Quantity", "Measurement", "Rate (Excl. GST)", "Taxable Amount",
                "GST %", "Total (Incl. GST)", "Status"
            };

            for (var column = 0; column < headers.Length; column++)
                worksheet.Cell(1, column + 1).Value = headers[column];

            var header = worksheet.Range(1, 1, 1, headers.Length);
            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.White;
            header.Style.Fill.BackgroundColor = XLColor.FromHtml("#365F91");
            header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            worksheet.SheetView.FreezeRows(1);

            for (var index = 0; index < productRows.Count; index++)
            {
                var row = index + 2;
                var item = productRows[index];
                var product = item.Product;
                var quantity = product.StockQty ?? 0m;
                var rate = product.RateWithoutTax ?? 0m;
                var totalRate = product.RateWithTax ?? 0m;

                worksheet.Cell(row, 1).Value = product.UniqueKeyID ?? string.Empty;
                worksheet.Cell(row, 2).Value = product.ProductName ?? string.Empty;
                worksheet.Cell(row, 3).Value = product.HsnSacNumber ?? string.Empty;
                worksheet.Cell(row, 4).Value = item.CategoryName ?? product.CategoryCode ?? string.Empty;
                worksheet.Cell(row, 5).Value = (double)quantity;
                worksheet.Cell(row, 6).Value = product.Measurement ?? string.Empty;
                worksheet.Cell(row, 7).Value = (double)rate;
                worksheet.Cell(row, 8).Value = (double)(quantity * rate);
                worksheet.Cell(row, 9).Value = (double)(product.TotalGstRate ?? 0m);
                worksheet.Cell(row, 10).Value = (double)(quantity * totalRate);
                worksheet.Cell(row, 11).Value = product.IsActive == true ? "Active" : "Inactive";
            }

            if (productRows.Count > 0)
            {
                worksheet.Range(2, 5, productRows.Count + 1, 5).Style.NumberFormat.Format = "#,##0.###";
                worksheet.Range(2, 7, productRows.Count + 1, 8).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Range(2, 9, productRows.Count + 1, 9).Style.NumberFormat.Format = "0.##";
                worksheet.Range(2, 10, productRows.Count + 1, 10).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Range(1, 1, productRows.Count + 1, headers.Length).SetAutoFilter();
            }

            worksheet.Columns().AdjustToContents(1, 40);
            worksheet.Column(2).Width = Math.Min(Math.Max(worksheet.Column(2).Width, 22), 40);

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            var safeCompanyId = string.IsNullOrWhiteSpace(effectiveCompanyId)
                ? "ALL"
                : string.Concat(effectiveCompanyId.Where(character => char.IsLetterOrDigit(character) || character is '-' or '_'));
            if (string.IsNullOrWhiteSpace(safeCompanyId))
                safeCompanyId = "ALL";
            var fileName = $"Products_{safeCompanyId}_{DateTime.UtcNow:yyyyMMdd}.xlsx";
            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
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
