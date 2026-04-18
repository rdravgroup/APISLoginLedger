# Customer Ledger API - Implementation Guide

## Overview
This guide shows which Customer Ledger API endpoints require Angular UI implementation and which are automated (background services).

---

## API Endpoints Summary

### **1. CORE READ ENDPOINTS** ✅ REQUIRES ANGULAR UI
These endpoints provide data for dashboards and reports. Angular must call these to display information.

| Endpoint | Method | Purpose | UI Component |
|----------|--------|---------|--------------|
| `/api/ledger/company/{companyId}/summary` | GET | Get company-level AR summary | Executive Dashboard |
| `/api/ledger/company/{companyId}/age-distribution` | GET | View AR by ageing buckets (0-30, 30-60, 60-90, 90+) | Ageing Report Chart |
| `/api/ledger/customers-outstanding/{companyId}` | GET | List customers with outstanding amounts | Outstanding AR List |
| `/api/ledger/customer/{customerId}` | GET | View customer ledger details | Customer Detail Page |
| `/api/ledger/customer/{customerId}/history` | GET | Transaction history for customer | Ledger History Table |
| `/api/ledger/customer/{customerId}/ageing-summary` | GET | Ageing snapshot timeline for customer | Ageing Graph/Timeline |

### **2. OPERATIONAL ENDPOINTS** ✅ REQUIRES ANGULAR UI
These endpoints handle business operations that users must perform through the UI.

| Endpoint | Method | Purpose | UI Component |
|----------|--------|---------|--------------|
| `/api/ledger/company/{companyId}/disputes` | GET | List outstanding disputes | Disputes List |
| `/api/ledger/disputes/create` | POST | Record a new dispute | Create Dispute Form |
| `/api/ledger/disputes/{disputeId}/resolve` | POST | Mark dispute as resolved | Resolve Dispute Modal |
| `/api/ledger/disputes/{disputeId}/notes` | POST | Add notes to dispute | Dispute Notes Section |
| `/api/ledger/adjustments/create` | POST | Record AR adjustment (write-off, allowance) | Adjustment Form |
| `/api/ledger/adjustments/{adjustmentId}/notes` | POST | Add notes to adjustment | Adjustment Details |
| `/api/ledger/payment-received` | POST | Record customer payment | Payment Receipt Form |
| `/api/ledger/collection-notes/{customerId}/add` | POST | Add collection notes | Collection Notes Section |
| `/api/ledger/{recordId}/approve-adjustment` | POST | Manager approval of write-offs | Approval Queue |
| `/api/ledger/{recordId}/reject-adjustment` | POST | Reject adjustment request | Rejection Modal |

### **3. ANALYSIS & REPORTING ENDPOINTS** ✅ REQUIRES ANGULAR UI
These endpoints provide advanced analytics and reporting capabilities.

| Endpoint | Method | Purpose | UI Component |
|----------|--------|---------|--------------|
| `/api/ledger/company/{companyId}/ar-analysis` | GET | AR metrics and trends | Analytics Dashboard |
| `/api/ledger/company/{companyId}/due-date-analysis` | GET | Analyze overdue AR by due date | Due Date Heatmap |
| `/api/ledger/customer/{customerId}/trend-analysis` | GET | Customer payment trend analysis | Customer Trend Chart |
| `/api/ledger/company/{companyId}/month-end-report` | GET | Month-end AR report | Month-End Report |
| `/api/ledger/company/{companyId}/director-summary` | GET | Executive summary for directors | Director Report |

---

## MAINTENANCE ENDPOINTS - CAN BE TRIGGERED MANUALLY
These endpoints run automatically via background services BUT can also be triggered manually by Admins through the API. Useful for immediate updates.

| Endpoint | Schedule | Purpose | Callable | Status |
|----------|----------|---------|----------|--------|
| `POST /api/ledger/maintenance/update-ageing` | Daily @ 1:00 AM | Recalculate ageing buckets | ✅ Yes (Admin only) | Manual + Automatic |
| `POST /api/ledger/maintenance/refresh-outstanding` | Daily @ 1:15 AM | Refresh outstanding summary table | ✅ Yes (Admin only) | Manual + Automatic |
| `POST /api/ledger/maintenance/create-snapshot` | 1st of month @ 2:00 AM | Create monthly ageing snapshot | ✅ Yes (Admin only) | Manual + Automatic |

**How to Use:**
- These endpoints are **visible in Swagger** / API Explorer
- **Admin users only** can call them
- They will run **immediately** when triggered, not wait for the scheduled time
- Returns `APIResponse { Result = "pass", ErrorMessage = null }` on success
- Useful for: Monthly close, ad-hoc reports, immediate data refresh before important decisions

---

## Manual Maintenance Trigger Examples

### 1. Manually Update Ageing Buckets
**Request:**
```
POST /api/ledger/maintenance/update-ageing
Authorization: Bearer <admin_token>
Content-Type: application/json
```

**Response (Success):**
```json
{
  "result": "pass",
  "errorMessage": null,
  "data": "Ageing buckets recalculated for 45 customers"
}
```

