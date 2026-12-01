using System.Data;
using PosInventori.Core.Bll;
using PosInventori.Core.Dal;
using PosInventori.Core.Models;
using Xunit;

namespace PosInventori.Tests;

// ---------- fake / stub (tanpa database) ----------
class FakeClock : IClock { public DateTime Now { get; set; } = new DateTime(2026, 11, 27, 10, 0, 0); }

class FakeUserRepo : IUserRepository
{
    public User User;
    public int LastFailed; public DateTime? LastLocked;
    public Task<User> GetByUsernameAsync(string username) => Task.FromResult(User != null && User.Username == username ? User : null);
    public Task UpdateLoginStateAsync(int id, int failed, DateTime? locked)
    { LastFailed = failed; LastLocked = locked; User.FailedAttempts = failed; User.LockedUntil = locked; return Task.CompletedTask; }
    public Task<DataTable> GetAllAsync() => Task.FromResult(new DataTable());
    public Task CreateAsync(User user) => Task.CompletedTask;
    public Task SetActiveAsync(int userId, bool active) => Task.CompletedTask;
}

class FakeAuditRepo : IAuditRepository
{
    public List<string> Actions = new();
    public Task AddAsync(int? userId, string username, string action, string detail) { Actions.Add(action); return Task.CompletedTask; }
    public Task<DataTable> GetRecentAsync(int limit) => Task.FromResult(new DataTable());
}

class FakeSaleRepo : ISaleRepository
{
    public bool CheckoutCalled; public bool ReturnCalled;
    public Task<SaleReceipt> CheckoutAsync(int userId, int? customerId, IList<CartItem> items, decimal d, decimal paid)
    { CheckoutCalled = true; return Task.FromResult(new SaleReceipt { Invoice = "INV-TEST" }); }
    public Task<SaleReceipt> GetReceiptByInvoiceAsync(string invoice) => Task.FromResult(new SaleReceipt());
    public Task<int> ReturnAsync(int saleId, int userId, IList<ReturnItemInput> items) { ReturnCalled = true; return Task.FromResult(1); }
}

class FakeProductRepo : IProductRepository
{
    public bool Inserted;
    public Task<PagedResult<Product>> SearchAsync(string k, int? c, int page, int size) => Task.FromResult(new PagedResult<Product> { Page = page, PageSize = size });
    public Task<Product> GetByBarcodeAsync(string barcode) => Task.FromResult<Product>(null);
    public Task InsertAsync(Product p) { Inserted = true; return Task.CompletedTask; }
    public Task UpdateAsync(Product p) => Task.CompletedTask;
    public Task DeactivateAsync(int id) => Task.CompletedTask;
    public Task<List<Category>> GetCategoriesAsync() => Task.FromResult(new List<Category>());
    public Task<DataTable> GetLowStockAsync() => Task.FromResult(new DataTable());
    public Task<DataTable> GetStockCardAsync(int productId) => Task.FromResult(new DataTable());
}

public class BllTests
{
    private static Session SessionOf(string role) => new Session { CurrentUser = new User { Id = 1, Username = "u", Role = role } };

    private static (AuthService svc, FakeUserRepo users, FakeAuditRepo audit, FakeClock clock) NewAuth(string password = "Rahasia#1")
    {
        string salt = PasswordHasher.NewSalt();
        var users = new FakeUserRepo { User = new User { Id = 1, Username = "kasir1", PasswordSalt = salt, PasswordHash = PasswordHasher.Hash(password, salt), Role = RoleNames.Kasir, IsActive = true } };
        var audit = new FakeAuditRepo(); var clock = new FakeClock();
        return (new AuthService(users, audit, clock), users, audit, clock);
    }

    // 1
    [Fact]
    public void PasswordHasher_SaltBerbeda_HashBerbeda()
    {
        string h1 = PasswordHasher.Hash("abc12345", PasswordHasher.NewSalt());
        string h2 = PasswordHasher.Hash("abc12345", PasswordHasher.NewSalt());
        Assert.NotEqual(h1, h2);
    }

    // 2
    [Fact]
    public void PasswordHasher_Verify_BenarDanSalah()
    {
        string salt = PasswordHasher.NewSalt();
        string hash = PasswordHasher.Hash("Benar#123", salt);
        Assert.True(PasswordHasher.Verify("Benar#123", salt, hash));
        Assert.False(PasswordHasher.Verify("Salah#123", salt, hash));
    }

    // 3
    [Fact]
    public void SaleCalculator_Total_SubtotalPlusPajak11PersenKurangDiskon()
    {
        // 100.000 + 11.000 - 5.000 = 106.000
        Assert.Equal(106000m, SaleCalculator.Total(100000m, 5000m));
        Assert.Equal(11000m, SaleCalculator.Tax(100000m));
    }

