# CodeXClear App APIs - Implementation Checklist

**Start Date:** March 10, 2026  
**Project:** Complete Store Management System  
**Version:** 1.0

---

## 📋 PHASE 1: STOCK MANAGEMENT CORE (Week 1-2)

### Database Setup
- [ ] **SQL Script Execution**
  - [ ] Create `tbl_product_stock` table
  - [ ] Create `tbl_stock_movement` table
  - [ ] Initialize stock records for existing products
  - [ ] Verify tables created successfully
  - [ ] Run SELECT * on both tables to confirm

### C# Models (Repos/Models folder)
- [ ] **TblProductStock.cs**
  - [ ] Properties: UniqueKeyID, ProductId, QuantityOnHand, etc.
  - [ ] Navigation property to TblProduct
  - [ ] Data annotations configured correctly
  - [ ] File compiles without errors

- [ ] **TblStockMovement.cs**
  - [ ] Properties: MovementId, ProductId, MovementType, etc.
  - [ ] MovementType enum/constants defined
  - [ ] Navigation property to TblProduct
  - [ ] File compiles without errors

### DTOs (Modal folder)
- [ ] **ProductStockDTO.cs**
  - [ ] All required properties added
  - [ ] JsonIgnore attributes where needed
  - [ ] Status enum/constants defined
  - [ ] File compiles without errors

- [ ] **StockMovementDTO.cs**
  - [ ] All properties added
  - [ ] Date formatting ready
  - [ ] File compiles without errors

### DbContext Updates
- [ ] **StoreAppContext.cs**
  - [ ] Add `public DbSet<TblProductStock> TblProductStocks { get; set; }`
  - [ ] Add `public DbSet<TblStockMovement> TblStockMovements { get; set; }`
  - [ ] Configure foreign keys in OnModelCreating (if needed)
  - [ ] No compilation errors
  - [ ] Database migration created (if using EF Migrations)

### Service Layer
- [ ] **IProductStockService.cs Interface**
  - [ ] All method signatures defined
  - [ ] GetProductStock method
  - [ ] GetAllStockStatus method
  - [ ] GetLowStockProducts method
  - [ ] GetStockMovementHistory method
  - [ ] CheckAvailability method
  - [ ] AddStock method
  - [ ] RemoveStock method

- [ ] **ProductStockService.cs Implementation**
  - [ ] Implement all interface methods
  - [ ] Error handling for each method
  - [ ] Logging for all operations
  - [ ] Transaction management where needed
  - [ ] Database queries optimized (use .AsNoTracking() where appropriate)
  - [ ] All methods compile without errors
  - [ ] Tested locally

### Dependency Injection
- [ ] **Program.cs Updates**
  - [ ] `builder.Services.AddScoped<IProductStockService, ProductStockService>();`
  - [ ] Service registered before AddControllers
  - [ ] AutoMapper configured
  - [ ] No compilation errors
  - [ ] Application starts successfully

### API Controller
- [ ] **StockController.cs**
  - [ ] Route configured: `[Route("api/[controller]")]`
  - [ ] Authorization attributes set
  - [ ] GetStockStatus endpoint
  - [ ] GetAllStockStatus endpoint
  - [ ] GetLowStockAlerts endpoint
  - [ ] GetOutOfStockProducts endpoint
  - [ ] GetMovementHistory endpoint
  - [ ] CheckAvailability endpoint
  - [ ] AddStock endpoint
  - [ ] RemoveStock endpoint
  - [ ] All endpoints return proper APIResponse
  - [ ] Controller compiles without errors

### Testing - Unit Level
- [ ] Create sample test data in database
- [ ] Test GetStockStatus returns correct data
- [ ] Test GetAllStockStatus returns all products
- [ ] Test GetLowStockAlerts filters correctly
- [ ] Test CheckAvailability logic
- [ ] Test AddStock increments quantity
- [ ] Test RemoveStock decrements quantity
- [ ] Test StockMovement records created
- [ ] Test authorization on admin-only endpoints

### Testing - API Level (REST Client/Postman)
- [ ] Get JWT token from login endpoint
- [ ] Test `/api/stock/GetStockStatus/{productId}`
  - [ ] Valid product returns 200 with data
  - [ ] Invalid product returns 404
  - [ ] No token returns 401

