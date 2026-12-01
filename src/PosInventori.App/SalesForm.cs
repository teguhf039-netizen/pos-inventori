using System.ComponentModel;
using PosInventori.Core.Bll;
using PosInventori.Core.Models;

namespace PosInventori.App;

class SalesForm : BaseForm
{
    private readonly TextBox txtBarcode = new TextBox { Font = new Font("Segoe UI", 12f) };
    private readonly Button btnAdd = Ui.Button("Tambah");
    private readonly DataGridView grid = Ui.Grid(false);
    private readonly BindingList<CartItem> cart = new BindingList<CartItem>();
    private readonly Label lblSubtotal = new Label { AutoSize = true }, lblTax = new Label { AutoSize = true };
    private readonly Label lblTotal = new Label { AutoSize = true, Font = Ui.Big, ForeColor = Ui.Primary };
    private readonly Label lblChange = new Label { AutoSize = true, Font = new Font("Segoe UI", 12f, FontStyle.Bold) };
    private readonly NumericUpDown numDiscount = Ui.Num(1000000000, 0), numPaid = Ui.Num(1000000000, 0);
    private readonly Button btnPay = Ui.Button("Bayar (F9)", Ui.Success), btnCancel = Ui.Button("Batal (Esc)", Ui.Danger), btnRemove = Ui.Button("Hapus Baris", Color.Gray);

    public SalesForm()
    {
        Text = "Penjualan";
        ClientSize = new Size(1100, 640);

        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, AutoSize = true };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        txtBarcode.Dock = DockStyle.Fill;
        top.Controls.Add(Ui.Label("Barcode / Nama (F2):"), 0, 0);
        top.Controls.Add(txtBarcode, 1, 0);
        top.Controls.Add(btnAdd, 2, 0);
        top.Controls.Add(btnRemove, 3, 0);
        left.Controls.Add(top, 0, 0);
        left.Controls.Add(grid, 0, 1);

        grid.AutoGenerateColumns = false;
        grid.EditMode = DataGridViewEditMode.EditOnEnter;
        grid.Columns.AddRange(Ui.Col("Barcode", "Barcode"), Ui.Col("Name", "Produk"), Ui.Col("Price", "Harga", true, "N0"),
            Ui.Col("Qty", "Qty", false), Ui.Col("Discount", "Diskon item", false, "N0"), Ui.Col("LineTotal", "Subtotal", true, "N0"));
        grid.DataSource = cart;

