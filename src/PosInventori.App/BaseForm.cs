using PosInventori.Core.Bll;
using PosInventori.Core.Dal;

namespace PosInventori.App;

static class Ui
{
    public static readonly Color Primary = Color.FromArgb(37, 99, 235);
    public static readonly Color Bg = Color.FromArgb(243, 244, 246);
    public static readonly Color Danger = Color.FromArgb(220, 38, 38);
    public static readonly Color Success = Color.FromArgb(22, 163, 74);
    public static readonly Font Normal = new Font("Segoe UI", 9.5f);
    public static readonly Font Big = new Font("Segoe UI", 20f, FontStyle.Bold);

    public static Button Button(string text, Color? color = null)
    {
        var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(90, 32), FlatStyle = FlatStyle.Flat,
            BackColor = color ?? Primary, ForeColor = Color.White, Margin = new Padding(3), UseVisualStyleBackColor = false };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    public static Label Label(string text) => new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 3, 3) };

    public static DataGridView Grid(bool readOnly = true)
    {
        return new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = readOnly, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle, EnableHeadersVisualStyles = true
        };
    }

    public static DataGridViewTextBoxColumn Col(string prop, string header, bool readOnly = true, string format = null)
    {
        var c = new DataGridViewTextBoxColumn { DataPropertyName = prop, HeaderText = header, ReadOnly = readOnly, Name = prop };
        if (format != null) c.DefaultCellStyle.Format = format;
        return c;
    }

    public static NumericUpDown Num(decimal max = 1000000000, int decimals = 0) =>
        new NumericUpDown { Maximum = max, Minimum = 0, DecimalPlaces = decimals, ThousandsSeparator = true, Dock = DockStyle.Fill };
}

/// <summary>Dasar semua form: tema konsisten, indikator loading, dan penanganan error yang ramah.</summary>
class BaseForm : Form
{
    protected readonly ProgressBar Loading = new ProgressBar
    { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Dock = DockStyle.Fill, Visible = false, Margin = new Padding(0) };
    protected readonly ErrorProvider Err = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };
    protected readonly Panel Body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };

    public BaseForm()
    {
        Font = Ui.Normal;
        BackColor = Ui.Bg;
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterScreen;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0), Padding = new Padding(0) };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 4));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(Loading, 0, 0);
        root.Controls.Add(Body, 0, 1);
        Controls.Add(root);
    }

    /// <summary>Jalankan operasi async dengan indikator loading; semua error ditangani di sini.</summary>
    protected async Task RunAsync(Func<Task> action)
    {
        Loading.Visible = true;
        UseWaitCursor = true;
        try { await action(); }
        catch (BusinessException ex) { MessageBox.Show(ex.Message, "Informasi", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        catch (UnauthorizedAccessException ex) { MessageBox.Show(ex.Message, "Akses ditolak", MessageBoxButtons.OK, MessageBoxIcon.Stop); }
        catch (Exception ex)
        {
            AppLogger.Log("ERROR", GetType().Name, ex);
            MessageBox.Show("Terjadi kesalahan. Silakan coba lagi atau hubungi admin.", "Kesalahan", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { UseWaitCursor = false; if (!IsDisposed) Loading.Visible = false; }
    }

    protected static void Info(string msg) => MessageBox.Show(msg, "Informasi", MessageBoxButtons.OK, MessageBoxIcon.Information);
    protected static bool Confirm(string msg) => MessageBox.Show(msg, "Konfirmasi", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    protected static TableLayoutPanel FormTable(int rows)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return t;
    }

    protected static void AddRow(TableLayoutPanel t, string label, Control c)
    {
        int r = t.RowCount++;
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        c.Dock = DockStyle.Fill;
        t.Controls.Add(Ui.Label(label), 0, r);
        t.Controls.Add(c, 1, r);
    }
}
