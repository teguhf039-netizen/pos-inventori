using PosInventori.Core.Bll;
using PosInventori.Core.Models;

namespace PosInventori.App;

class ProductForm : BaseForm
{
    private const int PageSize = 20;
    private readonly TextBox txtSearch = new TextBox { Width = 240 };
    private readonly ComboBox cmbFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
    private readonly DataGridView grid = Ui.Grid();
    private readonly Button btnPrev = Ui.Button("< Sebelumnya"), btnNext = Ui.Button("Berikutnya >");
    private readonly Label lblPage = new Label { AutoSize = true, Margin = new Padding(8, 9, 8, 3) };
    private readonly System.Windows.Forms.Timer debounce = new System.Windows.Forms.Timer { Interval = 300 };

    private readonly TextBox txtBarcode = new TextBox { MaxLength = 30 }, txtName = new TextBox { MaxLength = 120 };
    private readonly ComboBox cmbCategory = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox cmbSupplier = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown numPrice = Ui.Num(1000000000, 0), numCost = Ui.Num(1000000000, 0), numStock = Ui.Num(1000000, 0), numMin = Ui.Num(1000000, 0);
    private readonly PictureBox pic = new PictureBox { Height = 110, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };
    private readonly Button btnImage = Ui.Button("Pilih Gambar", Color.Gray), btnNew = Ui.Button("Baru"), btnSave = Ui.Button("Simpan", Ui.Success), btnDelete = Ui.Button("Hapus", Ui.Danger);

    private int page = 1, totalPages = 1, searchVersion;
    private Product current = new Product();
    private string imagePath;

