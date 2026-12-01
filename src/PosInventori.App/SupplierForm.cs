using PosInventori.Core.Models;

namespace PosInventori.App;

class SupplierForm : BaseForm
{
    private readonly DataGridView grid = Ui.Grid();
    private readonly TextBox txtName = new TextBox { MaxLength = 100 }, txtPhone = new TextBox { MaxLength = 30 }, txtAddress = new TextBox { MaxLength = 200 };
    private readonly Button btnNew = Ui.Button("Baru"), btnSave = Ui.Button("Simpan", Ui.Success);
    private Supplier current = new Supplier();

    public SupplierForm()
    {
        Text = "Master Supplier";
        ClientSize = new Size(900, 480);
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        grid.AutoGenerateColumns = false;
        grid.Columns.AddRange(Ui.Col("Name", "Nama"), Ui.Col("Phone", "Telepon"), Ui.Col("Address", "Alamat"));
        var t = FormTable(3);
        AddRow(t, "Nama", txtName); AddRow(t, "Telepon", txtPhone); AddRow(t, "Alamat", txtAddress);
        var btns = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        btns.Controls.AddRange(new Control[] { btnNew, btnSave });
        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0) };
        right.Controls.Add(btns); right.Controls.Add(t);
        split.Controls.Add(grid, 0, 0); split.Controls.Add(right, 1, 0);
        Body.Controls.Add(split);

        txtName.TabIndex = 0; txtPhone.TabIndex = 1; txtAddress.TabIndex = 2; btnSave.TabIndex = 3;
        grid.SelectionChanged += (s, e) =>
        {
            if (grid.CurrentRow?.DataBoundItem is Supplier sp)
            { current = sp; txtName.Text = sp.Name; txtPhone.Text = sp.Phone; txtAddress.Text = sp.Address; }
        };
        btnNew.Click += (s, e) => { current = new Supplier(); txtName.Clear(); txtPhone.Clear(); txtAddress.Clear(); txtName.Focus(); };
        btnSave.Click += async (s, e) => await SaveAsync();
        Load += async (s, e) => await LoadAsync();
    }

    private async Task LoadAsync() => await RunAsync(async () => grid.DataSource = await AppServices.Suppliers.GetAllAsync());

    private async Task SaveAsync()
    {
        Err.Clear();
        if (string.IsNullOrWhiteSpace(txtName.Text)) { Err.SetError(txtName, "Nama supplier wajib diisi"); return; }
        await RunAsync(async () =>
        {
            await AppServices.Suppliers.SaveAsync(new Supplier { Id = current.Id, Name = txtName.Text.Trim(), Phone = txtPhone.Text.Trim(), Address = txtAddress.Text.Trim() });
            current = new Supplier(); txtName.Clear(); txtPhone.Clear(); txtAddress.Clear();
            grid.DataSource = await AppServices.Suppliers.GetAllAsync();
        });
    }
}
