using PosInventori.Core.Bll;

namespace PosInventori.App;

class MainForm : BaseForm
{
    private readonly MenuStrip menu = new MenuStrip();
    private readonly StatusStrip status = new StatusStrip();

    public MainForm()
    {
        Text = "Sistem POS & Inventori";
        WindowState = FormWindowState.Maximized;
        Controls.Clear();                       // MDI container memakai layout bawaan, bukan Body
        IsMdiContainer = true;
        var s = AppServices.Session;

        var master = Item("Master", null);
        Sub(master, "Produk", Permission.ManageProducts, () => Open<ProductForm>());
        Sub(master, "Supplier", Permission.ManageSuppliers, () => Open<SupplierForm>());

        var trx = Item("Transaksi", null);
        Sub(trx, "Penjualan (Kasir)", Permission.Sell, () => Open<SalesForm>());
        Sub(trx, "Retur Penjualan", Permission.Return, () => Open<ReturnForm>());
        Sub(trx, "Pembelian", Permission.ManagePurchase, () => Open<PurchaseForm>());

        var stok = Item("Stok", Permission.ViewStock);
        stok.Click += (a, b) => Open<StockForm>();

        var lap = Item("Laporan", Permission.ViewReports);
        lap.Click += (a, b) => Open<ReportForm>();

        var adm = Item("Admin", null);
        Sub(adm, "Manajemen User", Permission.ManageUsers, () => Open<UserForm>());
        Sub(adm, "Audit Log", Permission.ViewAudit, () => Open<AuditForm>());
        Sub(adm, "Backup Database", Permission.Backup, async () => await DoBackup());
        Sub(adm, "Restore Database", Permission.Backup, async () => await DoRestore());

        var keluar = new ToolStripMenuItem("Keluar");
        keluar.Click += (a, b) => { if (Confirm("Keluar dari aplikasi?")) Application.Exit(); };

        menu.Items.AddRange(new ToolStripItem[] { master, trx, stok, lap, adm, keluar });

        status.Items.Add(new ToolStripStatusLabel("Login: " + s.CurrentUser.FullName + " (" + s.CurrentUser.Role + ")"));
        MainMenuStrip = menu;
        Controls.Add(status);
        Controls.Add(menu);
    }

    private ToolStripMenuItem Item(string text, Permission? p)
    {
        var m = new ToolStripMenuItem(text);
        m.Visible = p.HasValue ? AppServices.Session.Can(p.Value) : false; // induk: tersembunyi dulu
        return m;
    }

    private void Sub(ToolStripMenuItem parent, string text, Permission p, Action onClick)
    {
        bool can = AppServices.Session.Can(p);
        var m = new ToolStripMenuItem(text) { Visible = can };
        m.Click += (a, b) => onClick();
        parent.DropDownItems.Add(m);
        if (can) parent.Visible = true;
    }

    private void Open<T>() where T : Form, new()
    {
        foreach (var f in MdiChildren) if (f is T) { f.Activate(); return; }
        var form = new T { MdiParent = this };
        form.Show();
    }

    private async Task DoBackup()
    {
        using var dlg = new SaveFileDialog { Filter = "SQL (*.sql)|*.sql", FileName = "backup_db_pos_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".sql" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        await RunAsync(async () => { await AppServices.Backup.BackupAsync(dlg.FileName); Info("Backup berhasil disimpan."); });
    }

    private async Task DoRestore()
    {
        using var dlg = new OpenFileDialog { Filter = "SQL (*.sql)|*.sql" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        if (!Confirm("Restore akan menimpa data saat ini. Lanjutkan?")) return;
        await RunAsync(async () => { await AppServices.Backup.RestoreAsync(dlg.FileName); Info("Restore berhasil."); });
    }
}
