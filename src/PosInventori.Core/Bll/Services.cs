using System.Data;
using System.Diagnostics;
using PosInventori.Core.Dal;
using PosInventori.Core.Models;

namespace PosInventori.Core.Bll;

public class AuthService
{
    public const int MaxFailed = 3;
    public const int LockMinutes = 5;
    private readonly IUserRepository _users;
    private readonly IAuditRepository _audit;
    private readonly IClock _clock;

    public AuthService(IUserRepository users, IAuditRepository audit, IClock clock)
    { _users = users; _audit = audit; _clock = clock; }

    public async Task<LoginResult> LoginAsync(string username, string password)
    {
        username = (username ?? "").Trim();
        if (username.Length == 0 || string.IsNullOrEmpty(password))
            return new LoginResult { Message = "Username dan password wajib diisi." };

        var user = await _users.GetByUsernameAsync(username);
        if (user == null || !user.IsActive)
        {
            await _audit.AddAsync(null, username, "LOGIN_FAILED", "Username tidak dikenal / nonaktif");
            return new LoginResult { Message = "Username atau password salah." };
        }

        if (user.LockedUntil.HasValue && user.LockedUntil.Value > _clock.Now)
            return new LoginResult { Message = "Akun terkunci sampai " + user.LockedUntil.Value.ToString("HH:mm:ss") + "." };

        if (!PasswordHasher.Verify(password, user.PasswordSalt, user.PasswordHash))
        {
            int failed = user.FailedAttempts + 1;
            if (failed >= MaxFailed)
            {
                var until = _clock.Now.AddMinutes(LockMinutes);
                await _users.UpdateLoginStateAsync(user.Id, 0, until);
                await _audit.AddAsync(user.Id, user.Username, "ACCOUNT_LOCKED",
                    "Gagal login " + MaxFailed + " kali, terkunci " + LockMinutes + " menit");
                return new LoginResult { Message = "Gagal " + MaxFailed + " kali. Akun terkunci " + LockMinutes + " menit." };
            }
            await _users.UpdateLoginStateAsync(user.Id, failed, null);
            await _audit.AddAsync(user.Id, user.Username, "LOGIN_FAILED", "Password salah (" + failed + "/" + MaxFailed + ")");
            return new LoginResult { Message = "Username atau password salah." };
        }

        await _users.UpdateLoginStateAsync(user.Id, 0, null);
        await _audit.AddAsync(user.Id, user.Username, "LOGIN_SUCCESS", null);
        return new LoginResult { Success = true, User = user, Message = "OK" };
    }
}

public class UserService
{
    private readonly IUserRepository _repo; private readonly Session _s;
    public UserService(IUserRepository repo, Session s) { _repo = repo; _s = s; }

    public Task<DataTable> GetAllAsync() { _s.Require(Permission.ManageUsers); return _repo.GetAllAsync(); }

    public async Task CreateAsync(string username, string fullName, string password, string role)
    {
        _s.Require(Permission.ManageUsers);
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(fullName))
            throw new BusinessException("Username dan nama lengkap wajib diisi.");
        if (password == null || password.Length < 8) throw new BusinessException("Password minimal 8 karakter.");
        if (role != RoleNames.Admin && role != RoleNames.Kasir && role != RoleNames.Gudang)
            throw new BusinessException("Role tidak valid.");
        string salt = PasswordHasher.NewSalt();
        await _repo.CreateAsync(new User
        {
            Username = username.Trim(), FullName = fullName.Trim(), Role = role,
            PasswordSalt = salt, PasswordHash = PasswordHasher.Hash(password, salt)
        });
    }

    public Task SetActiveAsync(int id, bool active) { _s.Require(Permission.ManageUsers); return _repo.SetActiveAsync(id, active); }
}

public class AuditService
{
    private readonly IAuditRepository _repo; private readonly Session _s;
    public AuditService(IAuditRepository repo, Session s) { _repo = repo; _s = s; }
    public Task<DataTable> GetRecentAsync(int limit = 500) { _s.Require(Permission.ViewAudit); return _repo.GetRecentAsync(limit); }
}

