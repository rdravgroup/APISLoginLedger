# Migration and Multi-Tenancy Notes

Summary of changes applied for multi-tenant support (company code):

- New company-scoped column: `companyid` added to key tables (users, customers, products, quickinvoice, invoice headers, product images).
- New default demo company: `COMP00000` assigned to new registrants.
- JWT tokens now include a `CompanyId` claim; controllers read `User.FindFirst("CompanyId")`.
- Services and containers accept `companyId` and `isSuperAdmin` parameters and apply company filters when `isSuperAdmin` is false.

DB steps performed (user executed):

- ALTER TABLE ... ADD COLUMN `companyid` to several tables and backfilled existing rows with 'COMP00000'.
- Inserted a demo company row into `tbl_company` if missing.

Files/areas changed (representative):

- `Repos\Models\TblUser.cs` — added `CompanyId` property
- `Container\UserService.cs` — set `CompanyId = "COMP00000"` for new users; added claim to token
- `Modal/*DTOs*`, `Repos\Models\*` — added `CompanyId` where appropriate (Customer/Product/QuickInvoice)
- `Controllers/*Controller.cs` — read company claim, compute `isSuper`, pass to services
- `Container\InvoiceContainer.cs` — consolidated `Save` to be company-aware and added company-scoped duplicate check
- `Controllers\QuickInvoiceController.cs` — enforced company scoping on CRUD

How to test (quick smoke checks):

1. Start the API:

```powershell
dotnet run --project "d:\App_Development\store-app-apis\store-app-apis.csproj" --urls "http://localhost:5005"
```

2. Verify unauthenticated endpoints (swagger):

```powershell
Invoke-RestMethod -Uri http://localhost:5005/swagger/v1/swagger.json
```

3. To test protected endpoints, obtain a JWT (use existing user credentials) via your auth endpoint, then include `Authorization: Bearer <token>` in requests. Tokens now include `CompanyId` claim.

Notes / Next work recommended:

- Finish sweeping all DTOs and services to accept and propagate `companyId` where missing.
- Review `InvoiceContainer.Save` to re-add any detailed logging or special-case validation you need preserved.
- Decide whether `menu`/`role` entities should be tenant-scoped or global; implement accordingly.
- Add integration tests that mock tokens with different `CompanyId` values and assert tenant isolation.

If you want, I will run the server and perform the quick smoke checks now and paste results.
