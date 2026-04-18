# Store Management Application - Review & Development Roadmap

**Date:** March 10, 2026  
**Project:** CodeXClear App APIs  
**Status:** Feature Analysis & Enhancement Planning

---

## 📊 CURRENT SYSTEM STATUS

### ✅ What's Currently Working

1. **Invoice Management**
   - Invoice creation with header and detail items
   - Invoice retrieval and editing
   - Sales product tracking (quantity & amount per invoice)
   - PDF generation support (QuestPDF)
   - Customer and Company integration

2. **Product Management**
   - Product CRUD operations
   - Product categorization (HSN/SAC codes)
   - Tax calculation (CGST/SGST)
   - Price management (with and without tax)
   - Product image upload support

3. **User & Role Management**
   - Role-based access control (super_admin, admin, staff, user)
   - JWT authentication
   - OTP-based login
   - Password management with encryption

4. **Database Infrastructure**
   - Well-structured Entity Framework Core setup
   - Transaction management for data consistency
   - Audit logging (create/update tracking)

---

## ⚠️ CRITICAL GAPS FOR STORE MANAGEMENT

### 🔴 Missing: Inventory/Stock Management

**Current Problem:**
- `TblProduct` table has NO stock fields (quantity_on_hand, minimum_stock, reorder_level)
- When products are sold via invoices, inventory is NOT automatically updated
- NO visibility into product availability
- NO low-stock warnings
- NO stock movement tracking

**Impact:**
- Overselling products (negative inventory)
- Unable to check if items are available before creating invoices
- No way to know when to reorder stock

### 🔴 Missing: Stock Movement History

**Current Problem:**
- No audit trail for inventory changes
- Cannot track: purchases, sales, adjustments, damage, returns
- No variance tracking

### 🔴 Missing: Purchase Order Management

**Current Problem:**
- No way to track supplier purchases
- No integration with stock levels
- No receiving process

---

## 🎯 PRIORITY 1: IMPLEMENT INVENTORY MANAGEMENT SYSTEM

### Step 1: Create Stock Management Database Models

#### **New Table: tbl_product_stock**
```sql
CREATE TABLE [tbl_product_stock] (
    [UniqueKeyID] VARCHAR(50) PRIMARY KEY,
    [ProductId] VARCHAR(50) NOT NULL,
    [quantity_on_hand] DECIMAL(18, 3) NOT NULL DEFAULT 0,
    [quantity_reserved] DECIMAL(18, 3) NOT NULL DEFAULT 0,  -- Reserved for pending invoices
    [quantity_available] DECIMAL(18, 3) NOT NULL DEFAULT 0,  -- On hand - Reserved
    [minimum_stock_level] DECIMAL(18, 3) NOT NULL DEFAULT 0,
    [reorder_point] DECIMAL(18, 3) NOT NULL DEFAULT 0,
    [reorder_quantity] DECIMAL(18, 3) NOT NULL DEFAULT 0,
    [last_updated] DATETIME NOT NULL DEFAULT GETUTCDATE(),
    [create_date] DATETIME NOT NULL DEFAULT GETUTCDATE(),
    [update_date] DATETIME NOT NULL DEFAULT GETUTCDATE(),
    [remark] NVARCHAR(MAX),
    FOREIGN KEY ([ProductId]) REFERENCES [dbo].[tbl_products]([UniqueKeyID])
);
```

#### **New Table: tbl_stock_movement** (Audit Trail)
```sql
CREATE TABLE [tbl_stock_movement] (
    [movement_id] INT PRIMARY KEY IDENTITY(1,1),
    [product_id] VARCHAR(50) NOT NULL,
    [movement_type] VARCHAR(20) NOT NULL,  -- 'PURCHASE', 'SALE', 'ADJUSTMENT', 'DAMAGE', 'RETURN'
    [reference_number] VARCHAR(50),  -- Invoice, PO, or Adjustment ID
    [quantity_moved] DECIMAL(18, 3) NOT NULL,
    [quantity_before] DECIMAL(18, 3) NOT NULL,
    [quantity_after] DECIMAL(18, 3) NOT NULL,
    [reason] NVARCHAR(500),
    [created_by] VARCHAR(50),
    [created_date] DATETIME NOT NULL DEFAULT GETUTCDATE(),
    FOREIGN KEY ([product_id]) REFERENCES [dbo].[tbl_products]([UniqueKeyID])
);
```