    public ProductForm()
    {
        Text = "Master Produk";
        ClientSize = new Size(1100, 620);

        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));

        // kiri: pencarian + grid + paging
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        bar.Controls.AddRange(new Control[] { Ui.Label("Cari (F2):"), txtSearch, Ui.Label("Kategori:"), cmbFilter });
        var pager = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        pager.Controls.AddRange(new Control[] { btnPrev, lblPage, btnNext });
        left.Controls.Add(bar, 0, 0); left.Controls.Add(grid, 0, 1); left.Controls.Add(pager, 0, 2);

        grid.AutoGenerateColumns = false;
        grid.Columns.AddRange(Ui.Col("Barcode", "Barcode"), Ui.Col("Name", "Nama"), Ui.Col("CategoryName", "Kategori"),
            Ui.Col("Price", "Harga", true, "N0"), Ui.Col("Stock", "Stok"));

        // kanan: form edit
        var t = FormTable(8);
        AddRow(t, "Barcode", txtBarcode); AddRow(t, "Nama", txtName); AddRow(t, "Kategori", cmbCategory);
        AddRow(t, "Supplier", cmbSupplier); AddRow(t, "Harga jual", numPrice); AddRow(t, "Harga beli", numCost);
        AddRow(t, "Stok", numStock); AddRow(t, "Stok minimum", numMin);
        AddRow(t, "Gambar", pic);
        var btns = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        btns.Controls.AddRange(new Control[] { btnImage, btnNew, btnSave, btnDelete });
        var right = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(8, 0, 0, 0) };
        right.Controls.Add(btns); right.Controls.Add(t);

        split.Controls.Add(left, 0, 0); split.Controls.Add(right, 1, 0);
        Body.Controls.Add(split);

        txtSearch.TabIndex = 0; cmbFilter.TabIndex = 1; grid.TabIndex = 2;
        txtBarcode.TabIndex = 3; txtName.TabIndex = 4; cmbCategory.TabIndex = 5; cmbSupplier.TabIndex = 6;
        numPrice.TabIndex = 7; numCost.TabIndex = 8; numStock.TabIndex = 9; numMin.TabIndex = 10; btnSave.TabIndex = 11;

        debounce.Tick += async (s, e) => { debounce.Stop(); page = 1; await LoadAsync(); };
        txtSearch.TextChanged += (s, e) => { debounce.Stop(); debounce.Start(); };      // debounce 300 ms
        cmbFilter.SelectionChangeCommitted += async (s, e) => { page = 1; await LoadAsync(); };
        btnPrev.Click += async (s, e) => { if (page > 1) { page--; await LoadAsync(); } };
        btnNext.Click += async (s, e) => { if (page < totalPages) { page++; await LoadAsync(); } };
        grid.SelectionChanged += (s, e) => { if (grid.CurrentRow?.DataBoundItem is Product p) Fill(p); };
        btnNew.Click += (s, e) => Fill(new Product());
        btnSave.Click += async (s, e) => await SaveAsync();
        btnDelete.Click += async (s, e) => await DeleteAsync();
        btnImage.Click += (s, e) => PickImage();
        KeyDown += (s, e) => { if (e.KeyCode == Keys.F2) { txtSearch.Focus(); e.Handled = true; } };
        Load += async (s, e) => await InitAsync();
    }

    private async Task InitAsync()
    {
        await RunAsync(async () =>
        {
            var cats = await AppServices.Products.GetCategoriesAsync();
            var filter = new List<Category> { new Category { Id = 0, Name = "(Semua)" } };
            filter.AddRange(cats);
            cmbFilter.DataSource = filter;
            cmbCategory.DisplayMember = "Name";
            cmbCategory.ValueMember = "Id";
            cmbCategory.DataSource = cats.ToList();
            var sups = await AppServices.Suppliers.GetAllAsync();
            var supList = new List<Supplier> { new Supplier { Id = 0, Name = "(Tanpa supplier)" } };
            supList.AddRange(sups);
            cmbSupplier.DisplayMember = "Name";
            cmbSupplier.ValueMember = "Id";
            cmbSupplier.DataSource = supList;
        });
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        int ver = ++searchVersion;       // abaikan hasil pencarian lama bila ada yang lebih baru
        await RunAsync(async () =>
        {
            int? cat = cmbFilter.SelectedItem is Category c && c.Id > 0 ? c.Id : null;
            var res = await AppServices.Products.SearchAsync(txtSearch.Text, cat, page, PageSize);
            if (ver != searchVersion) return;
            totalPages = Math.Max(1, res.TotalPages);
            lblPage.Text = $"Halaman {page} / {totalPages}  ({res.Total} produk)";
            grid.DataSource = res.Items;
            btnPrev.Enabled = page > 1; btnNext.Enabled = page < totalPages;
        });
    }

    private void Fill(Product p)
    {
        current = p; Err.Clear();
        txtBarcode.Text = p.Barcode; txtName.Text = p.Name;
        if (p.Id > 0) cmbCategory.SelectedValue = p.CategoryId;
        cmbSupplier.SelectedValue = p.SupplierId ?? 0;
        numPrice.Value = p.Price; numCost.Value = p.Cost; numStock.Value = p.Stock; numMin.Value = p.MinStock;
        imagePath = p.ImagePath;
        ShowImage();
    }

    private void ShowImage()
    {
        pic.Image?.Dispose(); pic.Image = null;
        if (string.IsNullOrEmpty(imagePath)) return;
        try
        {
            string full = Path.Combine(AppContext.BaseDirectory, imagePath);
            if (File.Exists(full)) using (var fs = new FileStream(full, FileMode.Open, FileAccess.Read)) pic.Image = Image.FromStream(new MemoryStream(ReadAll(fs)));
        }
        catch (Exception ex) { AppLogger.Log("WARN", "Gagal memuat gambar", ex); }
    }

    private static byte[] ReadAll(Stream s) { using var ms = new MemoryStream(); s.CopyTo(ms); return ms.ToArray(); }

    private void PickImage()
    {
        using var dlg = new OpenFileDialog { Filter = "Gambar|*.png;*.jpg;*.jpeg;*.bmp" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        string dir = Path.Combine(AppContext.BaseDirectory, "Images");
        Directory.CreateDirectory(dir);
        string name = Guid.NewGuid().ToString("N") + Path.GetExtension(dlg.FileName);
        File.Copy(dlg.FileName, Path.Combine(dir, name), true);
        imagePath = Path.Combine("Images", name);
        ShowImage();
    }

    private Product ReadForm() => new Product
    {
        Id = current.Id, Barcode = txtBarcode.Text.Trim(), Name = txtName.Text.Trim(),
        CategoryId = cmbCategory.SelectedValue is int c ? c : 0,
        SupplierId = cmbSupplier.SelectedValue is int s && s > 0 ? s : null,
        Price = numPrice.Value, Cost = numCost.Value, Stock = (int)numStock.Value, MinStock = (int)numMin.Value,
        ImagePath = imagePath
    };

    private async Task SaveAsync()
    {
        Err.Clear();
        var p = ReadForm();
        var errors = ProductService.Validate(p);
        var map = new Dictionary<string, Control> { ["Barcode"] = txtBarcode, ["Name"] = txtName, ["Category"] = cmbCategory,
            ["Price"] = numPrice, ["Cost"] = numCost, ["Stock"] = numStock, ["MinStock"] = numMin };
        foreach (var kv in errors)
            if (map.TryGetValue(kv.Key, out var ctl))
            {
                Err.SetIconPadding(ctl, -22);
                Err.SetError(ctl, kv.Value);
            }
        if (errors.Count > 0) return;

        await RunAsync(async () =>
        {
            await AppServices.Products.SaveAsync(p);
            Info("Produk berhasil disimpan.");
            Fill(new Product());
            await LoadAsync();
        });
    }

    private async Task DeleteAsync()
    {
        if (current.Id == 0) { Info("Pilih produk yang akan dihapus."); return; }
        if (!Confirm("Apakah Anda yakin ingin menghapus produk ini?")) return;
        await RunAsync(async () => { await AppServices.Products.DeleteAsync(current.Id); Fill(new Product()); await LoadAsync(); });
    }
}
