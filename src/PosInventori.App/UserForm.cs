using System.Data;
using PosInventori.Core.Models;

namespace PosInventori.App;

class UserForm : BaseForm
{
    private readonly DataGridView grid = Ui.Grid();
    private readonly TextBox txtUser = new TextBox { MaxLength = 50 }, txtFull = new TextBox { MaxLength = 100 }, txtPass = new TextBox { UseSystemPasswordChar = true };
    private readonly ComboBox cmbRole = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button btnAdd = Ui.Button("Tambah User", Ui.Success), btnToggle = Ui.Button("Aktif/Nonaktif", Color.Gray);

    public UserForm()
    {
        Text = "Manajemen User";
        ClientSize = new Size(900, 480);
        cmbRole.Items.AddRange(new object[] { RoleNames.Admin, RoleNames.Kasir, RoleNames.Gudang });
        cmbRole.SelectedIndex = 1;
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        var t = FormTable(4);
        AddRow(t, "Username", txtUser); AddRow(t, "Nama lengkap", txtFull); AddRow(t, "Password", txtPass); AddRow(t, "Role", cmbRole);
        var btns = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        btns.Controls.AddRange(new Control[] { btnAdd, btnToggle });
        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0) };
        right.Controls.Add(btns); right.Controls.Add(t);
        split.Controls.Add(grid, 0, 0); split.Controls.Add(right, 1, 0);
        Body.Controls.Add(split);

        btnAdd.Click += async (s, e) => await AddAsync();
        btnToggle.Click += async (s, e) => await ToggleAsync();
        Load += async (s, e) => await LoadAsync();
    }

    private async Task LoadAsync() => await RunAsync(async () => grid.DataSource = await AppServices.Users.GetAllAsync());

    private async Task AddAsync()
    {
        Err.Clear();
        if (string.IsNullOrWhiteSpace(txtUser.Text)) { Err.SetError(txtUser, "Username wajib diisi"); return; }
        if (string.IsNullOrWhiteSpace(txtFull.Text)) { Err.SetError(txtFull, "Nama wajib diisi"); return; }
        if (txtPass.Text.Length < 8) { Err.SetError(txtPass, "Password minimal 8 karakter"); return; }
        await RunAsync(async () =>
        {
            await AppServices.Users.CreateAsync(txtUser.Text, txtFull.Text, txtPass.Text, cmbRole.SelectedItem.ToString());
            txtUser.Clear(); txtFull.Clear(); txtPass.Clear();
            grid.DataSource = await AppServices.Users.GetAllAsync();
        });
    }

    private async Task ToggleAsync()
    {
        if (!(grid.CurrentRow?.DataBoundItem is DataRowView r)) return;
        int id = Convert.ToInt32(r["id"]);
        if (id == AppServices.Session.CurrentUser.Id) { Info("Tidak dapat menonaktifkan akun yang sedang dipakai."); return; }
        bool active = Convert.ToInt32(r["is_active"]) == 1;
        await RunAsync(async () =>
        {
            await AppServices.Users.SetActiveAsync(id, !active);
            grid.DataSource = await AppServices.Users.GetAllAsync();
        });
    }
}