#### **New Table: tbl_purchase_order** (Supplier Orders)
```sql
CREATE TABLE [tbl_purchase_order] (
    [po_number] VARCHAR(50) PRIMARY KEY,
    [po_year] VARCHAR(4) NOT NULL,
    [supplier_id] VARCHAR(50),
    [po_date] DATETIME NOT NULL,
    [expected_delivery] DATETIME,
    [actual_delivery] DATETIME,
    [po_status] VARCHAR(20) DEFAULT 'PENDING',  -- PENDING, RECEIVED, PARTIAL, CANCELLED
    [total_amount] DECIMAL(18, 3),
    [notes] NVARCHAR(MAX),
    [created_by] VARCHAR(50),
    [created_date] DATETIME NOT NULL DEFAULT GETUTCDATE(),
    [updated_date] DATETIME
);

CREATE TABLE [tbl_purchase_order_items] (
    [po_number] VARCHAR(50),
    [product_id] VARCHAR(50),
    [quantity_ordered] DECIMAL(18, 3) NOT NULL,
    [quantity_received] DECIMAL(18, 3) DEFAULT 0,
    [unit_price] DECIMAL(18, 3) NOT NULL,
    [total_price] DECIMAL(18, 3),
    PRIMARY KEY ([po_number], [product_id]),
    FOREIGN KEY ([po_number]) REFERENCES [dbo].[tbl_purchase_order]([po_number]),
    FOREIGN KEY ([product_id]) REFERENCES [dbo].[tbl_products]([UniqueKeyID])
);
```

---

## 📋 IMPLEMENTATION ROADMAP

### **PHASE 1: Stock Management Core (Week 1-2)**

#### **1.1 Database Schema Updates**
- [ ] Create `ProductStockDTO` model
- [ ] Create `StockMovementDTO` model
- [ ] Update `DbContext` with new DbSets
- [ ] Create EF Core migrations

#### **1.2 Update TblProduct Model**
```csharp
// Add to TblProduct.cs
[Column("is_stock_managed")]
public bool? IsStockManaged { get; set; } = true;  // Can disable for non-inventory items

// Add navigation property
public virtual ICollection<TblProductStock> StockHistories { get; set; }
```

#### **1.3 Create ProductStock Service**
```csharp
// Service/IProductStockService.cs
public interface IProductStockService
{
    Task<ProductStockDTO> GetProductStock(string productId);
    Task<List<ProductStockDTO>> GetLowStockProducts(int minimumLevel = 0);
    Task<bool> UpdateStock(string productId, decimal quantityChange, 
        string movementType, string referenceNumber, string reason);
    Task<List<StockMovementDTO>> GetStockMovementHistory(string productId, 
        DateTime? fromDate = null, DateTime? toDate = null);
    Task<bool> ReserveStock(string productId, decimal quantity, string invoiceNumber);
    Task<bool> UnreserveStock(string productId, string invoiceNumber);
    Task<bool> ReleaseReservedStock(string productId, string invoiceNumber);
}

// Container/ProductStockService.cs - Implementation
```

#### **1.4 Create New DTOs**
```csharp
// Modal/ProductStockDTO.cs
public class ProductStockDTO
{
    public string UniqueKeyID { get; set; }
    public string ProductId { get; set; }
    public string ProductName { get; set; }
    public decimal QuantityOnHand { get; set; }
    public decimal QuantityReserved { get; set; }
    public decimal QuantityAvailable { get; set; }
    public decimal MinimumStockLevel { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal ReorderQuantity { get; set; }
    public bool IsLowStock { get; set; }
    public bool NeedReorder { get; set; }
    public string Status { get; set; }  // "OPTIMAL", "LOW", "CRITICAL", "OUT_OF_STOCK"
    public DateTime LastUpdated { get; set; }
}

// Modal/StockMovementDTO.cs
public class StockMovementDTO
{
    public int MovementId { get; set; }
    public string ProductId { get; set; }
    public string ProductName { get; set; }
    public string MovementType { get; set; }
    public string ReferenceNumber { get; set; }
    public decimal QuantityMoved { get; set; }
    public decimal QuantityBefore { get; set; }
    public decimal QuantityAfter { get; set; }
    public string Reason { get; set; }
    public string CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
}
```