    // 4
    [Fact]
    public async Task Login_TigaKaliGagal_AkunTerkunciLimaMenit()
    {
        var (svc, users, audit, clock) = NewAuth();
        await svc.LoginAsync("kasir1", "salah1");
        await svc.LoginAsync("kasir1", "salah2");
        var r = await svc.LoginAsync("kasir1", "salah3");
        Assert.False(r.Success);
        Assert.Equal(clock.Now.AddMinutes(5), users.LastLocked);
        Assert.Contains("ACCOUNT_LOCKED", audit.Actions);      // tercatat di audit_logs
    }

    // 5
    [Fact]
    public async Task Login_SaatTerkunci_PasswordBenarTetapDitolak()
    {
        var (svc, users, audit, clock) = NewAuth();
        users.User.LockedUntil = clock.Now.AddMinutes(3);
        var r = await svc.LoginAsync("kasir1", "Rahasia#1");
        Assert.False(r.Success);
    }

    // 6
    [Fact]
    public async Task Login_Berhasil_ResetPercobaanGagal()
    {
        var (svc, users, audit, clock) = NewAuth();
        await svc.LoginAsync("kasir1", "salah");
        var r = await svc.LoginAsync("kasir1", "Rahasia#1");
        Assert.True(r.Success);
        Assert.Equal(0, users.LastFailed);
        Assert.Contains("LOGIN_SUCCESS", audit.Actions);
    }

    // 7
    [Fact]
    public void Permission_KasirTidakBolehManageUsers_AdminBoleh()
    {
        Assert.False(SessionOf(RoleNames.Kasir).Can(Permission.ManageUsers));
        Assert.True(SessionOf(RoleNames.Admin).Can(Permission.ManageUsers));
        Assert.Throws<UnauthorizedAccessException>(() => SessionOf(RoleNames.Kasir).Require(Permission.ViewAudit));
    }

    // 8
    [Fact]
    public async Task Kasir_MembukaFiturAdmin_DiblokirDiBll()
    {
        var svc = new UserService(new FakeUserRepo(), SessionOf(RoleNames.Kasir));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GetAllAsync());
    }

    // 9
    [Fact]
    public async Task Checkout_KeranjangKosong_Ditolak()
    {
        var repo = new FakeSaleRepo();
        var svc = new SaleService(repo, new FakeProductRepo(), SessionOf(RoleNames.Kasir));
        await Assert.ThrowsAsync<BusinessException>(() => svc.CheckoutAsync(new List<CartItem>(), 0, 0));
        Assert.False(repo.CheckoutCalled);
    }

    // 10
    [Fact]
    public async Task Checkout_UangKurang_DitolakDanTidakMemanggilDatabase()
    {
        var repo = new FakeSaleRepo();
        var svc = new SaleService(repo, new FakeProductRepo(), SessionOf(RoleNames.Kasir));
        var cart = new List<CartItem> { new CartItem { ProductId = 1, Name = "A", Price = 10000, Qty = 1 } };   // total 11.100
        await Assert.ThrowsAsync<BusinessException>(() => svc.CheckoutAsync(cart, 0, 10000));
        Assert.False(repo.CheckoutCalled);
    }

    // 11
    [Fact]
    public async Task Checkout_Valid_MemanggilRepository()
    {
        var repo = new FakeSaleRepo();
        var svc = new SaleService(repo, new FakeProductRepo(), SessionOf(RoleNames.Kasir));
        var cart = new List<CartItem> { new CartItem { ProductId = 1, Name = "A", Price = 10000, Qty = 1 } };
        var r = await svc.CheckoutAsync(cart, 0, 20000);
        Assert.True(repo.CheckoutCalled);
        Assert.Equal("INV-TEST", r.Invoice);
    }

    // 12
    [Fact]
    public async Task Gudang_TidakBolehMelakukanPenjualan()
    {
        var svc = new SaleService(new FakeSaleRepo(), new FakeProductRepo(), SessionOf(RoleNames.Gudang));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.CheckoutAsync(new List<CartItem>(), 0, 0));
    }

    // 13
    [Fact]
    public void ProductValidate_HargaNegatifDanBarcodeKosong_MenghasilkanError()
    {
        var errors = ProductService.Validate(new Product { Barcode = "", Name = "X", CategoryId = 1, Price = -1 });
        Assert.True(errors.ContainsKey("Barcode"));
        Assert.True(errors.ContainsKey("Price"));
    }

    // 14
    [Fact]
    public async Task ProductSave_DataTidakValid_TidakDisimpan()
    {
        var repo = new FakeProductRepo();
        var svc = new ProductService(repo, SessionOf(RoleNames.Gudang));
        await Assert.ThrowsAsync<BusinessException>(() => svc.SaveAsync(new Product { Name = "", Barcode = "1" }));
        Assert.False(repo.Inserted);
    }

    // 15
    [Fact]
    public async Task Retur_QtyNol_Ditolak()
    {
        var repo = new FakeSaleRepo();
        var svc = new ReturnService(repo, SessionOf(RoleNames.Kasir));
        await Assert.ThrowsAsync<BusinessException>(() => svc.ReturnAsync(1, new List<ReturnItemInput> { new ReturnItemInput { SaleItemId = 1, Qty = 0 } }));
        Assert.False(repo.ReturnCalled);
    }
}
