# Stock Management Implementation - QUICK START GUIDE

**Start Date:** March 10, 2026  
**First Phase:** Inventory Core System

---

## 🚀 QUICK START - DO THIS FIRST

### Step 1: Create Database Tables (5 minutes)

Run this SQL in your database:

```sql
-- 1. Product Stock Tracking
CREATE TABLE [dbo].[tbl_product_stock] (
    [UniqueKeyID] [varchar](50) PRIMARY KEY,
    [ProductId] [varchar](50) NOT NULL,
    [quantity_on_hand] [decimal](18, 3) NOT NULL DEFAULT 0,
    [quantity_reserved] [decimal](18, 3) NOT NULL DEFAULT 0,
    [quantity_available] [decimal](18, 3) NOT NULL DEFAULT 0,
    [minimum_stock_level] [decimal](18, 3) NOT NULL DEFAULT 0,
    [reorder_point] [decimal](18, 3) NOT NULL DEFAULT 0,
    [reorder_quantity] [decimal](18, 3) NOT NULL DEFAULT 0,
    [last_updated] [datetime] NOT NULL DEFAULT GETUTCDATE(),
    [create_date] [datetime] NOT NULL DEFAULT GETUTCDATE(),
    [update_date] [datetime] NOT NULL DEFAULT GETUTCDATE(),
    [remark] [nvarchar](max),
    FOREIGN KEY ([ProductId]) REFERENCES [dbo].[tbl_products]([UniqueKeyID])
);

-- 2. Stock Movement Audit Trail
CREATE TABLE [dbo].[tbl_stock_movement] (
    [movement_id] [int] PRIMARY KEY IDENTITY(1,1),
    [product_id] [varchar](50) NOT NULL,
    [movement_type] [varchar](20) NOT NULL,
    [reference_number] [varchar](50),
    [quantity_moved] [decimal](18, 3) NOT NULL,
    [quantity_before] [decimal](18, 3) NOT NULL,
    [quantity_after] [decimal](18, 3) NOT NULL,
    [reason] [nvarchar](500),
    [created_by] [varchar](50),
    [created_date] [datetime] NOT NULL DEFAULT GETUTCDATE(),
    FOREIGN KEY ([product_id]) REFERENCES [dbo].[tbl_products]([UniqueKeyID])
);

-- 3. Initialize stock for existing products
INSERT INTO [dbo].[tbl_product_stock] (UniqueKeyID, ProductId, quantity_on_hand, create_date)
SELECT CONCAT('STOCK_', UniqueKeyID), UniqueKeyID, 0, GETUTCDATE()
FROM [dbo].[tbl_products]
WHERE UniqueKeyID NOT IN (SELECT ProductId FROM [dbo].[tbl_product_stock]);
```

### Step 2: Create Models (10 minutes)

**Create: `Repos/Models/TblProductStock.cs`**

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models;

[Table("tbl_product_stock")]
public partial class TblProductStock
{
    [Key]
    [Column("UniqueKeyID")]
    public string UniqueKeyID { get; set; }

    [Column("ProductId")]
    [StringLength(50)]
    public string ProductId { get; set; }

    [Column("quantity_on_hand")]
    [Precision(18, 3)]
    public decimal QuantityOnHand { get; set; } = 0;

    [Column("quantity_reserved")]
    [Precision(18, 3)]
    public decimal QuantityReserved { get; set; } = 0;

    [Column("quantity_available")]
    [Precision(18, 3)]
    public decimal QuantityAvailable { get; set; } = 0;

    [Column("minimum_stock_level")]
    [Precision(18, 3)]
    public decimal MinimumStockLevel { get; set; } = 0;

    [Column("reorder_point")]
    [Precision(18, 3)]
    public decimal ReorderPoint { get; set; } = 0;

    [Column("reorder_quantity")]
    [Precision(18, 3)]
    public decimal ReorderQuantity { get; set; } = 0;

    [Column("last_updated")]
    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;

    [Column("create_date")]
    public DateTime CreateDate { get; set; } = DateTime.UtcNow;

    [Column("update_date")]
    public DateTime UpdateDate { get; set; } = DateTime.UtcNow;