### **PHASE 2: Invoice Integration (Week 2-3)**

#### **2.1 Modify Invoice Creation**
Update `InvoiceContainer.SaveDetail()` to:
- Check stock availability BEFORE saving item
- Reserve stock when invoice item is added
- Update stock movement history

```csharp
// Before saving invoice item
var stockCheck = await _productStockService.GetProductStock(item.ProductId);
if (stockCheck.QuantityAvailable < item.Quantity)
{
    throw new Exception($"Insufficient stock. Available: {stockCheck.QuantityAvailable}");
}

// Reserve stock
await _productStockService.ReserveStock(item.ProductId, item.Quantity, 
    invoiceEntity.InvoiceNumber);

// After successful invoice save
await _productStockService.ReleaseReservedStock(item.ProductId, 
    invoiceEntity.InvoiceNumber);  // Changes reserved to sold
```

#### **2.2 Add Stock Validation Endpoint**
```csharp
// Controllers/StockController.cs
[HttpPost("CheckAvailability")]
public async Task<APIResponse> CheckAvailability([FromBody] List<InvoiceItemCreateDTO> items)
{
    // Validate all items before invoice creation
    var response = new APIResponse();
    var unavailable = new List<string>();
    
    foreach (var item in items)
    {
        var stock = await _stockService.GetProductStock(item.ProductId);
        if (stock.QuantityAvailable < item.Quantity)
        {
            unavailable.Add(
                $"{stock.ProductName}: Need {item.Quantity}, Available {stock.QuantityAvailable}"
            );
        }
    }
    
    if (unavailable.Any())
    {
        response.responseCode = 400;
        response.Result = "fail";
        response.ErrorMessage = string.Join("; ", unavailable);
    }
    else
    {
        response.responseCode = 200;
        response.Result = "pass";
    }
    
    return response;
}
```

### **PHASE 3: Purchase Order System (Week 3-4)**

#### **3.1 Create Purchase Order Service**
```csharp
// Service/IPurchaseOrderService.cs
public interface IPurchaseOrderService
{
    Task<ResponseType> CreatePurchaseOrder(CreatePurchaseOrderDTO dto);
    Task<ResponseType> ReceivePurchaseOrder(string poNumber, 
        List<POReceiveItemDTO> receivedItems);
    Task<List<PurchaseOrderDTO>> GetPendingOrders();
    Task<List<PurchaseOrderDTO>> GetOrdersBySupplier(string supplierId);
}
```

#### **3.2 Create Purchase Order Controller**
```csharp
// Controllers/PurchaseOrderController.cs
[Route("api/[controller]")]
[ApiController]
[Authorize(Roles = "admin,super_admin")]
public class PurchaseOrderController : ControllerBase
{
    private readonly IPurchaseOrderService _poService;
    private readonly IProductStockService _stockService;
    
    [HttpPost("CreateOrder")]
    public async Task<ResponseType> CreateOrder([FromBody] CreatePurchaseOrderDTO dto)
    {
        return await _poService.CreatePurchaseOrder(dto);
    }
    
    [HttpPost("ReceiveOrder")]
    public async Task<ResponseType> ReceiveOrder([FromBody] ReceivePurchaseOrderDTO dto)
    {
        return await _poService.ReceivePurchaseOrder(dto.PONumber, dto.ReceivedItems);
    }
    
    [HttpGet("PendingOrders")]
    public async Task<List<PurchaseOrderDTO>> GetPendingOrders()
    {
        return await _poService.GetPendingOrders();
    }
}
```

---

