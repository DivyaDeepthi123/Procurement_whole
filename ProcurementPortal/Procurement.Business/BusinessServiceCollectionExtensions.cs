using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Procurement.Business.Interfaces;
using Procurement.Business.Services;
using Procurement.Models.Entities;

namespace Procurement.Business;

public static class BusinessServiceCollectionExtensions
{
    public static IServiceCollection AddBusinessServices(this IServiceCollection services)
    {
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ISupplierService, SupplierService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IStockService, StockService>();
        services.AddScoped<IPurchaseRequestService, PurchaseRequestService>();
        services.AddScoped<IApprovalService, ApprovalService>();
        services.AddScoped<IDeliveryService, DeliveryService>();
        services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
        return services;
    }
}
