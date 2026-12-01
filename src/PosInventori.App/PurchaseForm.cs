using System.ComponentModel;
using System.Data;
using PosInventori.Core.Models;

namespace PosInventori.App;

class PoLine
{
    public int ProductId { get; set; }
    public string Barcode { get; set; }
    public string Name { get; set; }
    public int Qty { get; set; } = 1;
    public decimal Cost { get; set; }
}

class PurchaseForm : BaseForm
{
    private readonly ComboBox cmbSupplier = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly TextBox txtBarcode = new TextBox { Width = 180 };
    private readonly Button btnAdd = Ui.Button("Tambah Item"), btnCreate = Ui.Button("Buat PO", Ui.Success), btnReceive = Ui.Button("Terima Barang", Ui.Primary), btnRemove = Ui.Button("Hapus Baris", Color.Gray);
    private readonly DataGridView gridItems = Ui.Grid(false), gridPo = Ui.Grid();
    private readonly BindingList<PoLine> lines = new BindingList<PoLine>();

    public PurchaseForm()
    {
        Text = "Pembelian (PO & Penerimaan Barang)";
        ClientSize = new Size(1000, 640);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        top.Controls.AddRange(new Control[] { Ui.Label("Supplier:"), cmbSupplier, Ui.Label("Barcode produk:"), txtBarcode, btnAdd, btnRemove, btnCreate });
        var mid = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        mid.Controls.AddRange(new Control[] { Ui.Label("Daftar PO:"), btnReceive });
        root.Controls.Add(top, 0, 0); root.Controls.Add(gridItems, 0, 1); root.Controls.Add(mid, 0, 2); root.Controls.Add(gridPo, 0, 3);
        Body.Controls.Add(root);

        gridItems.AutoGenerateColumns = false;
        gridItems.Columns.AddRange(Ui.Col("Barcode", "Barcode"), Ui.Col("Name", "Produk"), Ui.Col("Qty", "Qty", false), Ui.Col("Cost", "Harga beli", false, "N0"));
        gridItems.DataSource = lines;
        gridItems.DataError += (s, e) => { e.ThrowException = false; Info("Isi dengan angka yang valid."); };

        cmbSupplier.TabIndex = 0; txtBarcode.TabIndex = 1; btnAdd.TabIndex = 2; gridItems.TabIndex = 3; btnCreate.TabIndex = 4;
        AcceptButton = btnAdd;
        btnAdd.Click += async (s, e) => await AddItemAsync();
        btnRemove.Click += (s, e) => { if (gridItems.CurrentRow?.DataBoundItem is PoLine l) lines.Remove(l); };
        btnCreate.Click += async (s, e) => await CreateAsync();
        btnReceive.Click += async (s, e) => await ReceiveAsync();
        Load += async (s, e) => await InitAsync();
    }

    private async Task InitAsync()
    {
        await RunAsync(async () =>
        {
            cmbSupplier.DataSource = await AppServices.Suppliers.GetAllAsync();
            await LoadPoAsync();
        });
    }

    private async Task LoadPoAsync() => gridPo.DataSource = await AppServices.Purchases.GetAllAsync();

    private async Task AddItemAsync()
    {
        Err.Clear();
        if (string.IsNullOrWhiteSpace(txtBarcode.Text)) { Err.SetError(txtBarcode, "Isi barcode produk"); return; }
        await RunAsync(async () =>
        {
            var p = await AppServices.Products.FindByBarcodeAsync(txtBarcode.Text);
            var ex = lines.FirstOrDefault(l => l.ProductId == p.Id);
            if (ex != null) ex.Qty++;
            else lines.Add(new PoLine { ProductId = p.Id, Barcode = p.Barcode, Name = p.Name, Cost = p.Cost });
            gridItems.Refresh();
            txtBarcode.Clear(); txtBarcode.Focus();
        });
    }

    private async Task CreateAsync()
    {
        Err.Clear();
        if (!(cmbSupplier.SelectedItem is Supplier sup)) { Err.SetError(cmbSupplier, "Pilih supplier"); return; }
        if (lines.Count == 0) { Info("Tambahkan minimal satu item."); return; }
        await RunAsync(async () =>
        {
            string po = await AppServices.Purchases.CreateAsync(sup.Id,
                lines.Select(l => new PurchaseItemInput { ProductId = l.ProductId, Qty = l.Qty, Cost = l.Cost }).ToList());
            lines.Clear();
            Info("PO " + po + " berhasil dibuat.");
            await LoadPoAsync();
        });
    }

    private async Task ReceiveAsync()
    {
        if (!(gridPo.CurrentRow?.DataBoundItem is DataRowView row)) { Info("Pilih PO yang akan diterima."); return; }
        if (row["status"].ToString() == "RECEIVED") { Info("PO ini sudah diterima."); return; }
        if (!Confirm("Terima barang untuk PO " + row["po_no"] + "? Stok akan bertambah.")) return;
        await RunAsync(async () =>
        {
            await AppServices.Purchases.ReceiveAsync(Convert.ToInt32(row["id"]));
            Info("Barang diterima, stok bertambah otomatis.");
            await LoadPoAsync();
        });
    }
}