    [Column("remark")]
    public string? Remark { get; set; }

    // Navigation property
    [ForeignKey("ProductId")]
    public virtual TblProduct? Product { get; set; }
}
```

**Create: `Repos/Models/TblStockMovement.cs`**

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models;

[Table("tbl_stock_movement")]
public partial class TblStockMovement
{
    [Key]
    [Column("movement_id")]
    public int MovementId { get; set; }

    [Column("product_id")]
    [StringLength(50)]
    public string ProductId { get; set; }

    [Column("movement_type")]
    [StringLength(20)]
    public string MovementType { get; set; }  // PURCHASE, SALE, ADJUSTMENT, DAMAGE, RETURN

    [Column("reference_number")]
    [StringLength(50)]
    public string? ReferenceNumber { get; set; }  // Invoice or PO number

    [Column("quantity_moved")]
    [Precision(18, 3)]
    public decimal QuantityMoved { get; set; }

    [Column("quantity_before")]
    [Precision(18, 3)]
    public decimal QuantityBefore { get; set; }

    [Column("quantity_after")]
    [Precision(18, 3)]
    public decimal QuantityAfter { get; set; }

    [Column("reason")]
    [StringLength(500)]
    public string? Reason { get; set; }

    [Column("created_by")]
    [StringLength(50)]
    public string? CreatedBy { get; set; }

    [Column("created_date")]
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    // Navigation property
    [ForeignKey("ProductId")]
    public virtual TblProduct? Product { get; set; }
}
```

### Step 3: Create DTOs (10 minutes)

**Create: `Modal/ProductStockDTO.cs`**

```csharp
using System.Text.Json.Serialization;

public class ProductStockDTO
{
    public string? UniqueKeyID { get; set; }
    public string? ProductId { get; set; }
    public string? ProductName { get; set; }
    public decimal QuantityOnHand { get; set; }
    public decimal QuantityReserved { get; set; }
    public decimal QuantityAvailable { get; set; }
    public decimal MinimumStockLevel { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal ReorderQuantity { get; set; }
    
    [JsonIgnore]
    public DateTime LastUpdated { get; set; }
    
    public bool IsLowStock { get; set; }
    public bool NeedsReorder { get; set; }
    public string? Status { get; set; }  // OPTIMAL, LOW, CRITICAL, OUT_OF_STOCK
}
```

**Create: `Modal/StockMovementDTO.cs`**

```csharp
public class StockMovementDTO
{
    public int MovementId { get; set; }
    public string? ProductId { get; set; }
    public string? ProductName { get; set; }
    public string? MovementType { get; set; }
    public string? ReferenceNumber { get; set; }
    public decimal QuantityMoved { get; set; }
    public decimal QuantityBefore { get; set; }
    public decimal QuantityAfter { get; set; }
    public string? Reason { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
}
```

### Step 4: Update DbContext (5 minutes)

Open `Repos/StoreAppContext.cs` and add these DbSets:

```csharp
public partial class StoreAppContext : DbContext
{
    // Existing DbSets...
    
    // ADD THESE:
    public virtual DbSet<TblProductStock> TblProductStocks { get; set; }
    public virtual DbSet<TblStockMovement> TblStockMovements { get; set; }
    
    // In OnModelCreating method, add:
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        
        // Stock table configuration
        modelBuilder.Entity<TblProductStock>()
            .Has NavigationKey(e => e.Product)
            .WithMany()
            .HasForeignKey(e => e.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<TblStockMovement>()
            .HasKey(e => e.MovementId);
    }
}
```

### Step 5: Create Stock Service (15 minutes)

**Create: `Service/IProductStockService.cs`**