        var right = FormTable(8);
        AddRow(right, "Subtotal", lblSubtotal);
        AddRow(right, "Pajak 11%", lblTax);
        AddRow(right, "Diskon transaksi", numDiscount);
        AddRow(right, "TOTAL", lblTotal);
        AddRow(right, "Bayar", numPaid);
        AddRow(right, "Kembalian", lblChange);
        var btns = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        btns.Controls.AddRange(new Control[] { btnPay, btnCancel });
        var rp = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0) };
        rp.Controls.Add(btns); rp.Controls.Add(right);

        split.Controls.Add(left, 0, 0); split.Controls.Add(rp, 1, 0);
        Body.Controls.Add(split);

        txtBarcode.TabIndex = 0; btnAdd.TabIndex = 1; grid.TabIndex = 2; numDiscount.TabIndex = 3; numPaid.TabIndex = 4; btnPay.TabIndex = 5;

        txtBarcode.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await AddByInputAsync(); } };
        btnAdd.Click += async (s, e) => await AddByInputAsync();
        btnRemove.Click += (s, e) => { if (grid.CurrentRow?.DataBoundItem is CartItem ci) { cart.Remove(ci); Recalc(); } };
        grid.CellEndEdit += (s, e) => Recalc();
        grid.CellValidating += ValidateCell;
        grid.DataError += (s, e) => { e.ThrowException = false; e.Cancel = false; Info("Isi dengan angka yang valid."); };
        numDiscount.ValueChanged += (s, e) => Recalc();
        numPaid.ValueChanged += (s, e) => Recalc();
        btnPay.Click += async (s, e) => await PayAsync();
        btnCancel.Click += (s, e) => CancelSale();
        KeyDown += async (s, e) =>
        {
            if (e.KeyCode == Keys.F2) { txtBarcode.Focus(); e.Handled = true; }
            else if (e.KeyCode == Keys.F9) { e.Handled = true; await PayAsync(); }
            else if (e.KeyCode == Keys.Escape) { e.Handled = true; CancelSale(); }
        };
        Load += (s, e) => { Recalc(); txtBarcode.Focus(); };
    }

    private void ValidateCell(object sender, DataGridViewCellValidatingEventArgs e)
    {
        string col = grid.Columns[e.ColumnIndex].Name;
        if (col != "Qty" && col != "Discount") return;
        string txt = Convert.ToString(e.FormattedValue)?.Replace(",", "").Replace(".", "");
        if (!int.TryParse(txt, out int v) || v < 0 || (col == "Qty" && v == 0))
        {
            e.Cancel = true;
            grid.Rows[e.RowIndex].ErrorText = col == "Qty" ? "Qty harus bilangan bulat > 0" : "Diskon harus angka >= 0";
        }
        else grid.Rows[e.RowIndex].ErrorText = "";
    }

    private async Task AddByInputAsync()
    {
        string input = txtBarcode.Text.Trim();
        if (input.Length == 0) return;
        await RunAsync(async () =>
        {
            Product p;
            try { p = await AppServices.Sales.FindByBarcodeAsync(input); }
            catch (Core.Dal.BusinessException)
            {
                // bukan barcode: cari berdasarkan nama, ambil hasil pertama bila hanya satu yang cocok
                var res = await AppServices.Products.SearchAsync(input, null, 1, 2);
                if (res.Items.Count != 1) throw new Core.Dal.BusinessException(
                    res.Items.Count == 0 ? "Produk tidak ditemukan." : "Ada beberapa produk yang cocok, ketik lebih spesifik atau scan barcode.");
                p = res.Items[0];
            }
            if (p.Stock <= 0) throw new Core.Dal.BusinessException("Stok " + p.Name + " habis.");
            var existing = cart.FirstOrDefault(c => c.ProductId == p.Id);
            if (existing != null)
            {
                if (existing.Qty + 1 > p.Stock) throw new Core.Dal.BusinessException("Stok " + p.Name + " hanya " + p.Stock + ".");
                existing.Qty++;
            }
            else cart.Add(new CartItem { ProductId = p.Id, Barcode = p.Barcode, Name = p.Name, Price = p.Price, Qty = 1 });
            grid.Refresh();
            txtBarcode.Clear(); txtBarcode.Focus();
            Recalc();
        });
    }

    private void Recalc()
    {
        decimal sub = SaleCalculator.Subtotal(cart);
        decimal total = SaleCalculator.Total(sub, numDiscount.Value);
        lblSubtotal.Text = sub.ToString("N0");
        lblTax.Text = SaleCalculator.Tax(sub).ToString("N0");
        lblTotal.Text = total.ToString("N0");
        decimal change = numPaid.Value - total;
        lblChange.Text = (change < 0 ? 0 : change).ToString("N0");
        grid.Refresh();
    }

    private async Task PayAsync()
    {
        Err.Clear();
        if (cart.Count == 0) { Info("Keranjang masih kosong."); return; }
        decimal total = SaleCalculator.Total(SaleCalculator.Subtotal(cart), numDiscount.Value);
        if (numPaid.Value < total) { Err.SetIconPadding(numPaid, -40); Err.SetError(numPaid, "Uang pembayaran kurang"); numPaid.Focus(); return; }

        await RunAsync(async () =>
        {
            var receipt = await AppServices.Sales.CheckoutAsync(cart.ToList(), numDiscount.Value, numPaid.Value);
            cart.Clear(); numDiscount.Value = 0; numPaid.Value = 0; Recalc();
            if (Confirm("Transaksi " + receipt.Invoice + " berhasil.\nKembalian: " + receipt.Change.ToString("N0") + "\n\nCetak struk?"))
                ReceiptPrinter.Preview(this, receipt);
            txtBarcode.Focus();
        });
    }

    private void CancelSale()
    {
        if (cart.Count == 0) return;
        if (!Confirm("Batalkan transaksi ini?")) return;
        cart.Clear(); numDiscount.Value = 0; numPaid.Value = 0; Recalc();
    }
}
