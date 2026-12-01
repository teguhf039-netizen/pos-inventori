using MySql.Data.MySqlClient;
using PosInventori.Core.Bll;
using PosInventori.Core.Dal;

namespace PosInventori.App;

/// <summary>Perakitan BLL + DAL (satu-satunya tempat UI mengetahui implementasi repository).</summary>
static class AppServices
{
    public static Session Session { get; } = new Session();
    public static AuthService Auth;
    public static UserService Users;
    public static AuditService Audit;
    public static ProductService Products;
    public static SupplierService Suppliers;
    public static SaleService Sales;
    public static ReturnService Returns;
    public static PurchaseService Purchases;
    public static StockService Stock;
    public static ReportService Reports;
    public static BackupService Backup;

    public static void Init(string connectionString, string mysqlBin)
    {
        var userRepo = new UserRepository();
        var auditRepo = new AuditRepository();
        var productRepo = new ProductRepository();
        var saleRepo = new SaleRepository();

        Auth = new AuthService(userRepo, auditRepo, new SystemClock());
        Users = new UserService(userRepo, Session);
        Audit = new AuditService(auditRepo, Session);
        Products = new ProductService(productRepo, Session);
        Suppliers = new SupplierService(new SupplierRepository(), Session);
        Sales = new SaleService(saleRepo, productRepo, Session);
        Returns = new ReturnService(saleRepo, Session);
        Purchases = new PurchaseService(new PurchaseRepository(), Session);
        Stock = new StockService(productRepo, Session);
        Reports = new ReportService(new ReportRepository(), Session);

        var b = new MySqlConnectionStringBuilder(connectionString);
        Backup = new BackupService(Session, b.Server, (int)b.Port, b.UserID, b.Password, b.Database, mysqlBin);
    }
}
