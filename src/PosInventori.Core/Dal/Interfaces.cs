using System.Data;
using PosInventori.Core.Models;

namespace PosInventori.Core.Dal;

public interface IUserRepository
{
    Task<User> GetByUsernameAsync(string username);
    Task UpdateLoginStateAsync(int userId, int failedAttempts, DateTime? lockedUntil);
    Task<DataTable> GetAllAsync();
    Task CreateAsync(User user);
    Task SetActiveAsync(int userId, bool active);
}

public interface IAuditRepository
{
    Task AddAsync(int? userId, string username, string action, string detail);
    Task<DataTable> GetRecentAsync(int limit);
}

public interface IProductRepository
{
    Task<PagedResult<Product>> SearchAsync(string keyword, int? categoryId, int page, int pageSize);
    Task<Product> GetByBarcodeAsync(string barcode);
    Task InsertAsync(Product p);
    Task UpdateAsync(Product p);
    Task DeactivateAsync(int id);
    Task<List<Category>> GetCategoriesAsync();
    Task<DataTable> GetLowStockAsync();
    Task<DataTable> GetStockCardAsync(int productId);
}

public interface ISupplierRepository
{
    Task<List<Supplier>> GetAllAsync();
    Task InsertAsync(Supplier s);
    Task UpdateAsync(Supplier s);
}

public interface ISaleRepository
{
    Task<SaleReceipt> CheckoutAsync(int userId, int? customerId, IList<CartItem> items, decimal trxDiscount, decimal paid);
    Task<SaleReceipt> GetReceiptByInvoiceAsync(string invoice);
    Task<int> ReturnAsync(int saleId, int userId, IList<ReturnItemInput> items);
}

public interface IPurchaseRepository
{
    Task<string> CreateAsync(int supplierId, int userId, IList<PurchaseItemInput> items);
    Task<DataTable> GetOpenAsync();
    Task ReceiveAsync(int purchaseId, int userId);
}

public interface IReportRepository
{
    Task<DataTable> GetDailyAsync(DateTime from, DateTime to);
    Task<DataTable> GetMonthlyAsync(DateTime from, DateTime to);
    Task<DataTable> GetLast30DaysAsync();
    Task<DataTable> ExplainDailyAsync(DateTime from, DateTime to);
}
