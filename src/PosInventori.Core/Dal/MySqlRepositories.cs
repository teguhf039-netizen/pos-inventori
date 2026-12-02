using System.Data;
using System.Text.Json;
using MySql.Data.MySqlClient;
using PosInventori.Core.Models;

namespace PosInventori.Core.Dal;

// Semua query memakai parameter (@param). Tidak ada string concatenation pada SQL.

public class UserRepository : IUserRepository
{
    public async Task<User> GetByUsernameAsync(string username)
    {
        var dt = await Db.QueryTableAsync(
            @"SELECT u.id, u.username, u.password_hash, u.password_salt, u.full_name, r.name AS role,
                     u.failed_attempts, u.locked_until, u.is_active
              FROM users u JOIN roles r ON r.id = u.role_id
              WHERE u.username = @u", new MySqlParameter("@u", username));
        if (dt.Rows.Count == 0) return null;
        var r = dt.Rows[0];
        return new User
        {
            Id = Convert.ToInt32(r["id"]),
            Username = r["username"].ToString(),
            PasswordHash = r["password_hash"].ToString(),
            PasswordSalt = r["password_salt"].ToString(),
            FullName = r["full_name"].ToString(),
            Role = r["role"].ToString(),
            FailedAttempts = Convert.ToInt32(r["failed_attempts"]),
            LockedUntil = r["locked_until"] == DBNull.Value ? null : Convert.ToDateTime(r["locked_until"]),
            IsActive = Convert.ToInt32(r["is_active"]) == 1
        };
    }

    public Task UpdateLoginStateAsync(int userId, int failedAttempts, DateTime? lockedUntil) =>
        Db.ExecAsync("UPDATE users SET failed_attempts=@f, locked_until=@l WHERE id=@id",
            new MySqlParameter("@f", failedAttempts),
            new MySqlParameter("@l", (object)lockedUntil ?? DBNull.Value),
            new MySqlParameter("@id", userId));

    public Task<DataTable> GetAllAsync() =>
        Db.QueryTableAsync(@"SELECT u.id, u.username, u.full_name, r.name AS role, u.is_active, u.locked_until
                             FROM users u JOIN roles r ON r.id = u.role_id ORDER BY u.username");

    public Task CreateAsync(User u) =>
        Db.ExecAsync(@"INSERT INTO users(username, password_hash, password_salt, full_name, role_id)
                       VALUES (@u, @h, @s, @f, (SELECT id FROM roles WHERE name = @r))",
            new MySqlParameter("@u", u.Username), new MySqlParameter("@h", u.PasswordHash),
            new MySqlParameter("@s", u.PasswordSalt), new MySqlParameter("@f", u.FullName),
            new MySqlParameter("@r", u.Role));

    public Task SetActiveAsync(int userId, bool active) =>
        Db.ExecAsync("UPDATE users SET is_active=@a WHERE id=@id",
            new MySqlParameter("@a", active ? 1 : 0), new MySqlParameter("@id", userId));
}

public class AuditRepository : IAuditRepository
{
    public Task AddAsync(int? userId, string username, string action, string detail) =>
        Db.ExecAsync("INSERT INTO audit_logs(user_id, username, action, detail) VALUES (@uid, @un, @a, @d)",
            new MySqlParameter("@uid", (object)userId ?? DBNull.Value),
            new MySqlParameter("@un", (object)username ?? DBNull.Value),
            new MySqlParameter("@a", action),
            new MySqlParameter("@d", (object)detail ?? DBNull.Value));

    public Task<DataTable> GetRecentAsync(int limit) =>
        Db.QueryTableAsync("SELECT log_time, username, action, detail FROM audit_logs ORDER BY id DESC LIMIT @n",
            new MySqlParameter("@n", limit));
}

public class ProductRepository : IProductRepository
{
    private static Product Map(DataRow r) => new Product
    {
        Id = Convert.ToInt32(r["id"]), Barcode = r["barcode"].ToString(), Name = r["name"].ToString(),
        CategoryId = Convert.ToInt32(r["category_id"]), CategoryName = r["category_name"].ToString(),
        SupplierId = r["supplier_id"] == DBNull.Value ? null : Convert.ToInt32(r["supplier_id"]),
        Price = Convert.ToDecimal(r["price"]), Cost = Convert.ToDecimal(r["cost"]),
        Stock = Convert.ToInt32(r["stock"]), MinStock = Convert.ToInt32(r["min_stock"]),
        ImagePath = r["image_path"] == DBNull.Value ? null : r["image_path"].ToString(),
        Version = Convert.ToInt32(r["version"])
    };

    // Paging di sisi server (LIMIT/OFFSET) + pencarian + filter kategori
    public async Task<PagedResult<Product>> SearchAsync(string keyword, int? categoryId, int page, int pageSize)
    {
        keyword = (keyword ?? "").Trim();
        string like = "%" + keyword.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        MySqlParameter[] Ps() => new[]
        {
            new MySqlParameter("@kw", keyword), new MySqlParameter("@like", like),
            new MySqlParameter("@cat", (object)categoryId ?? DBNull.Value)
        };

        const string sqlCount = @"SELECT COUNT(*) FROM products p
            WHERE p.is_active = 1
              AND (@kw = '' OR p.name LIKE @like OR p.barcode LIKE @like)
              AND (@cat IS NULL OR p.category_id = @cat)";

        var total = Convert.ToInt32(await Db.ScalarAsync(sqlCount, Ps()));

        var ps = Ps().ToList();
        ps.Add(new MySqlParameter("@lim", pageSize));
        ps.Add(new MySqlParameter("@off", (page - 1) * pageSize));
        const string sqlPage = @"SELECT p.id, p.barcode, p.name, p.category_id, c.name AS category_name, p.supplier_id,
                   p.price, p.cost, p.stock, p.min_stock, p.image_path, p.version
            FROM products p JOIN categories c ON c.id = p.category_id
            WHERE p.is_active = 1
              AND (@kw = '' OR p.name LIKE @like OR p.barcode LIKE @like)
              AND (@cat IS NULL OR p.category_id = @cat)
            ORDER BY p.name LIMIT @lim OFFSET @off";

        var dt = await Db.QueryTableAsync(sqlPage, ps.ToArray());

        var result = new PagedResult<Product> { Total = total, Page = page, PageSize = pageSize };
        foreach (DataRow r in dt.Rows) result.Items.Add(Map(r));
        return result;
    }

    public async Task<Product> GetByBarcodeAsync(string barcode)
    {
        const string sql = @"SELECT p.id, p.barcode, p.name, p.category_id, c.name AS category_name, p.supplier_id,
                   p.price, p.cost, p.stock, p.min_stock, p.image_path, p.version
            FROM products p JOIN categories c ON c.id = p.category_id
            WHERE p.is_active = 1 AND p.barcode = @b";

        var dt = await Db.QueryTableAsync(sql, new MySqlParameter("@b", barcode));
        return dt.Rows.Count == 0 ? null : Map(dt.Rows[0]);
    }

    public Task InsertAsync(Product p) =>
        Db.ExecAsync(@"INSERT INTO products(barcode, name, category_id, supplier_id, price, cost, stock, min_stock, image_path)
                       VALUES (@b, @n, @c, @s, @pr, @co, @st, @ms, @img)", Params(p));

    public Task UpdateAsync(Product p)
    {
        var ps = Params(p).ToList();
        ps.Add(new MySqlParameter("@id", p.Id));
        return Db.ExecAsync(@"UPDATE products SET barcode=@b, name=@n, category_id=@c, supplier_id=@s, price=@pr,
                              cost=@co, stock=@st, min_stock=@ms, image_path=@img, version=version+1 WHERE id=@id",
                            ps.ToArray());
    }

    private static MySqlParameter[] Params(Product p) => new[]
    {
        new MySqlParameter("@b", p.Barcode), new MySqlParameter("@n", p.Name),
        new MySqlParameter("@c", p.CategoryId), new MySqlParameter("@s", (object)p.SupplierId ?? DBNull.Value),
        new MySqlParameter("@pr", p.Price), new MySqlParameter("@co", p.Cost),
        new MySqlParameter("@st", p.Stock), new MySqlParameter("@ms", p.MinStock),
        new MySqlParameter("@img", (object)p.ImagePath ?? DBNull.Value)
    };

    public Task DeactivateAsync(int id) =>
        Db.ExecAsync("UPDATE products SET is_active = 0 WHERE id = @id", new MySqlParameter("@id", id));

    public async Task<List<Category>> GetCategoriesAsync()
    {
        var dt = await Db.QueryTableAsync("SELECT id, name FROM categories ORDER BY name");
        return dt.Rows.Cast<DataRow>().Select(r => new Category
            { Id = Convert.ToInt32(r["id"]), Name = r["name"].ToString() }).ToList();
    }

    public Task<DataTable> GetLowStockAsync() =>
        Db.QueryTableAsync("SELECT barcode, name, category, stock, min_stock FROM v_low_stock ORDER BY stock");

    public Task<DataTable> GetStockCardAsync(int productId) =>
        Db.QueryTableAsync(@"SELECT move_date, move_type, qty_change, stock_after, ref_no
                             FROM stock_movements WHERE product_id = @p ORDER BY move_date, id",
            new MySqlParameter("@p", productId));
}

public class SupplierRepository : ISupplierRepository
{
    public async Task<List<Supplier>> GetAllAsync()
    {
        var dt = await Db.QueryTableAsync("SELECT id, name, phone, address FROM suppliers ORDER BY name");
        return dt.Rows.Cast<DataRow>().Select(r => new Supplier
        {
            Id = Convert.ToInt32(r["id"]), Name = r["name"].ToString(),
            Phone = r["phone"] == DBNull.Value ? "" : r["phone"].ToString(),
            Address = r["address"] == DBNull.Value ? "" : r["address"].ToString()
        }).ToList();
    }

    public Task InsertAsync(Supplier s) =>
        Db.ExecAsync("INSERT INTO suppliers(name, phone, address) VALUES (@n, @p, @a)",
            new MySqlParameter("@n", s.Name), new MySqlParameter("@p", s.Phone), new MySqlParameter("@a", s.Address));

    public Task UpdateAsync(Supplier s) =>
        Db.ExecAsync("UPDATE suppliers SET name=@n, phone=@p, address=@a WHERE id=@id",
            new MySqlParameter("@n", s.Name), new MySqlParameter("@p", s.Phone),
            new MySqlParameter("@a", s.Address), new MySqlParameter("@id", s.Id));
}

public class SaleRepository : ISaleRepository
{
    // Checkout seluruhnya dikerjakan sp_checkout (transaksi + ROLLBACK + EXIT HANDLER di database).
    // Jika koneksi putus di tengah proses, MySQL otomatis membatalkan transaksi yang belum COMMIT.
    public async Task<SaleReceipt> CheckoutAsync(int userId, int? customerId, IList<CartItem> items,
                                                 decimal trxDiscount, decimal paid)
    {
        var json = JsonSerializer.Serialize(items.Select(i => new
            { product_id = i.ProductId, qty = i.Qty, discount = i.Discount }));
        try
        {
            using var conn = Db.Create();
            await conn.OpenAsync();
            using (var cmd = new MySqlCommand(
                "CALL sp_checkout(@uid, @cid, @items, @disc, @paid, @sid, @inv)", conn))
            {
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@cid", (object)customerId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@items", json);
                cmd.Parameters.AddWithValue("@disc", trxDiscount);
                cmd.Parameters.AddWithValue("@paid", paid);
                await cmd.ExecuteNonQueryAsync();
            }
            string invoice;
            using (var cmd2 = new MySqlCommand("SELECT @inv", conn))
                invoice = Convert.ToString(await cmd2.ExecuteScalarAsync());
            return await GetReceiptByInvoiceAsync(invoice);
        }
        catch (MySqlException ex) { throw Db.Translate(ex); }
    }

    public async Task<SaleReceipt> GetReceiptByInvoiceAsync(string invoice)
    {
        var h = await Db.QueryTableAsync(
            @"SELECT s.id, s.invoice_no, s.sale_date, u.full_name, s.subtotal, s.discount, s.tax, s.total, s.paid, s.change_amount
              FROM sales s JOIN users u ON u.id = s.user_id WHERE s.invoice_no = @i",
            new MySqlParameter("@i", invoice));
        if (h.Rows.Count == 0) throw new BusinessException("Nomor invoice tidak ditemukan.");
        var r = h.Rows[0];
        var rc = new SaleReceipt
        {
            SaleId = Convert.ToInt32(r["id"]), Invoice = r["invoice_no"].ToString(),
            Date = Convert.ToDateTime(r["sale_date"]), Cashier = r["full_name"].ToString(),
            Subtotal = Convert.ToDecimal(r["subtotal"]), Discount = Convert.ToDecimal(r["discount"]),
            Tax = Convert.ToDecimal(r["tax"]), Total = Convert.ToDecimal(r["total"]),
            Paid = Convert.ToDecimal(r["paid"]), Change = Convert.ToDecimal(r["change_amount"])
        };
        var items = await Db.QueryTableAsync(
            @"SELECT si.id, p.name, si.qty, si.price, si.discount, si.returned_qty
              FROM sale_items si JOIN products p ON p.id = si.product_id
              WHERE si.sale_id = @s ORDER BY si.id", new MySqlParameter("@s", rc.SaleId));
        foreach (DataRow d in items.Rows)
            rc.Lines.Add(new ReceiptLine
            {
                SaleItemId = Convert.ToInt32(d["id"]), ProductName = d["name"].ToString(),
                Qty = Convert.ToInt32(d["qty"]), Price = Convert.ToDecimal(d["price"]),
                Discount = Convert.ToDecimal(d["discount"]), ReturnedQty = Convert.ToInt32(d["returned_qty"])
            });
        return rc;
    }

    public async Task<int> ReturnAsync(int saleId, int userId, IList<ReturnItemInput> items)
    {
        var json = JsonSerializer.Serialize(items.Select(i => new { sale_item_id = i.SaleItemId, qty = i.Qty }));
        try
        {
            using var conn = Db.Create();
            await conn.OpenAsync();
            using (var cmd = new MySqlCommand("CALL sp_return_sale(@sid, @uid, @items, @rid)", conn))
            {
                cmd.Parameters.AddWithValue("@sid", saleId);
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@items", json);
                await cmd.ExecuteNonQueryAsync();
            }
            using var cmd2 = new MySqlCommand("SELECT @rid", conn);
            return Convert.ToInt32(await cmd2.ExecuteScalarAsync());
        }
        catch (MySqlException ex) { throw Db.Translate(ex); }
    }
}

public class PurchaseRepository : IPurchaseRepository
{
    // Pembuatan PO: header + item dalam satu transaksi (C#), dengan ROLLBACK bila gagal.
    public async Task<string> CreateAsync(int supplierId, int userId, IList<PurchaseItemInput> items)
    {
        using var conn = Db.Create();
        try
        {
            await conn.OpenAsync();
            using var tx = await conn.BeginTransactionAsync();
            try
            {
                long id;
                using (var c1 = new MySqlCommand(
                    "INSERT INTO purchases(po_no, supplier_id, user_id) VALUES (@tmp, @s, @u)", conn, tx))
                {
                    c1.Parameters.AddWithValue("@tmp", "TMP" + Guid.NewGuid().ToString("N").Substring(0, 20));
                    c1.Parameters.AddWithValue("@s", supplierId);
                    c1.Parameters.AddWithValue("@u", userId);
                    await c1.ExecuteNonQueryAsync();
                    id = c1.LastInsertedId;
                }
                string poNo = "PO-" + DateTime.Now.ToString("yyMMdd") + "-" + id.ToString("D5");
                using (var c2 = new MySqlCommand("UPDATE purchases SET po_no=@n WHERE id=@id", conn, tx))
                {
                    c2.Parameters.AddWithValue("@n", poNo);
                    c2.Parameters.AddWithValue("@id", id);
                    await c2.ExecuteNonQueryAsync();
                }
                foreach (var it in items)
                {
                    using var c3 = new MySqlCommand(
                        "INSERT INTO purchase_items(purchase_id, product_id, qty, cost) VALUES (@p, @pr, @q, @c)", conn, tx);
                    c3.Parameters.AddWithValue("@p", id);
                    c3.Parameters.AddWithValue("@pr", it.ProductId);
                    c3.Parameters.AddWithValue("@q", it.Qty);
                    c3.Parameters.AddWithValue("@c", it.Cost);
                    await c3.ExecuteNonQueryAsync();
                }
                await tx.CommitAsync();
                return poNo;
            }
            catch { await tx.RollbackAsync(); throw; }
        }
        catch (MySqlException ex) { throw Db.Translate(ex); }
    }

    public Task<DataTable> GetOpenAsync() =>
        Db.QueryTableAsync(@"SELECT p.id, p.po_no, p.po_date, s.name AS supplier, p.status,
                                    (SELECT SUM(pi.qty * pi.cost) FROM purchase_items pi WHERE pi.purchase_id = p.id) AS total
                             FROM purchases p JOIN suppliers s ON s.id = p.supplier_id
                             ORDER BY p.id DESC LIMIT 200");

    public async Task ReceiveAsync(int purchaseId, int userId)
    {
        try
        {
            using var conn = Db.Create();
            await conn.OpenAsync();
            using var cmd = new MySqlCommand("CALL sp_receive_purchase(@p, @u)", conn);
            cmd.Parameters.AddWithValue("@p", purchaseId);
            cmd.Parameters.AddWithValue("@u", userId);
            await cmd.ExecuteNonQueryAsync();
        }
        catch (MySqlException ex) { throw Db.Translate(ex); }
    }
}

public class ReportRepository : IReportRepository
{
    private const string DailySql =
        @"SELECT sale_day, trx_count, total_sales FROM v_sales_daily
          WHERE sale_day BETWEEN @f AND @t ORDER BY sale_day";

    public Task<DataTable> GetDailyAsync(DateTime from, DateTime to) =>
        Db.QueryTableAsync(DailySql, new MySqlParameter("@f", from.Date), new MySqlParameter("@t", to.Date));

    public Task<DataTable> GetMonthlyAsync(DateTime from, DateTime to) =>
        Db.QueryTableAsync(
            @"SELECT DATE_FORMAT(sale_date, '%Y-%m') AS bulan, COUNT(*) AS trx_count, SUM(total) AS total_sales
              FROM sales WHERE sale_date >= @f AND sale_date < DATE_ADD(@t, INTERVAL 1 DAY)
              GROUP BY DATE_FORMAT(sale_date, '%Y-%m') ORDER BY bulan",
            new MySqlParameter("@f", from.Date), new MySqlParameter("@t", to.Date));

    public Task<DataTable> GetLast30DaysAsync() =>
        Db.QueryTableAsync(@"SELECT sale_day, total_sales FROM v_sales_daily
                             WHERE sale_day >= DATE_SUB(CURDATE(), INTERVAL 30 DAY) ORDER BY sale_day");

    // Bukti EXPLAIN untuk query laporan
    public Task<DataTable> ExplainDailyAsync(DateTime from, DateTime to) =>
        Db.QueryTableAsync(
            @"EXPLAIN SELECT DATE(sale_date) AS sale_day, COUNT(*), SUM(total) FROM sales
              WHERE sale_date >= @f AND sale_date < DATE_ADD(@t, INTERVAL 1 DAY) GROUP BY DATE(sale_date)",
            new MySqlParameter("@f", from.Date), new MySqlParameter("@t", to.Date));
}
