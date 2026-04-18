# Quick Reference - Invoice Enhancement Changes

## Summary of Changes

### 1. Database Schema
```sql
-- Added to tbl_Invoice
ALTER TABLE tbl_Invoice ADD is_inactive BIT NOT NULL DEFAULT 0;
CREATE INDEX IX_tbl_Invoice_is_inactive ON tbl_Invoice(is_inactive, company_id, customer_id);

-- Added to tbl_sales_productinfo  
ALTER TABLE tbl_sales_productinfo ADD is_inactive BIT NOT NULL DEFAULT 0;
CREATE INDEX IX_tbl_sales_productinfo_is_inactive ON tbl_sales_productinfo(is_inactive, invoice_number);
```

---

## Code Changes Reference

### Save Method - Key Changes

**1. Duplicate Check Logic (Year-Based)**
```csharp
// OLD: Company-scoped check
var dup = await _DBContext.TblInvoicesHeaders
    .FirstOrDefaultAsync(h => h.DisplayInvNumber == invoiceEntity.DisplayInvNumber 
        && h.CompanyId == invoiceEntity.CompanyId);

// NEW: Year-scoped + activity check
var dup = await _DBContext.TblInvoicesHeaders
    .FirstOrDefaultAsync(h => h.DisplayInvNumber == invoiceEntity.DisplayInvNumber 
        && h.InvoiceYear == invoiceEntity.InvoiceYear
        && h.IsInactive == false); // Only check active invoices
```

**2. Create Mode - Initialize IsInactive**
```csharp
var newHeader = mapper.Map<InvoiceCreateDTO, TblInvoiceHeader>(invoiceHeader);
newHeader.IsInactive = false; // New invoices are always active
```

**3. Detail Items - Initialize IsInactive**
```csharp
detail.IsInactive = false; // New items are always active
```

---

### Remove Method - Complete Redesign

**Soft Delete (Regular Users)**
```csharp
if (!isSuperAdmin)
{
    // Mark invoice as inactive
    _data.IsInactive = true;
    _data.UpdateDate = DateTime.UtcNow;
    _DBContext.Entry(_data).Property(e => e.IsInactive).IsModified = true;
    
    // Mark all items as inactive
    var items = await _DBContext.TblSalesProductinfo_S
        .Where(item => item.InvoiceNumber == _data.InvoiceNumber && item.IsInactive == false)
        .ToListAsync();
    
    foreach (var item in items)
    {
        item.IsInactive = true;
        item.UpdateDate = DateTime.UtcNow;
        _DBContext.Entry(item).Property(e => e.IsInactive).IsModified = true;
    }
}
```

**Hard Delete (Super Admin)**
```csharp
if (isSuperAdmin)
{
    // Only allow hard delete of inactive invoices
    if (!_data.IsInactive)
    {
        return Error("Can only permanently delete inactive invoices");
    }
    
    // Permanently remove
    _DBContext.TblInvoicesHeaders.Remove(_data);
    var items = await _DBContext.TblSalesProductinfo_S
        .Where(item => item.InvoiceNumber == _data.InvoiceNumber)
        .ToListAsync();
    _DBContext.TblSalesProductinfo_S.RemoveRange(items);
}
```

---

### Query Methods - Filter Active Only

**GetAllInvoicesWithCompanyCustomer()**
```csharp
from a in _DBContext.TblInvoicesHeaders.AsNoTracking()
where a.IsInactive == false // ADD THIS LINE
```

**GetInvoiceHeaderDetailsByNumber()**
```csharp
IQueryable<TblInvoiceHeader> query = this._DBContext.TblInvoicesHeaders.AsNoTracking()
    .Where(item => item.InvoiceNumber == invoiceno && item.IsInactive == false); // ADD is_inactive check
```

**GetSalesItemListByInvoiceNumber()**
```csharp
where sp.InvoiceNumber == invoiceno 
    && sp.IsInactive == false // ADD THIS LINE
    && h.IsInactive == false   // ADD THIS LINE
    && (isSuperAdmin || h.CompanyId == companyId)
```

---

## Duplicate Check Logic

### CREATE New Invoice
```csharp
// Check if DisplayInvNumber exists (same year, active only)
var dup = await db.TblInvoicesHeaders
    .FirstOrDefaultAsync(h => 
        h.DisplayInvNumber == newNumber 
        && h.InvoiceYear == newYear
        && h.IsInactive == false);

if (dup != null) return Error("Duplicate for this year");
```