## 🎯 PRIORITY 2: ADDITIONAL STORE MANAGEMENT FEATURES

### Feature 1: **Supplier/Vendor Management**
```csharp
// Modal/SupplierDTO.cs
public class SupplierDTO
{
    public string SupplierId { get; set; }
    public string SupplierName { get; set; }
    public string ContactPerson { get; set; }
    public string Email { get; set; }
    public string Phone { get; set; }
    public string Address { get; set; }
    public string GstNumber { get; set; }
    public decimal AverageDeliveryDays { get; set; }
    public bool IsActive { get; set; }
}

// Tables: tbl_suppliers, tbl_supplier_products (pricing per supplier)
```

### Feature 2: **Stock Adjustment/Variance Management**
```csharp
// For physical inventory counts and discrepancies
public class StockAdjustmentDTO
{
    public string AdjustmentId { get; set; }
    public DateTime AdjustmentDate { get; set; }
    public List<StockAdjustmentItemDTO> Items { get; set; }
    public string Reason { get; set; }  // Damage, Loss, Count variance, Expired
    public string ApprovedBy { get; set; }
    public DateTime? ApprovedDate { get; set; }
}
```

### Feature 3: **Return Management**
```csharp
// Track product returns from customers
public class ReturnNoteDTO
{
    public string ReturnNoteNumber { get; set; }
    public string InvoiceNumber { get; set; }  // Original invoice
    public string CustomerId { get; set; }
    public DateTime ReturnDate { get; set; }
    public string ReturnReason { get; set; }
    public List<ReturnItemDTO> Items { get; set; }
    public decimal RefundAmount { get; set; }
}
```

### Feature 4: **Warehouse/Location Management**
```csharp
// For multi-location inventory tracking
public class WarehouseDTO
{
    public string WarehouseId { get; set; }
    public string WarehouseName { get; set; }
    public string Location { get; set; }
    public bool IsActive { get; set; }
}

// Modify ProductStock to include WarehouseId for location-based inventory
```

### Feature 5: **Reports & Analytics**

#### **Stock Reports**
- [ ] Low Stock Alert Report
- [ ] Stock Aging Report (slow-moving items)
- [ ] Stock Valuation Report
- [ ] Stock Movement Summary (by date range)

#### **Sales Reports**
- [ ] Daily Sales Summary
- [ ] Sales by Product
- [ ] Sales by Customer
- [ ] Top 10 Products (by quantity/revenue)

#### **Purchase Reports**
- [ ] Purchase Orders Pending
- [ ] Supplier Performance
- [ ] Cost Analysis

&lt;-- Example Report Endpoint -->
```csharp
[HttpGet("Reports/LowStockAlert")]
public async Task<ActionResult<List<LowStockAlertDTO>>> GetLowStockAlerts()
{
    return Ok(await _stockService.GetLowStockProducts());
}

[HttpGet("Reports/SalesSummary")]
[Authorize(Roles = "admin,super_admin")]
public async Task<ActionResult<SalesSummaryDTO>> GetSalesSummary(
    [FromQuery] DateTime fromDate, [FromQuery] DateTime toDate)
{
    var invoices = await _invoiceService.GetInvoicesByDateRange(fromDate, toDate);
    return Ok(new SalesSummaryDTO 
    { 
        TotalSales = invoices.Sum(x => x.GrandTotalAmount),
        TotalItems = invoices.SelectMany(x => x.Products).Count(),
        TopProducts = GetTopProducts(invoices),
        InvoiceCount = invoices.Count
    });
}
```

### Feature 6: **Discount & Pricing Management**
```csharp
public class DiscountDTO
{
    public string DiscountId { get; set; }
    public string DiscountType { get; set; }  // PERCENTAGE, FIXED
    public decimal DiscountValue { get; set; }
    public string ApplicableTo { get; set; }  // PRODUCT, CATEGORY, CUSTOMER
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; }
}
```

### Feature 7: **Customer Credit Management**
```csharp
public class CustomerCreditDTO
{
    public string CustomerId { get; set; }
    public decimal CreditLimit { get; set; }
    public decimal AvailableCredit { get; set; }
    public List<CreditTransactionDTO> Transactions { get; set; }
}
```