- [ ] Test `/api/stock/AllStockStatus`
  - [ ] Returns array of all products
  - [ ] Status field calculated correctly

- [ ] Test `/api/stock/LowStockAlerts`
  - [ ] Only returns products below minimum level
  - [ ] Requires admin role (test with staff user should fail)

- [ ] Test `/api/stock/CheckAvailability`
  - [ ] Available product returns 200 pass
  - [ ] Unavailable returns 400 fail

- [ ] Test `/api/stock/AddStock`
  - [ ] Stock quantity increases
  - [ ] Movement record created
  - [ ] Only admin can call endpoint

- [ ] Test `/api/stock/MovementHistory/{productId}`
  - [ ] Shows all movements for product
  - [ ] Can filter by date range
  - [ ] Sorted descending by date

### Logging & Monitoring
- [ ] All operations logged
- [ ] Errors logged with stack trace
- [ ] SQL operations logged
- [ ] Performance tracked (duration)
- [ ] Audit trail complete

### Documentation
- [ ] API endpoints documented
- [ ] DTOs properties documented in code
- [ ] Service methods have XML comments
- [ ] Error codes documented
- [ ] Example requests documented

---

## 📋 PHASE 2: INVOICE-STOCK INTEGRATION (Week 3)

### Integrate Stock Check with Invoice
- [ ] **InvoiceContainer.cs Modifications**
  - [ ] Inject IProductStockService
  - [ ] Before saving invoice, check stock for all items
  - [ ] If insufficient stock, throw exception with details
  - [ ] Show product name and available quantity in error
  - [ ] Create stock movement records on successful save

- [ ] **Invoice Validation**
  - [ ] Create method: ValidateInvoiceStock(invoiceDTO)
  - [ ] Check each item in Products array
  - [ ] Return list of unavailable items
  - [ ] Called before SaveHeader

- [ ] **Stock Deduction**
  - [ ] After invoice header saved, deduct stock
  - [ ] Call RemoveStock for each product
  - [ ] Use invoice number as reference
  - [ ] Log reason as "Sales - Invoice {InvoiceNumber}"
  - [ ] If deduction fails, rollback invoice

### API Modifications
- [ ] **InvoiceController.cs**
  - [ ] Add preliminary stock check endpoint
  - [ ] POST `/api/invoice/ValidateStockAvailability`
  - [ ] Returns list of items with availability status
  - [ ] Allows client to inform user before saving

- [ ] **Error Handling**
  - [ ] Handle "Insufficient Stock" error gracefully
  - [ ] Return APIResponse with clear error message
  - [ ] Include product names and required vs available

### Transaction Safety
- [ ] Invoice save + stock deduction in single transaction
- [ ] Rollback on any failure
- [ ] No partial updates (all or nothing)
- [ ] Test concurrent invoice creation (concurrency safety)

### Testing - Integration
- [ ] Create invoice with sufficient stock → Success
- [ ] Create invoice with insufficient stock → Fails with message
- [ ] Verify stock decreased after invoice creation
- [ ] Verify multiple items updated correctly
- [ ] Create 2 invoices concurrently → No race conditions
- [ ] Cancel/delete invoice → Restore stock (if implemented)
- [ ] Edit invoice (change quantity) → Adjust stock accordingly

### Error Scenarios
- [ ] Product not found in stock → Clear error
- [ ] Quantity not available → Show available qty
- [ ] Multiple items mixed available/unavailable → List all

### Logging
- [ ] Log before stock check
- [ ] Log after successful deduction
- [ ] Log failed attempts with reason
- [ ] Log transaction rollbacks

---

## 📋 PHASE 3: PURCHASE ORDER SYSTEM (Week 4)

### Database Tables
- [ ] Create `tbl_purchase_order` table
- [ ] Create `tbl_purchase_order_items` table
- [ ] Verify foreign key relationships

### Models
- [ ] Create `TblPurchaseOrder.cs`
- [ ] Create `TblPurchaseOrderItem.cs`
- [ ] Add to DbContext

### DTOs
- [ ] Create `CreatePurchaseOrderDTO.cs`
- [ ] Create `PurchaseOrderDTO.cs`
- [ ] Create `POReceiveItemDTO.cs`
- [ ] Create `ReceivePurchaseOrderDTO.cs`