### EDIT Existing Invoice
```csharp
// If changing DisplayInvNumber, check for conflicts
if (existingHeader.DisplayInvNumber != newNumber)
{
    var dup = await db.TblInvoicesHeaders
        .FirstOrDefaultAsync(h => 
            h.DisplayInvNumber == newNumber 
            && h.InvoiceNumber != existingHeader.InvoiceNumber // Don't match itself
            && h.InvoiceYear == newYear
            && h.IsInactive == false);
    
    if (dup != null) return Error("Duplicate for this year");
}
```

---

## Delete Authorization Logic

```
User Request: Delete Invoice X
        ↓
Is Super Admin? 
    ├─ NO → Soft Delete
    │   ├─ Set IsInactive = 1
    │   ├─ Mark all items IsInactive = 1
    │   ├─ Keep data in DB
    │   └─ Return Success
    │
    └─ YES → Check if Inactive?
        ├─ NO → Return Error: "Can only delete inactive"
        └─ YES → Hard Delete
            ├─ Delete invoice from DB
            ├─ Delete all items from DB
            └─ Return Success
```

---

## Model Properties

### TblInvoiceHeader.cs
```csharp
[Column("is_inactive")]
public bool IsInactive { get; set; } = false;
```

### TblSalesProductinfo.cs
```csharp
[Column("is_inactive")]
public bool IsInactive { get; set; } = false;
```

---

## Error Messages

| Scenario | Error Message |
|----------|---------------|
| Duplicate display# same year | "Display invoice number '{num}' already exists for year {year}." |
| Super admin delete active invoice | "Can only permanently delete invoices marked as inactive" |
| Unauthorized delete | "Unauthorized" |

---

## Testing Scenarios

### Save Invoice
```
Scenario: Create 2025/001 when 2025/001 exists (active)
Expected: FAIL ❌ "already exists for year 2025"

Scenario: Create 2025/001 when 2025/001 exists (inactive)
Expected: SUCCESS ✅ (because only active invoices block duplicates)

Scenario: Create 2026/001 when 2025/001 exists
Expected: SUCCESS ✅ (different year)

Scenario: Edit to change display# from 2025/001 to 2025/002 (where 002 doesn't exist)
Expected: SUCCESS ✅
```

### Remove Invoice
```
Scenario: Regular user deletes invoice
Expected: SOFT DELETE ✅
Result: is_inactive = 1, all items is_inactive = 1, data preserved

Scenario: Super admin deletes active invoice
Expected: FAIL ❌ "Can only permanently delete inactive"

Scenario: Super admin deletes inactive invoice
Expected: HARD DELETE ✅
Result: Removes from database completely
```

---

## Queries to Update in Codebase

**Find all query patterns that need updating:**
```
GREP: TblInvoicesHeaders|TblSalesProductinfo
ADD: && where.IsInactive == false
```

**Areas needing updates:**
- Report queries
- Dashboard queries
- Ledger/AR queries
- Tax report queries
- Financial report queries
- Search/list endpoints

---

## Rollback Plan (If Needed)

```sql
-- Remove columns
ALTER TABLE tbl_Invoice DROP COLUMN is_inactive;
ALTER TABLE tbl_sales_productinfo DROP COLUMN is_inactive;

-- Remove indexes
DROP INDEX IX_tbl_Invoice_is_inactive ON tbl_Invoice;
DROP INDEX IX_tbl_sales_productinfo_is_inactive ON tbl_sales_productinfo;
```

**Code Rollback:**
- Remove IsInactive from models
- Revert InvoiceContainer.cs to previous version (restore hard delete in Remove method)
- Remove is_inactive filters from all queries

---

## Performance Notes

**Index Strategy:**
- Index on `(is_inactive, company_id, customer_id)` for quick active invoice filtering
- Index on `(is_inactive, invoice_number)` for item queries
- These prevent table scans when filtering by is_inactive

**Query Optimization:**
- Always use `&& is_inactive == false` in WHERE clause before complex joins
- Push filter down to earliest possible point in LINQ query

---

**Last Updated:** 2026-04-02  
**Status:** Ready for Testing
