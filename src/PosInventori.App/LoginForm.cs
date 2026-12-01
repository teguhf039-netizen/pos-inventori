namespace PosInventori.App;

class LoginForm : BaseForm
{
    private readonly TextBox txtUser = new TextBox { MaxLength = 50 };
    private readonly TextBox txtPass = new TextBox { UseSystemPasswordChar = true, MaxLength = 100 };
    private readonly Button btnLogin = Ui.Button("Masuk");
    private readonly Label lblMsg = new Label { AutoSize = true, ForeColor = Ui.Danger, Margin = new Padding(3, 8, 3, 3) };

    public LoginForm()
    {
        Text = "Login - Sistem POS & Inventori";
        ClientSize = new Size(360, 230);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;

        var title = new Label { Text = "Sistem POS & Inventori", Font = new Font("Segoe UI", 14f, FontStyle.Bold), AutoSize = true, ForeColor = Ui.Primary };
        var t = FormTable(2);
        AddRow(t, "Username", txtUser);
        AddRow(t, "Password", txtPass);
        var flow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(0, 6, 0, 0) };
        flow.Controls.Add(btnLogin);
        flow.Controls.Add(lblMsg);
        Body.Controls.Add(flow);
        Body.Controls.Add(t);
        Body.Controls.Add(title);
        title.Dock = DockStyle.Top;

        txtUser.TabIndex = 0; txtPass.TabIndex = 1; btnLogin.TabIndex = 2;
        AcceptButton = btnLogin;
        btnLogin.Click += async (s, e) => await DoLogin();
    }

    private async Task DoLogin()
    {
        Err.Clear();
        lblMsg.Text = "";
        if (string.IsNullOrWhiteSpace(txtUser.Text)) { Err.SetError(txtUser, "Username wajib diisi"); return; }
        if (txtPass.Text.Length == 0) { Err.SetError(txtPass, "Password wajib diisi"); return; }

        btnLogin.Enabled = false;
        await RunAsync(async () =>
        {
            var r = await AppServices.Auth.LoginAsync(txtUser.Text, txtPass.Text);
            if (r.Success)
            {
                AppServices.Session.CurrentUser = r.User;
                DialogResult = DialogResult.OK;
            }
            else
            {
                lblMsg.Text = r.Message;
                txtPass.Clear();
                txtPass.Focus();
            }
        });
        btnLogin.Enabled = true;
    }
}
