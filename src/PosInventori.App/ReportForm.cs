using System.Data;

namespace PosInventori.App;

class ReportForm : BaseForm
{
    private readonly DateTimePicker dtFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly DateTimePicker dtTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly RadioButton rbDaily = new RadioButton { Text = "Harian", Checked = true, AutoSize = true, Margin = new Padding(8, 8, 3, 3) };
    private readonly RadioButton rbMonthly = new RadioButton { Text = "Bulanan", AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
    private readonly Button btnShow = Ui.Button("Tampilkan"), btnCsv = Ui.Button("Export CSV", Ui.Success), btnExplain = Ui.Button("EXPLAIN", Color.Gray);
    private readonly DataGridView grid = Ui.Grid();
    private readonly Panel chart = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
    private DataTable current, last30;

    public ReportForm()
    {
        Text = "Laporan Penjualan";
        ClientSize = new Size(950, 650);
        dtFrom.Value = DateTime.Today.AddDays(-30); dtTo.Value = DateTime.Today;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        bar.Controls.AddRange(new Control[] { Ui.Label("Dari:"), dtFrom, Ui.Label("Sampai:"), dtTo, rbDaily, rbMonthly, btnShow, btnCsv, btnExplain });
        var lbl = new Label { Text = "Grafik penjualan 30 hari terakhir", AutoSize = true, Font = new Font(Ui.Normal, FontStyle.Bold), Margin = new Padding(3, 8, 3, 3) };
        root.Controls.Add(bar, 0, 0); root.Controls.Add(grid, 0, 1); root.Controls.Add(lbl, 0, 2); root.Controls.Add(chart, 0, 3);
        Body.Controls.Add(root);

        chart.Paint += DrawChart;
        chart.Resize += (s, e) => chart.Invalidate();
        btnShow.Click += async (s, e) => await ShowAsync();
        btnCsv.Click += (s, e) => ExportCsv();
        btnExplain.Click += async (s, e) => await ExplainAsync();
        Load += async (s, e) => await RunAsync(async () =>
        {
            last30 = await AppServices.Reports.GetLast30DaysAsync();
            chart.Invalidate();
            await ShowInnerAsync();
        });
    }

    private async Task ShowAsync() => await RunAsync(ShowInnerAsync);

    private async Task ShowInnerAsync()
    {
        current = rbDaily.Checked
            ? await AppServices.Reports.GetDailyAsync(dtFrom.Value, dtTo.Value)
            : await AppServices.Reports.GetMonthlyAsync(dtFrom.Value, dtTo.Value);
        grid.DataSource = current;
        foreach (DataGridViewColumn c in grid.Columns)
            if (c.Name.Contains("total")) c.DefaultCellStyle.Format = "N0";
    }

    private void ExportCsv()
    {
        if (current == null || current.Rows.Count == 0) { Info("Tidak ada data untuk diexport."); return; }
        using var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "laporan_" + DateTime.Now.ToString("yyyyMMdd") + ".csv" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try { AppServices.Reports.ExportCsv(current, dlg.FileName); Info("Export berhasil."); }
        catch (Exception ex) { Core.Bll.AppLogger.Log("ERROR", "Export CSV", ex); Info("Gagal menyimpan file. Pastikan file tidak sedang dibuka."); }
    }

    private async Task ExplainAsync() => await RunAsync(async () =>
    {
        var dt = await AppServices.Reports.ExplainAsync(dtFrom.Value, dtTo.Value);
        grid.DataSource = dt;       // screenshot hasil EXPLAIN untuk laporan
    });

    private void DrawChart(object sender, PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Color.White);
        if (last30 == null || last30.Rows.Count == 0) { g.DrawString("Belum ada data.", Font, Brushes.Gray, 10, 10); return; }
        var vals = last30.Rows.Cast<DataRow>().Select(r => (Day: Convert.ToDateTime(r["sale_day"]), Val: Convert.ToDecimal(r["total_sales"]))).ToList();
        decimal max = vals.Max(v => v.Val); if (max <= 0) max = 1;
        int left = 70, bottom = 28, top = 10, w = chart.ClientSize.Width - left - 10, h = chart.ClientSize.Height - bottom - top;
        if (w <= 0 || h <= 0) return;
        g.DrawLine(Pens.Gray, left, top, left, top + h); g.DrawLine(Pens.Gray, left, top + h, left + w, top + h);
        g.DrawString(max.ToString("N0"), Font, Brushes.Black, 2, top);
        float bw = (float)w / vals.Count;
        using var br = new SolidBrush(Ui.Primary);
        for (int i = 0; i < vals.Count; i++)
        {
            float bh = (float)(vals[i].Val / max) * (h - 4);
            g.FillRectangle(br, left + i * bw + 2, top + h - bh, Math.Max(2, bw - 4), bh);
            if (i % 5 == 0) g.DrawString(vals[i].Day.ToString("dd/MM"), new Font(Font.FontFamily, 7f), Brushes.Black, left + i * bw, top + h + 4);
        }
    }
}