public class ProductService
{
    private readonly IProductRepository _repo; private readonly Session _s;
    public ProductService(IProductRepository repo, Session s) { _repo = repo; _s = s; }

    /// <summary>Hasil: nama field -> pesan error (dipakai ErrorProvider).</summary>
    public static Dictionary<string, string> Validate(Product p)
    {
        var e = new Dictionary<string, string>();
        if (string.IsNullOrWhiteSpace(p.Barcode)) e["Barcode"] = "Barcode wajib diisi.";
        else if (p.Barcode.Length > 30) e["Barcode"] = "Barcode maksimal 30 karakter.";
        if (string.IsNullOrWhiteSpace(p.Name)) e["Name"] = "Nama produk wajib diisi.";
        if (p.CategoryId <= 0) e["Category"] = "Pilih kategori.";
        if (p.Price < 0) e["Price"] = "Harga tidak boleh negatif.";
        if (p.Cost < 0) e["Cost"] = "Harga beli tidak boleh negatif.";
        if (p.Stock < 0) e["Stock"] = "Stok tidak boleh negatif.";
        if (p.MinStock < 0) e["MinStock"] = "Stok minimum tidak boleh negatif.";
        return e;
    }

    public Task<PagedResult<Product>> SearchAsync(string keyword, int? categoryId, int page, int pageSize)
    {
        _s.Require(Permission.ViewProducts);
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        return _repo.SearchAsync(keyword, categoryId, page, pageSize);
    }

    public Task<List<Category>> GetCategoriesAsync() { _s.Require(Permission.ViewProducts); return _repo.GetCategoriesAsync(); }

    public async Task<Product> FindByBarcodeAsync(string barcode)
    {
        _s.Require(Permission.ViewProducts);
        if (string.IsNullOrWhiteSpace(barcode)) throw new BusinessException("Barcode kosong.");
        var p = await _repo.GetByBarcodeAsync(barcode.Trim());
        if (p == null) throw new BusinessException("Produk dengan barcode tersebut tidak ditemukan.");
        return p;
    }

    public async Task SaveAsync(Product p)
    {
        _s.Require(Permission.ManageProducts);
        var errors = Validate(p);
        if (errors.Count > 0) throw new BusinessException(string.Join(Environment.NewLine, errors.Values));
        if (p.Id == 0) await _repo.InsertAsync(p); else await _repo.UpdateAsync(p);
    }

    public Task DeleteAsync(int id) { _s.Require(Permission.ManageProducts); return _repo.DeactivateAsync(id); }
}

public class SupplierService
{
    private readonly ISupplierRepository _repo; private readonly Session _s;
    public SupplierService(ISupplierRepository repo, Session s) { _repo = repo; _s = s; }

    public Task<List<Supplier>> GetAllAsync() { _s.Require(Permission.ManagePurchase); return _repo.GetAllAsync(); }

    public Task SaveAsync(Supplier sp)
    {
        _s.Require(Permission.ManageSuppliers);
        if (string.IsNullOrWhiteSpace(sp.Name)) throw new BusinessException("Nama supplier wajib diisi.");
        return sp.Id == 0 ? _repo.InsertAsync(sp) : _repo.UpdateAsync(sp);
    }
}

public static class SaleCalculator
{
    public const decimal TaxRate = 0.11m;

    public static decimal Subtotal(IEnumerable<CartItem> items) => items.Sum(i => i.LineTotal);
    public static decimal Tax(decimal subtotal) => Math.Round(subtotal * TaxRate, 2, MidpointRounding.AwayFromZero);
    // sama dengan fn_calc_total di database: total + pajak 11% - diskon
    public static decimal Total(decimal subtotal, decimal discount) =>
        Math.Round(subtotal + subtotal * TaxRate - discount, 2, MidpointRounding.AwayFromZero);
}

public class SaleService
{
    private readonly ISaleRepository _repo; private readonly IProductRepository _products; private readonly Session _s;
    public SaleService(ISaleRepository repo, IProductRepository products, Session s)
    { _repo = repo; _products = products; _s = s; }