### Service
- [ ] Create `IPurchaseOrderService.cs` interface
- [ ] Implement `PurchaseOrderService.cs`
  - [ ] CreatePurchaseOrder method
  - [ ] ReceivePurchaseOrder method (updates stock)
  - [ ] GetPendingOrders method
  - [ ] GetOrdersBySupplier method

### Controller
- [ ] Create `PurchaseOrderController.cs`
- [ ] POST `/api/purchaseorder/CreateOrder`
- [ ] POST `/api/purchaseorder/ReceiveOrder`
- [ ] GET `/api/purchaseorder/PendingOrders`

### Supplier Management (Phase 3b)
- [ ] Create `TblSupplier` model
- [ ] Create `SupplierDTO.cs`
- [ ] Create `ISupplierService` interface
- [ ] Implement `SupplierService.cs`
- [ ] Create `SupplierController.cs`

---

## 📋 PHASE 4: REPORTS & ANALYTICS (Week 5)

### Stock Reports
- [ ] Stock Summary Report
  - [ ] Total value of inventory
  - [ ] Items by stock status (Optimal/Low/Out)
  - [ ] Turnover metrics

- [ ] Low Stock Alert Report
  - [ ] Products below minimum stock level
  - [ ] Recommended reorder quantities
  - [ ] Days until stockout (based on sales velocity)

- [ ] Stock Movement Report
  - [ ] Date range filtered
  - [ ] Movement type breakdown
  - [ ] Variance analysis

- [ ] Stock Aging Report
  - [ ] Slow-moving items (not sold in X days)
  - [ ] Fast-moving items
  - [ ] Obsolete stock identification

### Sales Reports
- [ ] Daily Sales Summary
  - [ ] Total sales amount
  - [ ] Number of invoices
  - [ ] Items sold per day

- [ ] Sales by Product
  - [ ] Quantity sold per product
  - [ ] Revenue per product
  - [ ] Margin per product

- [ ] Sales by Customer
  - [ ] Customer-wise sales amount
  - [ ] Frequency of purchases
  - [ ] Average order value

- [ ] Top Products
  - [ ] Top 10 by quantity sold
  - [ ] Top 10 by revenue
  - [ ] Trending products

### Purchase Reports
- [ ] Purchase Orders Pending
  - [ ] Not yet received POs
  - [ ] Overdue deliveries
  - [ ] Expected delivery dates

- [ ] Supplier Performance
  - [ ] On-time delivery rate
  - [ ] Product quality issues
  - [ ] Price comparison

### Report Endpoints
- [ ] GET `/api/reports/stock-summary`
- [ ] GET `/api/reports/low-stock`
- [ ] GET `/api/reports/stock-movement`
- [ ] GET `/api/reports/sales-summary`
- [ ] GET `/api/reports/sales-by-product`
- [ ] GET `/api/reports/top-products`
- [ ] GET `/api/reports/pending-purchase-orders`

---

## 📋 OPTIONAL FEATURES (Later)

### Customer Credit Management
- [ ] Add `CreditLimit` to Customer table
- [ ] Add `AvailableCredit` property
- [ ] Validate credit before invoice creation
- [ ] Track credit usage

### Product Variants/SKUs
- [ ] Add `TblProductVariant` table
- [ ] Track stock per variant (size/color)
- [ ] Update invoice items to reference variant
- [ ] Modify stock service for variant-level tracking

### Multi-Warehouse Support
- [ ] Add `WarehouseId` to ProductStock
- [ ] Track inventory per warehouse
- [ ] Support stock transfers between warehouses
- [ ] Warehouse selection in invoices

### Returns Management
- [ ] Create `TblReturnNote` table
- [ ] Return item tracking
- [ ] Automatic stock replenishment on return
- [ ] Refund processing

### Barcode/QR Code Support
- [ ] Add barcode field to Product
- [ ] Barcode generation (EAN, Code128, etc.)
- [ ] QR code for invoices/items
- [ ] Mobile app integration (future)

### Serial Number Tracking
- [ ] For high-value items
- [ ] Serial number per unit
- [ ] Warranty tracking
- [ ] Device/asset management

---

## 🔍 CODE REVIEW CHECKLIST

For each new file/modification:

### Code Quality
- [ ] No compiler warnings or errors
- [ ] Follows naming conventions (PascalCase for classes/methods)
- [ ] Proper async/await usage
- [ ] No blocking calls
- [ ] Using .ConfigureAwait(false) where needed
- [ ] LINQ queries optimized