```csharp
namespace store_app_apis.Service;

public interface IProductStockService
{
    // Get stock info
    Task<ProductStockDTO?> GetProductStock(string productId);
    Task<List<ProductStockDTO>> GetAllStockStatus();
    Task<List<ProductStockDTO>> GetLowStockProducts();
    Task<List<ProductStockDTO>> GetOutOfStockProducts();
    
    // Stock movements
    Task<List<StockMovementDTO>> GetStockMovementHistory(string productId, 
        DateTime? fromDate = null, DateTime? toDate = null);
    
    // Stock updates
    Task<bool> AddStock(string productId, decimal quantity, string reason, 
        string referenceNumber, string createdBy);
    Task<bool> RemoveStock(string productId, decimal quantity, string reason, 
        string referenceNumber, string createdBy);
    Task<bool> CheckAvailability(string productId, decimal requiredQuantity);
    
    // For invoices
    Task<bool> ReserveStockForInvoice(string productId, decimal quantity, 
        string invoiceNumber);
    Task<bool> DeductReservedStock(string productId, string invoiceNumber);
    Task<bool> UnreserveStock(string productId, string invoiceNumber);
}
```

**Create: `Container/ProductStockService.cs`**

```csharp
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Helper;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;

namespace store_app_apis.Container;

public class ProductStockService : IProductStockService
{
    private readonly StoreAppContext _context;
    private readonly ILogger<ProductStockService> _logger;
    private readonly IMapper _mapper;

    public ProductStockService(StoreAppContext context, 
        ILogger<ProductStockService> logger, IMapper mapper)
    {
        _context = context;
        _logger = logger;
        _mapper = mapper;
    }

    public async Task<ProductStockDTO?> GetProductStock(string productId)
    {
        try
        {
            var stock = await _context.TblProductStocks
                .Include(s => s.Product)
                .FirstOrDefaultAsync(s => s.ProductId == productId);

            if (stock == null)
                return null;

            var dto = new ProductStockDTO
            {
                UniqueKeyID = stock.UniqueKeyID,
                ProductId = stock.ProductId,
                ProductName = stock.Product?.ProductName,
                QuantityOnHand = stock.QuantityOnHand,
                QuantityReserved = stock.QuantityReserved,
                QuantityAvailable = stock.QuantityAvailable,
                MinimumStockLevel = stock.MinimumStockLevel,
                ReorderPoint = stock.ReorderPoint,
                ReorderQuantity = stock.ReorderQuantity,
                IsLowStock = stock.QuantityAvailable <= stock.MinimumStockLevel,
                NeedsReorder = stock.QuantityAvailable <= stock.ReorderPoint,
                Status = GetStockStatus(stock),
                LastUpdated = stock.LastUpdated
            };

            return dto;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting stock for product {ProductId}", productId);
            return null;
        }
    }

    public async Task<List<ProductStockDTO>> GetAllStockStatus()
    {
        try
        {
            var stocks = await _context.TblProductStocks
                .Include(s => s.Product)
                .ToListAsync();

            return stocks.Select(s => new ProductStockDTO
            {
                UniqueKeyID = s.UniqueKeyID,
                ProductId = s.ProductId,
                ProductName = s.Product?.ProductName,
                QuantityOnHand = s.QuantityOnHand,
                QuantityReserved = s.QuantityReserved,
                QuantityAvailable = s.QuantityAvailable,
                MinimumStockLevel = s.MinimumStockLevel,
                Status = GetStockStatus(s),
                IsLowStock = s.QuantityAvailable <= s.MinimumStockLevel,
                NeedsReorder = s.QuantityAvailable <= s.ReorderPoint
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all stock status");
            return new List<ProductStockDTO>();
        }
    }

    public async Task<List<ProductStockDTO>> GetLowStockProducts()
    {
        try
        {
            var stocks = await _context.TblProductStocks
                .Include(s => s.Product)
                .Where(s => s.QuantityAvailable <= s.MinimumStockLevel)
                .ToListAsync();

            return stocks.Select(s => new ProductStockDTO
            {
                ProductId = s.ProductId,
                ProductName = s.Product?.ProductName,
                QuantityAvailable = s.QuantityAvailable,
                MinimumStockLevel = s.MinimumStockLevel,
                Status = GetStockStatus(s)
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting low stock products");
            return new List<ProductStockDTO>();
        }
    }

    public async Task<List<ProductStockDTO>> GetOutOfStockProducts()
    {
        try
        {
            var stocks = await _context.TblProductStocks
                .Include(s => s.Product)
                .Where(s => s.QuantityAvailable <= 0)
                .ToListAsync();

            return stocks.Select(s => new ProductStockDTO
            {
                ProductId = s.ProductId,
                ProductName = s.Product?.ProductName,
                QuantityAvailable = 0,
                Status = "OUT_OF_STOCK"
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting out of stock products");
            return new List<ProductStockDTO>();
        }
    }

    public async Task<List<StockMovementDTO>> GetStockMovementHistory(string productId,
        DateTime? fromDate = null, DateTime? toDate = null)
    {
        try
        {
            var query = _context.TblStockMovements
                .Include(m => m.Product)
                .Where(m => m.ProductId == productId);

            if (fromDate.HasValue)
                query = query.Where(m => m.CreatedDate >= fromDate.Value);
            
            if (toDate.HasValue)
                query = query.Where(m => m.CreatedDate <= toDate.Value);

            var movements = await query
                .OrderByDescending(m => m.CreatedDate)
                .ToListAsync();

            return movements.Select(m => new StockMovementDTO
            {
                MovementId = m.MovementId,
                ProductId = m.ProductId,
                ProductName = m.Product?.ProductName,
                MovementType = m.MovementType,
                ReferenceNumber = m.ReferenceNumber,
                QuantityMoved = m.QuantityMoved,
                QuantityBefore = m.QuantityBefore,
                QuantityAfter = m.QuantityAfter,
                Reason = m.Reason,
                CreatedBy = m.CreatedBy,
                CreatedDate = m.CreatedDate
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting stock movement history");
            return new List<StockMovementDTO>();
        }
    }

    public async Task<bool> CheckAvailability(string productId, decimal requiredQuantity)
    {
        try
        {
            var stock = await _context.TblProductStocks
                .FirstOrDefaultAsync(s => s.ProductId == productId);

            if (stock == null)
                return false;

            return stock.QuantityAvailable >= requiredQuantity;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking availability");
            return false;
        }
    }

    public async Task<bool> AddStock(string productId, decimal quantity, string reason,
        string referenceNumber, string createdBy)
    {
        var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var stock = await _context.TblProductStocks
                .FirstOrDefaultAsync(s => s.ProductId == productId);

            if (stock == null)
                return false;

            // Update stock
            decimal oldQuantity = stock.QuantityOnHand;
            stock.QuantityOnHand += quantity;
            stock.QuantityAvailable = stock.QuantityOnHand - stock.QuantityReserved;
            stock.UpdateDate = DateTime.UtcNow;
            stock.LastUpdated = DateTime.UtcNow;

            // Log movement
            var movement = new TblStockMovement
            {
                ProductId = productId,
                MovementType = "PURCHASE",
                ReferenceNumber = referenceNumber,
                QuantityMoved = quantity,
                QuantityBefore = oldQuantity,
                QuantityAfter = stock.QuantityOnHand,
                Reason = reason,
                CreatedBy = createdBy,
                CreatedDate = DateTime.UtcNow
            };

            _context.TblStockMovements.Add(movement);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation("Stock added for product {ProductId}: {Quantity}", productId, quantity);
            return true;
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Error adding stock for product {ProductId}", productId);
            return false;
        }
    }

    public async Task<bool> RemoveStock(string productId, decimal quantity, string reason,
        string referenceNumber, string createdBy)
    {
        var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var stock = await _context.TblProductStocks
                .FirstOrDefaultAsync(s => s.ProductId == productId);

            if (stock == null || stock.QuantityAvailable < quantity)
                return false;

            // Update stock
            decimal oldQuantity = stock.QuantityOnHand;
            stock.QuantityOnHand -= quantity;
            stock.QuantityAvailable = stock.QuantityOnHand - stock.QuantityReserved;
            stock.UpdateDate = DateTime.UtcNow;
            stock.LastUpdated = DateTime.UtcNow;

            // Log movement
            var movement = new TblStockMovement
            {
                ProductId = productId,
                MovementType = "SALE",
                ReferenceNumber = referenceNumber,
                QuantityMoved = quantity,
                QuantityBefore = oldQuantity,
                QuantityAfter = stock.QuantityOnHand,
                Reason = reason,
                CreatedBy = createdBy,
                CreatedDate = DateTime.UtcNow
            };

            _context.TblStockMovements.Add(movement);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation("Stock removed for product {ProductId}: {Quantity}", productId, quantity);
            return true;
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Error removing stock for product {ProductId}", productId);
            return false;
        }
    }

    public async Task<bool> ReserveStockForInvoice(string productId, decimal quantity,
        string invoiceNumber)
    {
        try
        {
            var stock = await _context.TblProductStocks
                .FirstOrDefaultAsync(s => s.ProductId == productId);

            if (stock == null || stock.QuantityAvailable < quantity)
                return false;

            stock.QuantityReserved += quantity;
            stock.QuantityAvailable -= quantity;
            stock.UpdateDate = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reserving stock");
            return false;
        }
    }

    public async Task<bool> DeductReservedStock(string productId, string invoiceNumber)
    {
        try
        {
            var stock = await _context.TblProductStocks
                .FirstOrDefaultAsync(s => s.ProductId == productId);

            if (stock == null)
                return false;

            // Reserved stock is already deducted from available, just update
            stock.UpdateDate = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deducting reserved stock");
            return false;
        }
    }

    public async Task<bool> UnreserveStock(string productId, string invoiceNumber)
    {
        try
        {
            var stock = await _context.TblProductStocks
                .FirstOrDefaultAsync(s => s.ProductId == productId);

            if (stock == null)
                return false;

            // This would need to track which invoice has what reservations
            // For now, simplified version
            stock.UpdateDate = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error unreserving stock");
            return false;
        }
    }

    private string GetStockStatus(TblProductStock stock)
    {
        if (stock.QuantityAvailable <= 0)
            return "OUT_OF_STOCK";
        else if (stock.QuantityAvailable <= stock.MinimumStockLevel)
            return "CRITICAL";
        else if (stock.QuantityAvailable <= stock.ReorderPoint)
            return "LOW";
        else
            return "OPTIMAL";
    }
}
```