    public async Task<Product> FindByBarcodeAsync(string barcode)
    {
        _s.Require(Permission.Sell);
        if (string.IsNullOrWhiteSpace(barcode)) throw new BusinessException("Barcode kosong.");
        var p = await _products.GetByBarcodeAsync(barcode.Trim());
        if (p == null) throw new BusinessException("Produk dengan barcode tersebut tidak ditemukan.");
        return p;
    }

    public async Task<SaleReceipt> CheckoutAsync(IList<CartItem> cart, decimal trxDiscount, decimal paid, int? customerId = null)
    {
        _s.Require(Permission.Sell);
        if (cart == null || cart.Count == 0) throw new BusinessException("Keranjang masih kosong.");
        foreach (var i in cart)
        {
            if (i.Qty <= 0) throw new BusinessException("Qty " + i.Name + " harus lebih dari 0.");
            if (i.Discount < 0 || i.Discount > i.Price * i.Qty)
                throw new BusinessException("Diskon item " + i.Name + " tidak valid.");
        }
        if (trxDiscount < 0) throw new BusinessException("Diskon transaksi tidak boleh negatif.");

        decimal total = SaleCalculator.Total(SaleCalculator.Subtotal(cart), trxDiscount);
        if (total < 0) throw new BusinessException("Diskon melebihi total belanja.");
        if (paid < total) throw new BusinessException("Uang pembayaran kurang.");

        return await _repo.CheckoutAsync(_s.CurrentUser.Id, customerId, cart, trxDiscount, paid);
    }
}

public class ReturnService
{
    private readonly ISaleRepository _repo; private readonly Session _s;
    public ReturnService(ISaleRepository repo, Session s) { _repo = repo; _s = s; }

    public async Task<SaleReceipt> FindInvoiceAsync(string invoice)
    {
        _s.Require(Permission.Return);
        if (string.IsNullOrWhiteSpace(invoice)) throw new BusinessException("Nomor invoice wajib diisi.");
        return await _repo.GetReceiptByInvoiceAsync(invoice.Trim());
    }

    public Task<int> ReturnAsync(int saleId, IList<ReturnItemInput> items)
    {
        _s.Require(Permission.Return);
        var valid = items?.Where(i => i.Qty > 0).ToList();
        if (valid == null || valid.Count == 0) throw new BusinessException("Pilih minimal satu item dengan qty retur lebih dari 0.");
        return _repo.ReturnAsync(saleId, _s.CurrentUser.Id, valid);
    }
}

public class PurchaseService
{
    private readonly IPurchaseRepository _repo; private readonly Session _s;
    public PurchaseService(IPurchaseRepository repo, Session s) { _repo = repo; _s = s; }

    public Task<string> CreateAsync(int supplierId, IList<PurchaseItemInput> items)
    {
        _s.Require(Permission.ManagePurchase);
        if (supplierId <= 0) throw new BusinessException("Pilih supplier.");
        if (items == null || items.Count == 0) throw new BusinessException("Item PO masih kosong.");
        if (items.Any(i => i.Qty <= 0 || i.Cost < 0)) throw new BusinessException("Qty harus > 0 dan harga beli tidak boleh negatif.");
        return _repo.CreateAsync(supplierId, _s.CurrentUser.Id, items);
    }

    public Task<DataTable> GetAllAsync() { _s.Require(Permission.ManagePurchase); return _repo.GetOpenAsync(); }
    public Task ReceiveAsync(int purchaseId) { _s.Require(Permission.ManagePurchase); return _repo.ReceiveAsync(purchaseId, _s.CurrentUser.Id); }
}

public class StockService
{
    private readonly IProductRepository _repo; private readonly Session _s;
    public StockService(IProductRepository repo, Session s) { _repo = repo; _s = s; }
    public Task<DataTable> GetLowStockAsync() { _s.Require(Permission.ViewStock); return _repo.GetLowStockAsync(); }
    public Task<DataTable> GetStockCardAsync(int productId) { _s.Require(Permission.ViewStock); return _repo.GetStockCardAsync(productId); }
}

