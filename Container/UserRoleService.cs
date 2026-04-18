using Microsoft.EntityFrameworkCore;
using store_app_apis.Helper;
using store_app_apis.Modal;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;
using store_app_apis.Service;

namespace store_app_apis.Container
{
    public class UserRoleService : IUserRoleService
    {
        private readonly Repos.StoreAppContext context;
        public UserRoleService(Repos.StoreAppContext learndata)
        {
            this.context = learndata;
        }
        public async Task<APIResponse> AssignRolePermission(List<TblRolepermission> _data)
        {
            var response = new APIResponse();
            try
            {
                using var dbtransaction = await this.context.Database.BeginTransactionAsync();

                if (_data != null && _data.Count > 0)
                {
                    foreach (var item in _data)
                    {
                        var existing = await this.context.TblRolepermissions
                            .FirstOrDefaultAsync(x => x.Userrole == item.Userrole && x.Menucode == item.Menucode);

                        if (existing != null)
                        {
                            // Update existing
                            existing.Haveview = item.Haveview;
                            existing.Haveadd = item.Haveadd;
                            existing.Haveedit = item.Haveedit;
                            existing.Havedelete = item.Havedelete;
                        }
                        else
                        {
                            // Add new
                            item.Id = 0; // ensure EF treats it as new
                            await this.context.TblRolepermissions.AddAsync(item);
                        }
                    }

                    await this.context.SaveChangesAsync();
                    await dbtransaction.CommitAsync();

                    response.Result = "pass";
                    response.ErrorMessage = "Data saved successfully";
                }
                else
                {
                    response.Result = "fail";
                    response.ErrorMessage = "No data to save";
                }
            }
            catch (Exception ex)
            {
                response.Result = "fail";
                response.ErrorMessage = $"Failed exception: {ex.Message}";
            }
            return response;
        }

        public async Task<List<TblMenu>> GetAllMenus()
        {
            return await this.context.TblMenus.Where(m => m.Status == true).ToListAsync();
        }

        public async Task<List<TblRole>> GetAllRoles()
        {
            return await this.context.TblRoles.Where(r => r.Status == true).ToListAsync();
        }

       public async Task<List<AppMenus>> GetAllMenusByRole(string userrole)
        {
            var accessdata = await (from menu in this.context.TblRolepermissions
                                   where menu.Userrole == userrole && menu.Haveview
                                   join m in this.context.TblMenus on menu.Menucode equals m.Code
                                   where m.Status == true
                                   select new AppMenus
                                   {
                                       Menucode = menu.Menucode,
                                       Menuname = m.Name
                                   }).ToListAsync();
            return accessdata;
        }

        public async Task<MenuPermission> GetAllMenusPermissionByRole(string userrole, string menucode)
        {
            var _data = await (from perm in this.context.TblRolepermissions
                              where perm.Userrole == userrole && perm.Menucode == menucode
                              join m in this.context.TblMenus on perm.Menucode equals m.Code into _jointable
                              from p in _jointable.DefaultIfEmpty()
                              select new MenuPermission
                              {
                                  Menucode = perm.Menucode,
                                  Menuname = p != null ? p.Name : string.Empty,
                                  Haveview = perm.Haveview,
                                  Haveadd = perm.Haveadd,
                                  Haveedit = perm.Haveedit,
                                  Havedelete = perm.Havedelete
                              }).FirstOrDefaultAsync();
            return _data ?? new MenuPermission();
        }
    }
}
