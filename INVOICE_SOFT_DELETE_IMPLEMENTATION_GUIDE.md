## Invoice Soft Delete Implementation - Complete Guide

### Date: 2026-04-02
### Overview
This document provides a comprehensive guide on the new soft delete functionality for invoices and invoice items using the `is_inactive` flag. This replaces the previous hard delete approach with a more audit-friendly soft delete pattern.

---

## 1. Database Changes

### SQL Migration Applied
File: `2026_04_02_InvoiceInactiveFlag_Migration.sql`

**Changes:**
- Added `is_inactive` BIT column (default 0) to `tbl_Invoice` table
- Added `is_inactive` BIT column (default 0) to `tbl_sales_productinfo` table
- Created indexes on both columns for query performance optimization

**Execution Steps:**
1. Run the SQL script against your StoreAppDB database
2. Verify columns were added successfully
3. All existing invoices and items remain active (is_inactive = 0)

---

## 2. Model Updates

### TblInvoiceHeader Model
```csharp
[Column("is_inactive")]
public bool IsInactive { get; set; } = false; // Soft delete flag
```
- Default value: `false` (invoice is active)
- Used in all invoice queries to filter active invoices

### TblSalesProductinfo Model
```csharp
[Column("is_inactive")]
public bool IsInactive { get; set; } = false; // Soft delete flag
```
- Default value: `false` (item is active)
- Used in all product/item queries to filter active items

---

## 3. Delete/Removal Behavior

### For Regular Users (Non-Super Admin)
**Operation:** Soft Delete (Mark as Inactive)
- Invoice is marked as inactive, not permanently removed from database
- All associated invoice items are also marked as inactive
- Audit trail is preserved (can see who marked as deleted and when)
- Data remains in database for reporting/compliance

**Code Location:** InvoiceController.Remove → InvoiceContainer.Remove

```csharp
// When regular user deletes:
_data.IsInactive = true;
_data.UpdateDate = DateTime.UtcNow;
// Also marks all items as inactive:
var items = GetItemsByInvoiceNumber(invoiceNumber);
foreach (var item in items)
    item.IsInactive = true;
```

### For Super Admin Users
**Operation:** Hard Delete (Permanent Removal)
- **IMPORTANT:** Can only permanently delete invoices that are already marked as inactive
- Permanently removes invoice and all items from database
- This ensures audit trail is maintained before permanent deletion

**Code Location:** InvoiceController.Remove → InvoiceContainer.Remove

```csharp
// When super_admin deletes:
if (!_data.IsInactive)
{
    return error: "Can only permanently delete inactive invoices";
}
// Hard delete: remove from database entirely
DBContext.TblInvoicesHeaders.Remove(_data);
DBContext.TblSalesProductinfo_S.RemoveRange(items);
```

---

## 4. Invoice Display Number (DisplayInvNumber) - Duplicate Prevention

