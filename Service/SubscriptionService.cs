using Microsoft.EntityFrameworkCore;
using store_app_apis.Modal;
using store_app_apis.Repos;
using System;

namespace store_app_apis.Service
{
    public class SubscriptionService
    {
        private readonly StoreAppContext _db;

        public SubscriptionService(StoreAppContext context)
        {
            _db = context;
        }

        public async Task<CompanySubscriptionStatus?> GetCompanySubscriptionStatusAsync(string companyId)
        {
            if (string.IsNullOrWhiteSpace(companyId)) return null;
            return await _db.CompanySubscriptionStatuses
                .Where(x => x.CompanyId == companyId)
                .FirstOrDefaultAsync();
        }
    }
}
