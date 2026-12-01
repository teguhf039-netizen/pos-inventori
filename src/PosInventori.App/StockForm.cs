using PosInventori.Core.Models;

namespace PosInventori.App;

class StockForm : BaseForm
{
    private readonly DataGridView gridLow = Ui.Grid(), gridCard = Ui.Grid();
    private readonly TextBox txtBarcode = new TextBox { Width = 200 };
    private readonly Button btnFind = Ui.Button("Lihat Kartu Stok");
    private readonly Label lblProduct = new Label { AutoSize = true, Margin = new Padding(8, 8, 3, 3) };

    public StockForm()
    {
        Text = "Stok";
        ClientSize = new Size(900, 600);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        var l1 = new Label { Text = "Peringatan stok minimum", Font = new Font(Ui.Normal, FontStyle.Bold), AutoSize = true, ForeColor = Ui.Danger };
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        bar.Controls.AddRange(new Control[] { Ui.Label("Kartu stok - barcode:"), txtBarcode, btnFind, lblProduct });
        root.Controls.Add(l1, 0, 0); root.Controls.Add(gridLow, 0, 1); root.Controls.Add(bar, 0, 2); root.Controls.Add(gridCard, 0, 3);
        Body.Controls.Add(root);
        AcceptButton = btnFind;
        btnFind.Click += async (s, e) => await CardAsync();
        Load += async (s, e) => await RunAsync(async () => gridLow.DataSource = await AppServices.Stock.GetLowStockAsync());
    }

    private async Task CardAsync()
    {
        Err.Clear();
        if (string.IsNullOrWhiteSpace(txtBarcode.Text)) { Err.SetError(txtBarcode, "Isi barcode produk"); return; }
        await RunAsync(async () =>
        {
            var p = await AppServices.Products.FindByBarcodeAsync(txtBarcode.Text);
            lblProduct.Text = p.Name + " | stok saat ini: " + p.Stock;
            gridCard.DataSource = await AppServices.Stock.GetStockCardAsync(p.Id);
        });
    }
}