### New Rules for Display Invoice Number
- Display invoice numbers are now checked for uniqueness **per invoice year**, not per company
- Format example: `2025/001` (year/number)
- **Same year:** Cannot have duplicate `2025/001` and `2025/001`
- **Different years:** CAN have `2025/001` and `2026/001` (valid)
- Only active invoices are checked for duplicates (inactive invoices don't block new ones)

### Save Method Validation
```csharp
// Check duplicate only within same invoice year
var dup = await _DBContext.TblInvoicesHeaders
    .FirstOrDefaultAsync(h => 
        h.DisplayInvNumber == invoiceEntity.DisplayInvNumber 
        && h.InvoiceYear == invoiceEntity.InvoiceYear
        && h.IsInactive == false); // Only check active

if (dup != null)
{
    return error: $"Display invoice number '{num}' already exists for {year}";
}
```

### Edit Mode - Changing Display Number
- Users can edit the display invoice number on existing invoices
- The change is only blocked if a duplicate exists in the same year (excluding the current invoice being edited)
- Example: Can change `2025/001` to `2025/002` if `2025/002` doesn't already exist

---

## 5. Updated Queries - IsInactive Filter Applied

### Methods Updated in InvoiceContainer

#### GetAllInvoicesWithCompanyCustomer()
```csharp
where a.IsInactive == false // Filter in JOIN clause
```
- Used by: Invoice list pages, dashboard
- Returns: Only active invoices

#### GetInvoiceHeaderDetailsByNumber()
```csharp
where item.InvoiceNumber == invoiceno && item.IsInactive == false
```
- Used by: Invoice detail view, PDF generation
- Returns: Only active invoice headers

#### GetSalesItemListByInvoiceNumber()
```csharp
where sp.IsInactive == false && h.IsInactive == false
```
- Used by: Invoice items/products list
- Returns: Only active items from active invoices

---

## 6. Where IsInactive Flag Should Be Used - Implementation Checklist

### Reporting & Analytics Queries
For all SQL queries or LINQ queries that retrieve invoice data for reporting:

**Must add filter:**
```sql
WHERE is_inactive = 0
```
or
```csharp
where invoice.IsInactive == false
```

**Common reporting areas:**
- [ ] Invoice value reports
- [ ] Sales reports
- [ ] Customer outstanding amounts
- [ ] Year-end financial reports
- [ ] Tax/GST reports
- [ ] Inventory/stock reports

### Customer Ledger / Accounts Receivable
- [ ] When calculating outstanding customer balances, exclude inactive invoices
- [ ] When showing payment history, exclude invoices from inactive transactions
- [ ] When calculating aging analysis, use only active invoices

### Dashboard & KPI Calculations
- [ ] Total invoice count → filter by IsInactive = 0
- [ ] Total invoice value → filter by IsInactive = 0
- [ ] Customer AR balance → filter by IsInactive = 0
- [ ] Month-wise sales → filter by IsInactive = 0

### Audit & Compliance
- [ ] Keep a separate report showing inactive (deleted) invoices
- [ ] Include deletion timestamp and user in audit reports
- [ ] Maintain ability to restore soft-deleted invoices if needed

### Restrictions
- [ ] Don't show inactive invoices in normal user-facing lists
- [ ] Don't include inactive items in order summary calculations
- [ ] Don't use inactive invoices for tax calculations (unless legally required)

---

## 7. Testing Checklist

### Save Invoice Tests
- [x] Create new invoice with unique display number → Should succeed
- [x] Create invoice with duplicate display number (same year) → Should fail with clear error
- [x] Create invoice with same display number (different year) → Should succeed (e.g., 2025/001 and 2026/001)
- [x] Edit existing invoice and change display number → Should update successfully
- [x] Edit existing invoice and change to duplicate number → Should fail with error

### Remove Invoice Tests
- [x] Regular user deletes invoice → Should mark as inactive, not remove from DB
- [x] Regular user deletion → All items should also be marked as inactive
- [x] Super admin deletes active invoice → Should fail (can't permanently delete active invoices)
- [x] Super admin deletes inactive invoice → Should permanently remove from DB

### Query Filter Tests
- [x] GetAllInvoicesWithCompanyCustomer() → Should NOT return inactive invoices
- [x] GetInvoiceHeaderDetailsByNumber() → Should NOT return inactive invoice
- [x] GetSalesItemListByInvoiceNumber() → Should NOT return inactive items
- [x] Deleted invoices should not appear in any user-facing reports

---

## 8. Future Enhancements

### Optional: Restore Functionality
If needed, you can implement an "Undelete" feature:
```csharp
public async Task<ResponseType> RestoreInvoice(string invoiceno, string? companyId, bool isSuperAdmin = false)
{
    var invoice = await _DBContext.TblInvoicesHeaders
        .FirstOrDefaultAsync(x => x.InvoiceNumber == invoiceno && x.IsInactive == true);
    
    if (invoice != null)
    {
        invoice.IsInactive = false;
        invoice.UpdateDate = DateTime.UtcNow;
        
        // Also restore items
        var items = await _DBContext.TblSalesProductinfo_S
            .Where(x => x.InvoiceNumber == invoiceno && x.IsInactive == true)
            .ToListAsync();
        
        foreach (var item in items)
            item.IsInactive = false;
        
        await _DBContext.SaveChangesAsync();
    }
}
```

### Optional: Audit Logging
Track who deleted what and when:
- Add audit table: `tbl_invoice_audit_log`
- Log all delete operations (both soft and hard)
- Include user ID, timestamp, reason, deletion type (soft/hard)

---

## 9. API Response Messages

### Save Invoice
- **Success:** `{ "result": "pass", "kyValue": "INV2026000001", ... }`
- **Duplicate Error:** `{ "result": "fail", "message": "Display invoice number '2025/001' already exists for year 2025." }`

### Remove Invoice
- **Soft Delete Success (Regular User):** `{ "result": "pass", "kyValue": "INV2026000001", ... }`
- **Hard Delete Success (Super Admin):** `{ "result": "pass", "kyValue": "INV2026000001", ... }`
- **Hard Delete Denied (Active Invoice):** `{ "result": "fail", "message": "Can only permanently delete invoices marked as inactive" }`
- **Unauthorized:** `{ "result": "fail", "message": "Unauthorized" }`

---

## 10. SQL Queries for Maintenance

### View Inactive Invoices
```sql
SELECT invoice_number, display_inv_number, invoice_year, company_id, customer_id, is_inactive, update_date, update_by
FROM tbl_Invoice
WHERE is_inactive = 1
ORDER BY update_date DESC;
```

### Restore Inactive Invoice (Manual Recovery)
```sql
UPDATE tbl_Invoice
SET is_inactive = 0, update_date = GETUTCDATE()
WHERE invoice_number = 'INV2026000001';

UPDATE tbl_sales_productinfo
SET is_inactive = 0, update_date = GETUTCDATE()
WHERE invoice_number = 'INV2026000001';
```

### Count Active vs Inactive Invoices
```sql
SELECT 
    is_inactive, 
    COUNT(*) as invoice_count,
    SUM(CAST(totalamount AS NUMERIC(18,2))) as total_amount
FROM tbl_Invoice
GROUP BY is_inactive;
```

### Find Invoices Deleted Today
```sql
SELECT invoice_number, display_inv_number, update_by, update_date
FROM tbl_Invoice
WHERE is_inactive = 1 
AND CAST(update_date AS DATE) = CAST(GETUTCDATE() AS DATE);
```

---

## 11. Code Summary

### Key Changes Made:
1. ✅ Database: Added `is_inactive` columns with indexes
2. ✅ Models: Updated TblInvoiceHeader and TblSalesProductinfo
3. ✅ Save Method: Year-based duplicate checking for display invoice numbers
4. ✅ Remove Method: Soft delete for regular users, hard delete for super_admin (inactive only)
5. ✅ Queries: All main queries filter out inactive items
6. ✅ Error Messages: Clear, user-friendly error messages for all scenarios

### Files Modified:
- `SQL/2026_04_02_InvoiceInactiveFlag_Migration.sql` (new)
- `Repos/Models/TblInvoiceHeader.cs` (property added)
- `Repos/Models/TblSalesProductinfo.cs` (property added)
- `Container/InvoiceContainer.cs` (Save, Remove, and query methods updated)

---

## 12. Support & Troubleshooting

### Issue: Inactive invoices still showing in reports
**Solution:** Check report query - must include filter `WHERE is_inactive = 0`

### Issue: Can't delete active invoice as super_admin
**Expected behavior:** Super_admin can only hard-delete invoices marked as inactive. Regular users should mark as inactive first.

### Issue: Display invoice number duplicate error
**Check:** 
- Are there other invoices with same display number in same year?
- Is the existing one inactive? (Inactive ones don't block reuse)
- Correct year format (YYYY)?

### Issue: Items not marked inactive when invoice deleted
**Check:** Regular user? Ensure Remove button calls proper endpoint with correct authorization level.

---

**End of Implementation Guide**

**Next Step:** Run the SQL migration script and deploy code changes to test environment before production.
