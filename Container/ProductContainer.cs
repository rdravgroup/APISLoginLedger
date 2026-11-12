using AutoMapper;
using DocumentFormat.OpenXml.InkML;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Helper;
using store_app_apis.Repos;
using store_app_apis.Repos.Models;

namespace store_app_apis.Container
{
    public class ProductContainer : IProductService
    {
        private readonly Repos.StoreAppContext _DBContext;
        private readonly IMapper mapper;
        private readonly ILogger<ProductContainer> _logger;
        public ProductContainer(Repos.StoreAppContext dBContext, IMapper mapper, ILogger<ProductContainer> logger)
        {
            this._DBContext = dBContext;
            this.mapper = mapper;
            this._logger = logger;
        }
        public async Task<List<ProductDTO>> Getall(string? companyId, bool isSuperAdmin = false)
        {
            try
            {
                IQueryable<TblProduct> query = this._DBContext.TblProducts.AsNoTracking();
                if (!string.IsNullOrWhiteSpace(companyId))
                {
                    query = query.Where(p => p.CompanyId == companyId);
                }
                else if (!isSuperAdmin) return new List<ProductDTO>();
                var productlist = await query.ToListAsync();
                if (productlist != null && productlist.Count > 0)
                {
                    var _proddata = this.mapper.Map<List<TblProduct>, List<ProductDTO>>(productlist);
                    return _proddata;
                }
                return new List<ProductDTO>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in ProductContainer.Getall");
                return new List<ProductDTO>();
            }
        }

