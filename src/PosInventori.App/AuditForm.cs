namespace PosInventori.App;

class AuditForm : BaseForm
{
    private readonly DataGridView grid = Ui.Grid();
    private readonly Button btnRefresh = Ui.Button("Refresh");

    public AuditForm()
    {
        Text = "Audit Log";
        ClientSize = new Size(950, 520);
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        top.Controls.Add(btnRefresh);
        Body.Controls.Add(grid); Body.Controls.Add(top);
        grid.BringToFront();
        btnRefresh.Click += async (s, e) => await LoadAsync();
        Load += async (s, e) => await LoadAsync();
    }

    private async Task LoadAsync() => await RunAsync(async () => grid.DataSource = await AppServices.Audit.GetRecentAsync(500));
}