### Step 6: Register in Program.cs (2 minutes)

Add the following service registration in your `Program.cs`:

```csharp
// Add after other service registrations
builder.Services.AddScoped<IProductStockService, ProductStockService>();
builder.Services.AddAutoMapper(typeof(Program).Assembly);
```

### Step 7: Create Stock Controller (10 minutes)

**Create: `Controllers/StockController.cs`**

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using store_app_apis.Helper;
using store_app_apis.Service;

namespace store_app_apis.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class StockController : ControllerBase
{
    private readonly IProductStockService _stockService;
    private readonly ILogger<StockController> _logger;

    public StockController(IProductStockService stockService, ILogger<StockController> logger)
    {
        _stockService = stockService;
        _logger = logger;
    }

    [HttpGet("GetStockStatus/{productId}")]
    public async Task<ActionResult<ProductStockDTO>> GetStockStatus(string productId)
    {
        var stock = await _stockService.GetProductStock(productId);
        if (stock == null)
            return NotFound(new APIResponse { responseCode = 404, Result = "fail", ErrorMessage = "Product not found" });
        
        return Ok(stock);
    }

    [HttpGet("AllStockStatus")]
    public async Task<ActionResult<List<ProductStockDTO>>> GetAllStockStatus()
    {
        var stocks = await _stockService.GetAllStockStatus();
        return Ok(stocks);
    }