public class ReportService
{
    private readonly IReportRepository _repo; private readonly Session _s;
    public ReportService(IReportRepository repo, Session s) { _repo = repo; _s = s; }

    private void CheckRange(DateTime from, DateTime to)
    {
        _s.Require(Permission.ViewReports);
        if (to.Date < from.Date) throw new BusinessException("Tanggal akhir tidak boleh sebelum tanggal awal.");
    }

    public Task<DataTable> GetDailyAsync(DateTime from, DateTime to) { CheckRange(from, to); return _repo.GetDailyAsync(from, to); }
    public Task<DataTable> GetMonthlyAsync(DateTime from, DateTime to) { CheckRange(from, to); return _repo.GetMonthlyAsync(from, to); }
    public Task<DataTable> GetLast30DaysAsync() { _s.Require(Permission.ViewReports); return _repo.GetLast30DaysAsync(); }
    public Task<DataTable> ExplainAsync(DateTime from, DateTime to) { CheckRange(from, to); return _repo.ExplainDailyAsync(from, to); }

    public static string ToCsv(DataTable dt)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(string.Join(",", dt.Columns.Cast<DataColumn>().Select(c => Esc(c.ColumnName))));
        foreach (DataRow r in dt.Rows)
            sb.AppendLine(string.Join(",", r.ItemArray.Select(v => Esc(Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)))));
        return sb.ToString();
    }

    private static string Esc(string s)
    {
        s ??= "";
        return s.Contains(',') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    public void ExportCsv(DataTable dt, string path) { _s.Require(Permission.ViewReports); File.WriteAllText(path, ToCsv(dt), new System.Text.UTF8Encoding(true)); }
}

/// <summary>Backup/restore memakai mysqldump/mysql. Khusus Admin. Password lewat env MYSQL_PWD (tidak tampil di argumen proses).</summary>
public class BackupService
{
    private readonly Session _s;
    private readonly string _host, _user, _password, _database, _binDir; private readonly int _port;

    public BackupService(Session s, string host, int port, string user, string password, string database, string binDir)
    { _s = s; _host = host; _port = port; _user = user; _password = password; _database = database; _binDir = binDir; }

    public async Task BackupAsync(string outputFile)
    {
        _s.Require(Permission.Backup);
        var psi = NewPsi("mysqldump", "--host=" + _host, "--port=" + _port, "--user=" + _user,
                         "--routines", "--triggers", "--single-transaction", "--result-file=" + outputFile, _database);
        await RunAsync(psi, null);
    }

    public async Task RestoreAsync(string inputFile)
    {
        _s.Require(Permission.Backup);
        if (!File.Exists(inputFile)) throw new BusinessException("File backup tidak ditemukan.");
        var psi = NewPsi("mysql", "--host=" + _host, "--port=" + _port, "--user=" + _user, _database);
        psi.RedirectStandardInput = true;
        await RunAsync(psi, inputFile);
    }

    private ProcessStartInfo NewPsi(string exe, params string[] args)
    {
        string path = string.IsNullOrWhiteSpace(_binDir) ? exe : Path.Combine(_binDir, exe);
        var psi = new ProcessStartInfo(path)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        psi.Environment["MYSQL_PWD"] = _password;
        return psi;
    }

    private static async Task RunAsync(ProcessStartInfo psi, string stdinFile)
    {
        try
        {
            using var p = Process.Start(psi);
            if (stdinFile != null)
            {
                await p.StandardInput.WriteAsync(await File.ReadAllTextAsync(stdinFile));
                p.StandardInput.Close();
            }
            string err = await p.StandardError.ReadToEndAsync();
            await p.WaitForExitAsync();
            if (p.ExitCode != 0)
            {
                AppLogger.Log("ERROR", "Backup/restore gagal: " + err);
                throw new BusinessException("Proses backup/restore gagal. Periksa path MySQL di App.config.");
            }
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            AppLogger.Log("ERROR", "mysqldump/mysql tidak ditemukan", ex);
            throw new BusinessException("mysqldump/mysql tidak ditemukan. Isi MySqlBinPath di App.config.");
        }
    }
}
