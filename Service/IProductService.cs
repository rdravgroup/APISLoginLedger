
using Microsoft.EntityFrameworkCore;
using store_app_apis.Helper;
using store_app_apis.Repos.Models;
using store_app_apis.Service;
public interface IProductService
{
    Task<List<ProductDTO>> Getall(string? companyId, bool isSuperAdmin = false);
    Task<ProductDTO> Getbycode(string code, string? companyId, bool isSuperAdmin = false);
    Task<List<ProductDTO>> Getbyname(string Category, string? companyId, bool isSuperAdmin = false);
    Task<APIResponse> SaveProduct(ProductDTO product, string? companyId);

    Task<APIResponse> RemoveProduct(string code, string? companyId, bool isSuperAdmin = false); // -> This is Asynchronuous Programming

}