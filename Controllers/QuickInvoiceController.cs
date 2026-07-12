using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Modal;
using store_app_apis.Repos;

namespace store_app_apis.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class QuickInvoiceController : ControllerBase
    {
        private readonly StoreAppContext _context;

        public QuickInvoiceController(StoreAppContext context)
        {
            _context = context;
        }

        private QuickInvoiceDto MapToDto(TblQuickInvoice e)
        {
            List<object> items;
            try
            {
                items = string.IsNullOrWhiteSpace(e.ItemsJson)
                    ? new List<object>()
                    : JsonSerializer.Deserialize<List<object>>(e.ItemsJson) ?? new List<object>();
            }
            catch
            {
                items = new List<object>();
            }

            return new QuickInvoiceDto
            {
                QuickInvoiceId = e.Id.ToString(),
                QuickInvoiceNumber = e.QuickInvoiceNumber,
                InvoiceDate = e.InvoiceDate,
                CustomerName = e.CustomerName,
                Items = items,
                GrandTotal = e.GrandTotal,
                CreatedAt = e.CreatedAt
            };
        }

        // GET: api/QuickInvoice
        [HttpGet]
        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll(string companyId = null)
        {
            var tokenCompanyId = User?.FindFirst("CompanyId")?.Value;
            var role = User?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);

            IQueryable<TblQuickInvoice> query = _context.TblQuickInvoices.OrderByDescending(q => q.CreatedAt);
            if (!isSuper)
            {
                if (string.IsNullOrWhiteSpace(tokenCompanyId)) return Ok(new { message = "Success", data = new List<QuickInvoiceDto>() });
                query = query.Where(q => q.CompanyId == tokenCompanyId).OrderByDescending(q => q.CreatedAt);
            }
            else
            {
                // super admin may filter by companyId if provided
                if (!string.IsNullOrWhiteSpace(companyId))
                {
                    query = query.Where(q => q.CompanyId == companyId).OrderByDescending(q => q.CreatedAt);
                }
            }

            var list = await query.ToListAsync();
            var dtoList = list.Select(MapToDto).ToList();
            return Ok(new { message = "Success", data = dtoList });
        }

        // GET: api/QuickInvoice/5
        [HttpGet("{id:int}")]
        [HttpGet("GetById")]
        public async Task<IActionResult> GetById(int id, string companyId = null)
        {
            var tokenCompanyId = User?.FindFirst("CompanyId")?.Value;
            var role = User?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);

            var entity = await _context.TblQuickInvoices.FindAsync(id);
            if (entity == null) return NotFound(new { message = "Invoice not found" });
            if (!isSuper && entity.CompanyId != tokenCompanyId) return NotFound(new { message = "Invoice not found" });
            if (isSuper && !string.IsNullOrWhiteSpace(companyId) && entity.CompanyId != companyId) return NotFound(new { message = "Invoice not found" });
            return Ok(new { message = "Success", data = MapToDto(entity) });
        }
        // GET: api/QuickInvoice/bynumber/{number}
        [HttpGet("bynumber/{number}")]
        public async Task<IActionResult> GetByNumber(string number, string companyId = null)
        {
            if (string.IsNullOrWhiteSpace(number)) return BadRequest("Quick invoice number is required.");

            var tokenCompanyId = User?.FindFirst("CompanyId")?.Value;
            var role = User?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);

            var entity = await _context.TblQuickInvoices
                .FirstOrDefaultAsync(q => q.QuickInvoiceNumber == number);

            if (entity == null) return NotFound(new { message = "Invoice not found" });
            if (!isSuper && entity.CompanyId != tokenCompanyId) return NotFound(new { message = "Invoice not found" });
            if (isSuper && !string.IsNullOrWhiteSpace(companyId) && entity.CompanyId != companyId) return NotFound(new { message = "Invoice not found" });

            return Ok(new { message = "Success", data = MapToDto(entity) });
        }

        // POST: api/QuickInvoice or api/QuickInvoice/Create
        [HttpPost]
        [HttpPost("Create")]
        public async Task<IActionResult> Create([FromBody] CreateQuickInvoiceRequest req, string companyId = null)
        {
            if (req == null) return BadRequest(new { message = "Request body is required" });

            var quickNumber = await UniqueKeyGenerator.GenerateKeyAsync(_context, "QINV");

            var tokenCompanyId = User?.FindFirst("CompanyId")?.Value;
            var role = User?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);

            if (isSuper && string.IsNullOrWhiteSpace(companyId)) return BadRequest(new { message = "super_admin must select a company before creating quick invoices" });

            var effectiveCompanyId = isSuper ? companyId : tokenCompanyId;

            var entity = new TblQuickInvoice
            {
                QuickInvoiceNumber = quickNumber,
                InvoiceDate = req.InvoiceDate == default ? DateTime.UtcNow : req.InvoiceDate,
                CustomerName = req.CustomerName,
                ItemsJson = JsonSerializer.Serialize(req.Items ?? new List<object>()),
                GrandTotal = req.GrandTotal,
                CreatedAt = DateTime.UtcNow,
                CompanyId = effectiveCompanyId
            };

            _context.TblQuickInvoices.Add(entity);
            await _context.SaveChangesAsync();

            var dto = MapToDto(entity);
            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, new { message = "Invoice created", data = dto });
        }

        // PUT: api/QuickInvoice/{id}  or api/QuickInvoice/Update
        [HttpPut("{id:int}")]
        [HttpPut("Update")]
        public async Task<IActionResult> Update([FromBody] UpdateQuickInvoiceRequest req, int? id = null, string companyId = null)
        {
            if (req == null) return BadRequest(new { message = "Request body is required" });

            var tokenCompanyId = User?.FindFirst("CompanyId")?.Value;
            var role = User?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);

            int? invoiceId = id;
            if (!invoiceId.HasValue)
            {
                if (req.Id.HasValue) invoiceId = req.Id.Value;
                else if (!string.IsNullOrWhiteSpace(req.QuickInvoiceId))
                {
                    if (int.TryParse(req.QuickInvoiceId, out var parsed)) invoiceId = parsed;
                }
            }

            if (!invoiceId.HasValue) return BadRequest(new { message = "Invoice id is required" });

            var entity = await _context.TblQuickInvoices.FindAsync(invoiceId.Value);
            if (entity == null) return NotFound(new { message = "Invoice not found" });
            if (!isSuper && entity.CompanyId != tokenCompanyId) return NotFound(new { message = "Invoice not found" });
            if (isSuper && !string.IsNullOrWhiteSpace(companyId) && entity.CompanyId != companyId) return NotFound(new { message = "Invoice not found" });

            entity.InvoiceDate = req.InvoiceDate == default ? entity.InvoiceDate : req.InvoiceDate;
            entity.CustomerName = req.CustomerName ?? entity.CustomerName;
            entity.ItemsJson = JsonSerializer.Serialize(req.Items ?? new List<object>());
            entity.GrandTotal = req.GrandTotal;

            _context.TblQuickInvoices.Update(entity);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Invoice updated", data = MapToDto(entity) });
        }

        // DELETE: api/QuickInvoice/5
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, string companyId = null)
        {
            var tokenCompanyId = User?.FindFirst("CompanyId")?.Value;
            var role = User?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            bool isSuper = string.Equals(role, "super_admin", StringComparison.OrdinalIgnoreCase);

            var entity = await _context.TblQuickInvoices.FindAsync(id);
            if (entity == null) return NotFound(new { message = "Invoice not found" });
            if (!isSuper && entity.CompanyId != tokenCompanyId) return NotFound(new { message = "Invoice not found" });
            if (isSuper && string.IsNullOrWhiteSpace(companyId)) return BadRequest(new { message = "super_admin must select a company before deleting quick invoices" });
            if (isSuper && !string.IsNullOrWhiteSpace(companyId) && entity.CompanyId != companyId) return NotFound(new { message = "Invoice not found" });

            _context.TblQuickInvoices.Remove(entity);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Invoice deleted" });
        }
    }

    // DTOs / Requests
    public class QuickInvoiceDto
    {
        public string QuickInvoiceId { get; set; } = string.Empty;
        public string QuickInvoiceNumber { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public string? CustomerName { get; set; }
        public List<object>? Items { get; set; }
        public decimal GrandTotal { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class CreateQuickInvoiceRequest
    {
        public DateTime InvoiceDate { get; set; }
        public string? CustomerName { get; set; }
        public List<object>? Items { get; set; }
        public decimal GrandTotal { get; set; }
    }

    public class UpdateQuickInvoiceRequest
    {
        public int? Id { get; set; }            // numeric id (optional)
        public string? QuickInvoiceId { get; set; } // frontend may send string id as `quickInvoiceId`
        public DateTime InvoiceDate { get; set; }
        public string? CustomerName { get; set; }
        public List<object>? Items { get; set; }
        public decimal GrandTotal { get; set; }
    }
}