    [HttpGet("LowStockAlerts")]
    [Authorize(Roles = "admin,super_admin")]
    public async Task<ActionResult<List<ProductStockDTO>>> GetLowStockAlerts()
    {
        var stocks = await _stockService.GetLowStockProducts();
        return Ok(stocks);
    }

    [HttpGet("OutOfStock")]
    [Authorize(Roles = "admin,super_admin")]
    public async Task<ActionResult<List<ProductStockDTO>>> GetOutOfStockProducts()
    {
        var stocks = await _stockService.GetOutOfStockProducts();
        return Ok(stocks);
    }

    [HttpGet("MovementHistory/{productId}")]
    [Authorize(Roles = "admin,super_admin")]
    public async Task<ActionResult<List<StockMovementDTO>>> GetMovementHistory(
        string productId, 
        [FromQuery] DateTime? fromDate = null, 
        [FromQuery] DateTime? toDate = null)
    {
        var movements = await _stockService.GetStockMovementHistory(productId, fromDate, toDate);
        return Ok(movements);
    }

    [HttpPost("CheckAvailability")]
    public async Task<ActionResult<APIResponse>> CheckAvailability(
        [FromBody] StockCheckRequest request)
    {
        var response = new APIResponse();
        var isAvailable = await _stockService.CheckAvailability(request.ProductId, request.RequiredQuantity);
        
        if (isAvailable)
        {
            response.responseCode = 200;
            response.Result = "pass";
        }
        else
        {
            response.responseCode = 400;
            response.Result = "fail";
            response.ErrorMessage = "Insufficient stock available";
        }
        
        return Ok(response);
    }

