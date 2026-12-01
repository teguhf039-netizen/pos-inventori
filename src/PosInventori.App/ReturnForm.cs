using System.Data;
using PosInventori.Core.Models;

namespace PosInventori.App;

class ReturnForm : BaseForm
{
    private readonly TextBox txtInvoice = new TextBox();
    private readonly Button btnFind = Ui.Button("Cari"), btnProcess = Ui.Button("Proses Retur", Ui.Danger);
    private readonly Label lblInfo = new Label { AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
    private readonly DataGridView grid = Ui.Grid(false);
    private SaleReceipt receipt;
    private DataTable table;

    public ReturnForm()
    {
        Text = "Retur Penjualan";
        ClientSize = new Size(900, 500);
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        txtInvoice.Width = 220;
        top.Controls.AddRange(new Control[] { Ui.Label("No. Invoice:"), txtInvoice, btnFind, lblInfo });
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        bottom.Controls.Add(btnProcess);
        Body.Controls.Add(grid); Body.Controls.Add(bottom); Body.Controls.Add(top);
        grid.BringToFront();

        txtInvoice.TabIndex = 0; btnFind.TabIndex = 1; grid.TabIndex = 2; btnProcess.TabIndex = 3;
        AcceptButton = btnFind;
        btnFind.Click += async (s, e) => await FindAsync();
        btnProcess.Click += async (s, e) => await ProcessAsync();
        grid.DataError += (s, e) => { e.ThrowException = false; Info("Isi qty retur dengan angka."); };
    }

    private async Task FindAsync()
    {
        Err.Clear();
        if (string.IsNullOrWhiteSpace(txtInvoice.Text)) { Err.SetError(txtInvoice, "Nomor invoice wajib diisi"); return; }
        await RunAsync(async () =>
        {
            receipt = await AppServices.Returns.FindInvoiceAsync(txtInvoice.Text);
            lblInfo.Text = $"{receipt.Invoice} | {receipt.Date:dd/MM/yyyy HH:mm} | Total {receipt.Total:N0}";
            table = new DataTable();
            table.Columns.Add("SaleItemId", typeof(int)); table.Columns.Add("Produk"); table.Columns.Add("Qty", typeof(int));
            table.Columns.Add("SudahRetur", typeof(int)); table.Columns.Add("QtyRetur", typeof(int));
            foreach (var l in receipt.Lines) table.Rows.Add(l.SaleItemId, l.ProductName, l.Qty, l.ReturnedQty, 0);
            grid.DataSource = table;
            grid.Columns["SaleItemId"].Visible = false;
            foreach (DataGridViewColumn c in grid.Columns) c.ReadOnly = c.Name != "QtyRetur";
        });
    }

    private async Task ProcessAsync()
    {
        if (receipt == null || table == null) { Info("Cari invoice terlebih dahulu."); return; }
        grid.EndEdit();
        var items = new List<ReturnItemInput>();
        foreach (DataRow r in table.Rows)
        {
            int q = Convert.ToInt32(r["QtyRetur"]);
            if (q < 0 || q > Convert.ToInt32(r["Qty"]) - Convert.ToInt32(r["SudahRetur"]))
            { Info("Qty retur untuk " + r["Produk"] + " melebihi sisa yang bisa diretur."); return; }
            if (q > 0) items.Add(new ReturnItemInput { SaleItemId = Convert.ToInt32(r["SaleItemId"]), Qty = q });
        }
        if (items.Count == 0) { Info("Isi qty retur minimal pada satu item."); return; }
        if (!Confirm("Proses retur untuk " + items.Count + " item?")) return;

        await RunAsync(async () =>
        {
            await AppServices.Returns.ReturnAsync(receipt.SaleId, items);
            Info("Retur berhasil. Stok dan total transaksi telah dikoreksi.");
            await FindAsync();
        });
    }
}