---

## 📊 ENHANCED PRODUCT DATA MODEL

Update `ProductDTO` to include:
```csharp
public class ProductDTO
{
    // Existing fields...
    public string? UniqueKeyID { get; set; }
    public string? ProductName { get; set; }
    public string? Measurement { get; set; }
    public string? HsnSacNumber { get; set; }
    public string? CategoryCode { get; set; }
    public decimal? RateWithoutTax { get; set; }
    public decimal? RateWithTax { get; set; }
    
    // NEW: Inventory fields
    public decimal? QuantityOnHand { get; set; }
    public decimal? QuantityReserved { get; set; }
    public decimal? QuantityAvailable { get; set; }
    public decimal? MinimumStockLevel { get; set; }
    public string? StockStatus { get; set; }  // "OPTIMAL", "LOW", "CRITICAL"
    
    // NEW: Pricing fields
    public decimal? CostPrice { get; set; }  // Actual cost
    public decimal? SuggestedRetailPrice { get; set; }
    
    // NEW: Supplier info
    public string? DefaultSupplierId { get; set; }
    public decimal? LeadTimeDays { get; set; }
    
    // NEW: Status
    public bool? IsActive { get; set; }
    public bool? IsDiscontinued { get; set; }
}
```

---

## 🔒 SECURITY CONSIDERATIONS

1. **Stock Validation:**
   - Always validate stock availability before committing invoice
   - Use database transactions for atomicity

2. **Stock Movement Audit:**
   - Log all stock changes with user, timestamp, and reason
   - Prevent unauthorized stock adjustments

3. **Role-Based Access:**
   - Stock viewing: admin, staff
   - Stock adjustments: admin only
   - Purchase orders: admin only
   - Invoice creation: staff, admin (with stock check)

---

## 📅 IMPLEMENTATION TIMELINE

| Phase | Feature | Estimated Time | Priority |
|-------|---------|-----------------|----------|
| 1 | Stock Management Core | 2 weeks | 🔴 Critical |
| 1 | Invoice-Stock Integration | 1 week | 🔴 Critical |
| 2 | Purchase Order System | 2 weeks | 🟠 High |
| 2 | Supplier Management | 1 week | 🟠 High |
| 3 | Reports & Analytics | 2 weeks | 🟡 Medium |
| 3 | Stock Adjustments | 1 week | 🟡 Medium |
| 4 | Returns Management | 1 week | 🟡 Medium |
| 4 | Advanced Features | 2+ weeks | 🟢 Low |

---

## ✅ TESTING CHECKLIST

- [ ] Stock depletion when invoice created
- [ ] Low stock alerts generated
- [ ] Cannot create invoice with insufficient stock
- [ ] Stock movement history recorded accurately
- [ ] Purchase orders increase stock on receipt
- [ ] Concurrent invoice reservations don't exceed stock
- [ ] Stock reports generate correctly
- [ ] Permissions enforced per role
- [ ] Audit trail complete for all changes

---

## 💾 NEXT STEPS

1. **Step 1:** Create database migrations for stock tables
2. **Step 2:** Create ProductStock models and DTOs
3. **Step 3:** Implement IProductStockService
4. **Step 4:** Update InvoiceContainer to integrate stock management
5. **Step 5:** Create StockController with endpoints
6. **Step 6:** Test invoice creation with stock validation
7. **Step 7:** Add purchase order module
8. **Step 8:** Build reporting dashboard

---

## 📝 QUESTIONS FOR CLARIFICATION

- [ ] Do you need multi-warehouse/location support?
- [ ] Should customers have credit limits?
- [ ] Do you offer product discounts/promotions?
- [ ] Need integration with accounting/ERP system?
- [ ] Required stock aging/obsolescence tracking?
- [ ] Need barcode/QR code support for inventory?
- [ ] Real-time stock sync across multiple sales channels?

---

**Document Version:** 1.0  
**Last Updated:** March 10, 2026  
**Status:** Ready for Implementation