### 2. Manually Refresh Outstanding Summary
**Request:**
```
POST /api/ledger/maintenance/refresh-outstanding
Authorization: Bearer <admin_token>
Content-Type: application/json
```

**Response (Success):**
```json
{
  "result": "pass",
  "errorMessage": null,
  "data": "Outstanding summary refreshed. Total AR: $150,000, Collections: 92%"
}
```

### 3. Manually Create Ageing Snapshot
**Request:**
```
POST /api/ledger/maintenance/create-snapshot
Authorization: Bearer <admin_token>
Content-Type: application/json
```

**Response (Success):**
```json
{
  "result": "pass",
  "errorMessage": null,
  "data": "Monthly ageing snapshot created for 2026-03-01"
}
```

---

## Angular Implementation Checklist

### Optional: Admin Maintenance Panel (Can be added anytime)
- [ ] Create `MaintenancePanel` component (Admin only)
  - Show last run times for each maintenance job
  - Display "Trigger Now" buttons for manual updates
  - Show job status "Running", "Success", "Failed"
  - Useful for: Month-end close, ad-hoc refreshes before reports

### Phase 1: Core Dashboard (Week 1)
- [ ] Create `CustomerLedgerDashboard` component
- [ ] Implement `GetCompanySummary()` - Show total AR, DSO, collection rate
- [ ] Implement `GetAgeDistribution()` - Display ageing buckets chart
- [ ] Add summary KPI cards (Total AR, Overdue %, Average DSO)

### Phase 2: Lists & Details (Week 2)
- [ ] Create `OutstandingARList` component
- [ ] Implement `GetCustomersOutstanding()` - Paginated table with sorting/filtering
- [ ] Create `CustomerLedgerDetail` component
- [ ] Implement `GetCustomerLedger()` - Full customer history

### Phase 3: Operations (Week 3)
- [ ] Create `DisputeManagement` component
  - Display disputes list
  - Create new dispute form
  - Resolve dispute modal
- [ ] Create `AdjustmentForm` component
  - Record write-offs, allowances
  - Manager approval workflow
- [ ] Create `PaymentRecord` component
  - Record customer payments
  - Auto-update aging

### Phase 4: Advanced Features (Week 4)
- [ ] Create `ARAnalytics` component
  - AR trends over time
  - Due date analysis heatmap
  - Collection trends by customer
- [ ] Create `CollectionNotes` component
  - Add collection notes
  - View history
- [ ] Create `MonthEndReport` component
  - Generate and export month-end AR report

---

## API Data Models

### Company Summary
```json
{
  "totalAR": 150000,
  "totalDue": 35000,
  "daysOutstanding": 45,
  "collectionRate": 0.92,
  "largestCustomer": "ABC Corp",
  "currency": "USD"
}
```

### Age Distribution
```json
{
  "bucket_0_30": { "days": "0-30", "amount": 50000, "percentage": 33 },
  "bucket_30_60": { "days": "30-60", "amount": 35000, "percentage": 23 },
  "bucket_60_90": { "days": "60-90", "amount": 40000, "percentage": 27 },
  "bucket_90_plus": { "days": "90+", "amount": 25000, "percentage": 17 }
}
```

### Customer Outstanding
```json
{
  "customerId": 123,
  "customerName": "ABC Corporation",
  "totalInvoiced": 100000,
  "totalPaid": 65000,
  "balance": 35000,
  "daysOutstanding": 50,
  "lastPaymentDate": "2024-01-15"
}
```

---

## Environment Setup

### Required NuGet Packages (Already Installed)
- `Hangfire.AspNetCore` - Background job scheduling
- `Hangfire.SqlServer` - SQL Server job storage
- `IdentityModel` - JWT token handling
- `AutoMapper` - DTO mapping

### Background Service Configuration
```csharp
// Startup/Program.cs
services.AddHangfire(config => config.UseSqlServerStorage(connectionString));
services.AddHangfireServer();

// Configure recurring jobs
RecurringJob.AddOrUpdate<IAgeingMaintenanceService>(
    "daily-ageing-update",
    x => x.UpdateAgeingBuckets(null),
    "0 1 * * *"  // Daily at 1 AM
);
```

---

## Security & Permissions

| Role | Permissions |
|------|------------|
| Finance Manager | Read all, Create disputes, Record payments, Add notes |
| Finance Director | Read reports, Approve/Reject adjustments, View analytics |
| Admin | All operations + Manual maintenance trigger access |
| Sales Manager | View customer ledger (read-only) |

---

## Testing Strategy

### API Testing
- Use Postman or REST Client for endpoint validation
- Test ageing calculations with edge cases (past due, future dates)
- Verify payment allocation logic

### Angular Testing
- Unit tests for dashboard calculations
- Integration tests for API calls
- E2E tests for dispute workflow

---

## Migration Notes
- Existing AR data already migrated by `BuildAgeingBucketsAsync()`
- Historical transactions preserved in `InvoiceHeaders` table
- Outstanding summary pre-calculated for performance
- Ageing snapshots available for historical analysis