        public async Task<ProductDTO> Getbycode(string code, string? companyId, bool isSuperAdmin = false)
        {
            try
            {
                IQueryable<TblProduct> query = this._DBContext.TblProducts.Where(item => item.UniqueKeyID == code);
                if (!string.IsNullOrWhiteSpace(companyId))
                {
                    query = query.Where(p => p.CompanyId == companyId);
                }
                else if (!isSuperAdmin) return new ProductDTO();
                var productdata = await query.FirstOrDefaultAsync();
                if (productdata != null)
                {
                    var _proddata = this.mapper.Map<TblProduct, ProductDTO>(productdata);
                    return _proddata;
                }
                return new ProductDTO();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in ProductContainer.Getbycode for code: {Code}", code);
                return new ProductDTO();
            }
        }
        public async Task<List<ProductDTO>> Getbyname(string name, string? companyId, bool isSuperAdmin = false)
        {
            try
            {
                IQueryable<TblProduct> query = this._DBContext.TblProducts.Where(item => item.ProductName == name);
                if (!string.IsNullOrWhiteSpace(companyId))
                {
                    query = query.Where(p => p.CompanyId == companyId);
                }
                else if (!isSuperAdmin) return new List<ProductDTO>();
                var productdata = await query.ToListAsync();
                if (productdata != null)
                {
                    return this.mapper.Map<List<TblProduct>, List<ProductDTO>>(productdata);
                }
                return new List<ProductDTO>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in ProductContainer.Getbyname for name: {Name}", name);
                return new List<ProductDTO>();
            }
        }
        public async Task<APIResponse> SaveProduct(ProductDTO product, string? companyId)
        {
            APIResponse response = new APIResponse();
            try
            {
                var validationError = ValidateProduct(product);
                if (validationError != null)
                {
                    response.Result = "fail";
                    response.ErrorMessage = validationError;
                    response.responseCode = 400;
                    return response;
                }

                string Result = string.Empty;
                int processcount = 0;
                TblProduct? savedProduct = null;
                if (product != null)
                {
                    using (var dbtransaction = await this._DBContext.Database.BeginTransactionAsync())
                    {
                        // check exist product
                        var _product = !string.IsNullOrEmpty(product.UniqueKeyID) 
                            ? await this._DBContext.TblProducts.FirstOrDefaultAsync(item => item.UniqueKeyID == product.UniqueKeyID)
                            : null;
                        if (_product != null)
                        {
                            savedProduct = _product;
                            //update here
                            _product.ProductName = product.ProductName;
                            _product.Measurement = product.Measurement;
                            _product.HsnSacNumber = product.HsnSacNumber;
                            _product.Remark = product.Remark;
                            _product.CategoryCode = product.CategoryCode;
                            _product.TotalGstRate = product.TotalGstRate;
                            _product.CgstRate = product.CgstRate;
                            _product.ScgstRate = product.ScgstRate;
                            _product.RateWithTax = product.RateWithTax;
                            _product.RateWithoutTax = product.RateWithoutTax;
                            _product.DiscountType = NormalizeDiscountType(product.DiscountType);
                            _product.DiscountValue = Math.Max(0m, product.DiscountValue ?? 0m);
                            _product.PurchaseRate = product.PurchaseRate;
                            _product.PurchaseRateDate = product.PurchaseRateDate;
                            _product.StockQty = product.StockQty ?? _product.StockQty;
                            _product.MinStockQty = product.MinStockQty ?? _product.MinStockQty;
                            _product.MaxStockQty = product.MaxStockQty ?? _product.MaxStockQty;
                            _product.ReorderLevel = product.ReorderLevel ?? _product.ReorderLevel;
                            _product.LastPurchaseRate = product.LastPurchaseRate ?? _product.LastPurchaseRate;
                            _product.LastPurchaseDate = product.LastPurchaseDate ?? _product.LastPurchaseDate;
                            _product.UpdateDate = DateTime.UtcNow;
                            _product.UpdateIp = product.UpdateIp;
                            _product.IsActive = product.IsActive;
                            _product.Remark = product.Remark;
                            
                            // await this._DBContext.SaveChangesAsync();
                        }
                        else
                        {
                            // create new record
                            var _newproduct = new TblProduct()
                            {
                                ProductName = product.ProductName,
                                Measurement = product.Measurement,
                                HsnSacNumber = product.HsnSacNumber,
                                CategoryCode = product.CategoryCode,
                                TotalGstRate = product.TotalGstRate,
                                CgstRate = product.CgstRate,
                                ScgstRate = product.ScgstRate,
                                RateWithTax = product.RateWithTax,
                                RateWithoutTax = product.RateWithoutTax,
                                DiscountType = NormalizeDiscountType(product.DiscountType),
                                DiscountValue = Math.Max(0m, product.DiscountValue ?? 0m),
                                PurchaseRate = product.PurchaseRate,
                                PurchaseRateDate = product.PurchaseRateDate,
                                CreateIp = product.CreateIp,
                                IsActive = product.IsActive,
                                Remark = product.Remark,
                                UniqueKeyID = await UniqueKeyGenerator.GenerateKeyAsync(_DBContext, "PROD"),
                                CompanyId = companyId,
                                StockQty = product.StockQty ?? 0,
                                MinStockQty = product.MinStockQty ?? 0,
                                MaxStockQty = product.MaxStockQty ?? 0,
                                ReorderLevel = product.ReorderLevel ?? 0,
                                LastPurchaseRate = product.LastPurchaseRate ?? product.PurchaseRate ?? 0,
                                LastPurchaseDate = product.LastPurchaseDate ?? product.PurchaseRateDate
                            };
                            savedProduct = _newproduct;
                            await this._DBContext.TblProducts.AddAsync(_newproduct);
                            // await this._DBContext.SaveChangesAsync();
                        }
                        processcount++;
                        if (processcount > 0)
                        {
                            await this._DBContext.SaveChangesAsync();
                            await dbtransaction.CommitAsync();
                            //  return new ResponseType() { KyValue = product.Rec_Id.ToString(), Result = "pass" };
                            response.Result = "pass";
                            response.ErrorMessage = "Data saved successfully";
                            response.responseCode = 200;
                            response.Data = new
                            {
                                uniqueKeyID = savedProduct?.UniqueKeyID,
                                productName = savedProduct?.ProductName,
                                measurement = savedProduct?.Measurement,
                                categoryCode = savedProduct?.CategoryCode,
                                rateWithoutTax = savedProduct?.RateWithoutTax,
                                rateWithTax = savedProduct?.RateWithTax,
                                totalGstRate = savedProduct?.TotalGstRate,
                                discountType = savedProduct?.DiscountType,
                                discountValue = savedProduct?.DiscountValue
                            };
                        }
                        else
                        {
                            await dbtransaction.RollbackAsync();
                        }
                        //if (product.Variants != null && product.Variants.Count > 0)
                        //{
                        //    product.Variants.ForEach(item =>
                        //    {
                        //        var _resp = SaveProductVariant(item, product.Code);
                        //        if (_resp.Result)
                        //        {
                        //            processcount++;
                        //        }
                        //    });
                        //    if (processcount == product.Variants.Count)
                        //    {
                        //        await this._DBContext.SaveChangesAsync();
                        //        await dbtransaction.CommitAsync();
                        //        return new ResponseType() { KyValue = product.Code, Result = "pass" };
                        //    }
                        //    else
                        //    {
                        //        await dbtransaction.RollbackAsync();
                        //    }
                        //}
                    }
                }
                else
                {
                    response.Result = "fail";
                    response.ErrorMessage = "Product missing";
                    response.responseCode = 400;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in ProductContainer.SaveProduct for product: {ProductName}", product?.ProductName);
                response.Result = "fail";
                response.ErrorMessage = $"Failed to save: {ex.Message}";
                response.responseCode = 500;
            }
            return response;
            // return new ResponseType() { KyValue = string.Empty, Result = "fail" };
        }

        private static string? ValidateProduct(ProductDTO? product)
        {
            if (product == null) return "Product is required.";
            if (string.IsNullOrWhiteSpace(product.ProductName)) return "Product name is required.";
            if (product.ProductName.Length > 200) return "Product name cannot exceed 200 characters.";
            if (product.Measurement?.Length > 10) return "Measurement cannot exceed 10 characters.";
            if (product.HsnSacNumber?.Length > 20) return "HSN/SAC number cannot exceed 20 characters.";
            if (product.CategoryCode?.Length > 20) return "Category code cannot exceed 20 characters.";
            if (product.Remark?.Length > 200) return "Remark cannot exceed 200 characters.";
            if (product.CreateIp?.Length > 20 || product.UpdateIp?.Length > 20) return "IP address cannot exceed 20 characters.";
            if (product.UniqueKeyID?.Length > 20) return "Unique product ID cannot exceed 20 characters.";
            if (product.CompanyId?.Length > 20) return "Company ID cannot exceed 20 characters.";
            if (!string.IsNullOrWhiteSpace(product.DiscountType) && !new[] { "percentage", "manual" }.Contains(product.DiscountType.Trim().ToLowerInvariant())) return "Discount type must be percentage or manual.";
            if (product.DiscountValue < 0) return "Discount value cannot be negative.";
            if (string.Equals(product.DiscountType, "percentage", StringComparison.OrdinalIgnoreCase) && product.DiscountValue > 100) return "Discount percentage cannot exceed 100%.";

            var numericFields = new (string Name, decimal? Value)[]
            {
                ("Rate without tax", product.RateWithoutTax),
                ("Rate with tax", product.RateWithTax),
                ("Purchase rate", product.PurchaseRate),
                ("Stock quantity", product.StockQty),
                ("Minimum stock quantity", product.MinStockQty),
                ("Maximum stock quantity", product.MaxStockQty),
                ("Reorder level", product.ReorderLevel),
                ("Last purchase rate", product.LastPurchaseRate)
            };
            foreach (var field in numericFields)
            {
                if (field.Value is < 0m) return $"{field.Name} cannot be negative.";
                if (field.Value.HasValue && field.Value.Value > 999999999999999.999m)
                    return $"{field.Name} is too large. Maximum supported value is 999999999999999.999.";
                if (field.Value.HasValue && decimal.Round(field.Value.Value, 3) != field.Value.Value)
                    return $"{field.Name} can have at most 3 decimal places.";
            }

            var taxFields = new (string Name, decimal? Value)[]
            {
                ("CGST rate", product.CgstRate),
                ("SGST rate", product.ScgstRate),
                ("Total GST rate", product.TotalGstRate)
            };
            foreach (var field in taxFields)
            {
                if (field.Value is < 0m or > 100m) return $"{field.Name} must be between 0 and 100.";
                if (field.Value.HasValue && decimal.Round(field.Value.Value, 2) != field.Value.Value)
                    return $"{field.Name} can have at most 2 decimal places.";
            }

            return null;
        }

        private static string NormalizeDiscountType(string? value)
            => string.Equals(value, "manual", StringComparison.OrdinalIgnoreCase) ? "manual" : "percentage";

        public async Task<APIResponse> RemoveProduct(string code, string? companyId, bool isSuperAdmin = false)
        {
            APIResponse response = new APIResponse();
            try
            {
                //TblCustomer _customer = this.mapper.Map<Customermodal, TblCustomer>(data);
                //await this.context.TblCustomers.AddAsync(_customer);
                //await this.context.SaveChangesAsync();
                IQueryable<TblProduct> query = this._DBContext.TblProducts.Where(p => p.UniqueKeyID == code);
                if (!isSuperAdmin)
                {
                    if (string.IsNullOrWhiteSpace(companyId))
                    {
                        response.responseCode = 404;
                        response.ErrorMessage = "Data Not Found";
                        return response;
                    }
                    query = query.Where(p => p.CompanyId == companyId);
                }
                var _cat = await query.FirstOrDefaultAsync();
                if (_cat != null)
                {
                    this._DBContext.TblProducts.Remove(_cat);
                    await this._DBContext.SaveChangesAsync();

                    response.responseCode = 200;
                    response.Result = "pass";
                }
                else
                {
                    response.responseCode = 404;
                    response.ErrorMessage = "Data Not Found";
                }

                // return new APIResponse { Status = true, Message = "Record Created Successfully" };
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Error in ProductContainer.RemoveProduct for code: {Code}", code);
                response.responseCode = 400;
                response.ErrorMessage = ex.Message;
            }
            return response;
        }
    }
}