### Security
- [ ] Authorization checked on protected endpoints
- [ ] Input validation on all requests
- [ ] SQL injection prevention (using parameterized queries)
- [ ] No sensitive data in logs
- [ ] User ID captured for audit trail

### Performance
- [ ] Database queries use .AsNoTracking() when reading
- [ ] Relationships eager loaded where needed
- [ ] Proper indexing on frequently queried columns
- [ ] No N+1 query problems

### Maintainability
- [ ] Comments on complex logic
- [ ] XML documentation on public methods
- [ ] Consistent error handling
- [ ] Proper logging levels (Error, Warning, Info, Debug)
- [ ] Magic numbers abstracted to constants

### Testing
- [ ] Unit tests for service methods
- [ ] Integration tests for database operations
- [ ] API tests for endpoints
- [ ] Edge case handling tested

---

## 🧪 TESTING MATRIX

| Component | Unit Test | Integration | API Test |
|-----------|-----------|-------------|----------|
| StockService.GetProductStock | ✓ | ✓ | ✓ |
| StockService.AddStock | ✓ | ✓ | ✓ |
| StockService.RemoveStock | ✓ | ✓ | ✓ |
| StockService.CheckAvailability | ✓ | ✓ | ✓ |
| InvoiceContainer with stock check | ✓ | ✓ | ✓ |
| PurchaseOrderService | ✓ | ✓ | ✓ |
| Stock reports | - | ✓ | ✓ |

---

## 📊 PROGRESS TRACKING

### Phase 1 Progress
- Database: ___/2 tables created
- Models: ___/2 created
- DTOs: ___/2 created
- Service: Interface ☐ Implementation ☐
- Controller: ___/9 endpoints
- Testing: ___/100% complete

**Phase 1 Completion %: ____%**

### Phase 2 Progress
- Invoice validation: ____%
- Stock deduction: ____%
- Error handling: ____%
- Testing: ____%

**Phase 2 Completion %: ____%**

### Phase 3 Progress
- PO tables: ____%
- PO service: ____%
- Supplier management: ____%
- Testing: ____%

**Phase 3 Completion %: ____%**

---

## 🎯 GO-LIVE CHECKLIST

Before going to production:

### Functionality
- [ ] All CRUD operations working
- [ ] Stock calculations accurate
- [ ] Transactions handling edge cases
- [ ] Reports generating correctly
- [ ] No data loss issues

### Performance
- [ ] Load testing completed
- [ ] Database indexes created
- [ ] Query optimization done
- [ ] API response times acceptable
- [ ] No memory leaks

### Security
- [ ] All inputs validated
- [ ] Authorization working
- [ ] Sensitive data encrypted
- [ ] Audit logs complete
- [ ] Error messages don't expose internals

### Operations
- [ ] Database backup strategy defined
- [ ] Logging/monitoring in place
- [ ] Runbook created
- [ ] Support documentation ready
- [ ] Rollback plan defined

### Users
- [ ] User documentation written
- [ ] Training completed
- [ ] FAQ prepared
- [ ] Support team briefed

---

## 📞 HELP & RESOURCES

### Implementation Guides
- ✓ STORE_MANAGEMENT_REVIEW_AND_RECOMMENDATIONS.md
- ✓ STOCK_MANAGEMENT_QUICK_START.md
- ✓ STORE_MANAGEMENT_EXECUTIVE_SUMMARY.md
- ✓ STOCK_MANAGEMENT_API_EXAMPLES.http

### Tools & Extensions
- REST Client (VS Code extension)
- Postman (API testing)
- SQL Server Management Studio (database)
- Entity Framework Core documentation

### Questions to Resolve
- Warehouse multi-location needed?
- Product variants/SKUs needed?
- Customer credit limits?
- Barcode/QR code support?
- Integration with accounting software?

---

**Document Version:** 1.0  
**Last Updated:** March 10, 2026  
**Next Review:** After Phase 1 completion

---

## Notes Section
```
Write your notes here as you work through the checklist:

Phase 1 Start Date: ___________
Phase 1 Completion Date: ___________

Issues Encountered:
_________________________________________________________________
_________________________________________________________________

Lessons Learned:
_________________________________________________________________
_________________________________________________________________

Changes Made:
_________________________________________________________________
_________________________________________________________________
```
