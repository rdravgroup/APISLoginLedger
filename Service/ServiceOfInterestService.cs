using Microsoft.EntityFrameworkCore;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;

namespace store_app_apis.Service
{
    public class ServiceOfInterestService : IServiceOfInterestService
    {
        private readonly StoreAppContext _db;
        private readonly ILogger<ServiceOfInterestService> _logger;

        public ServiceOfInterestService(StoreAppContext db, ILogger<ServiceOfInterestService> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task<Helper.APIResponse> CreateServiceAsync(CreateServiceOfInterestRequest request, string createdBy, string createIp)
        {
            var response = new Helper.APIResponse();
            try
            {
                if (string.IsNullOrWhiteSpace(request.Name))
                    return new Helper.APIResponse { Result = "fail", ErrorMessage = "Name is required" };

                var entity = new TblServiceOfInterest
                {
                    Name = request.Name.Trim(),
                    Description = request.Description,
                    Active = string.IsNullOrWhiteSpace(request.Active) ? "Y" : request.Active,
                    CreateIp = createIp
                };

                _db.TblServiceOfInterests.Add(entity);
                await _db.SaveChangesAsync();

                response.Result = "pass";
                response.Data = new ServiceOfInterestDto { RecId = entity.Rec_Id, Name = entity.Name, Description = entity.Description, Active = entity.Active };
                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating service of interest");
                return new Helper.APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<Helper.APIResponse> UpdateServiceAsync(UpdateServiceOfInterestRequest request, string updatedBy, string updateIp)
        {
            try
            {
                var entity = await _db.TblServiceOfInterests.FindAsync(request.RecId);
                if (entity == null) return new Helper.APIResponse { Result = "fail", ErrorMessage = "Service not found" };

                entity.Name = request.Name.Trim();
                entity.Description = request.Description;
                if (!string.IsNullOrWhiteSpace(request.Active)) entity.Active = request.Active;
                entity.UpdatedDate = DateTime.UtcNow;
                entity.UpdateIp = updateIp;

                await _db.SaveChangesAsync();

                return new Helper.APIResponse { Result = "pass", Data = new ServiceOfInterestDto { RecId = entity.Rec_Id, Name = entity.Name, Description = entity.Description, Active = entity.Active } };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating service of interest");
                return new Helper.APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<Helper.APIResponse> DeleteServiceAsync(int recId, string requestedBy, string requestIp)
        {
            try
            {
                var entity = await _db.TblServiceOfInterests.FindAsync(recId);
                if (entity == null) return new Helper.APIResponse { Result = "fail", ErrorMessage = "Service not found" };

                _db.TblServiceOfInterests.Remove(entity);
                await _db.SaveChangesAsync();
                return new Helper.APIResponse { Result = "pass" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting service of interest");
                return new Helper.APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<Helper.APIResponse> ChangeStatusAsync(int recId, string newStatus, string requestedBy, string requestIp)
        {
            try
            {
                var entity = await _db.TblServiceOfInterests.FindAsync(recId);
                if (entity == null) return new Helper.APIResponse { Result = "fail", ErrorMessage = "Service not found" };
                entity.Active = newStatus;
                entity.UpdatedDate = DateTime.UtcNow;
                entity.UpdateIp = requestIp;
                await _db.SaveChangesAsync();
                return new Helper.APIResponse { Result = "pass" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error changing status for service of interest");
                return new Helper.APIResponse { Result = "fail", ErrorMessage = ex.Message };
            }
        }

        public async Task<IEnumerable<ServiceOfInterestDto>> ListServicesAsync(bool includeInactive = false)
        {
            var q = _db.TblServiceOfInterests.AsNoTracking().AsQueryable();
            if (!includeInactive)
                q = q.Where(s => s.Active == "Y");

            return await q.OrderBy(s => s.Name)
                          .Select(s => new ServiceOfInterestDto { RecId = s.Rec_Id, Name = s.Name, Description = s.Description, Active = s.Active })
                          .ToListAsync();
        }
    }
}