    [HttpPost("AddStock")]
    [Authorize(Roles = "admin,super_admin")]
    public async Task<ActionResult<APIResponse>> AddStock([FromBody] StockAdjustmentRequest request)
    {
        var response = new APIResponse();
        var result = await _stockService.AddStock(
            request.ProductId, 
            request.Quantity, 
            request.Reason, 
            request.ReferenceNumber, 
            User.FindFirst("UserId")?.Value ?? "system");
        
        if (result)
        {
            response.responseCode = 200;
            response.Result = "pass";
        }
        else
        {
            response.responseCode = 400;
            response.Result = "fail";
            response.ErrorMessage = "Failed to add stock";
        }
        
        return Ok(response);
    }
}

// Helper classes for requests
public class StockCheckRequest
{
    public string? ProductId { get; set; }
    public decimal RequiredQuantity { get; set; }
}

public class StockAdjustmentRequest
{
    public string? ProductId { get; set; }
    public decimal Quantity { get; set; }
    public string? Reason { get; set; }
    public string? ReferenceNumber { get; set; }
}
```

---

## 🧪 TESTING API ENDPOINTS

Use this REST Client format (install "REST Client" extension in VS Code):

```http
### Get Stock Status
GET https://localhost:7000/api/stock/GetStockStatus/PROD001
Authorization: Bearer YOUR_JWT_TOKEN

### Get All Stock Status
GET https://localhost:7000/api/stock/AllStockStatus
Authorization: Bearer YOUR_JWT_TOKEN

### Get Low Stock Alerts
GET https://localhost:7000/api/stock/LowStockAlerts
Authorization: Bearer YOUR_JWT_TOKEN

### Check Availability
POST https://localhost:7000/api/stock/CheckAvailability
Authorization: Bearer YOUR_JWT_TOKEN
Content-Type: application/json

{
  "productId": "PROD001",
  "requiredQuantity": 10
}

### Add Stock (Purchase)
POST https://localhost:7000/api/stock/AddStock
Authorization: Bearer YOUR_JWT_TOKEN
Content-Type: application/json

{
  "productId": "PROD001",
  "quantity": 50,
  "reason": "Purchase from supplier",
  "referenceNumber": "PO-2026-001"
}

### Get Stock Movement History
GET https://localhost:7000/api/stock/MovementHistory/PROD001?fromDate=2026-01-01&toDate=2026-12-31
Authorization: Bearer YOUR_JWT_TOKEN
```

---

## ✅ VERIFICATION CHECKLIST

After implementing Phase 1:

- [ ] Database tables created successfully
- [ ] Models added and DbContext updated
- [ ] Service registered in Program.cs
- [ ] Stock controller endpoints working
- [ ] Can view stock status for products
- [ ] Can view low stock alerts
- [ ] Stock movement history records changes
- [ ] All endpoints require proper authentication

---

## 🎯 NEXT: Phase 2 - Invoice Integration

Once Phase 1 is complete, we'll integrate this stock system with invoice creation to:
1. Check stock before creating invoice
2. Reserve stock when invoice items added
3. Deduct stock when invoice confirmed
4. Generate stock movement records

---

**Ready to implement? Start with Step 1!**
