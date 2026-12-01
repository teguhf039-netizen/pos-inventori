using System.Configuration;
using PosInventori.Core.Bll;
using PosInventori.Core.Dal;

namespace PosInventori.App;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        Application.ThreadException += (s, e) =>
        {
            AppLogger.Log("ERROR", "Unhandled UI exception", e.Exception);
            MessageBox.Show("Terjadi kesalahan tak terduga. Silakan coba lagi.", "POS", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        AppDomain.CurrentDomain.UnhandledException += (s, e) => AppLogger.Log("FATAL", "Unhandled exception", e.ExceptionObject as Exception);

        var cs = ConfigurationManager.ConnectionStrings["PosDb"]?.ConnectionString;
        if (string.IsNullOrWhiteSpace(cs))
        {
            MessageBox.Show("Connection string 'PosDb' tidak ditemukan di App.config.", "POS", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        Db.ConnectionString = cs;
        AppServices.Init(cs, ConfigurationManager.AppSettings["MySqlBinPath"]);

        using (var login = new LoginForm())
        {
            if (login.ShowDialog() != DialogResult.OK) return;
        }
        Application.Run(new MainForm());
    }
}
