using System.Security.Cryptography;
using System.Text;
using PosInventori.Core.Models;

namespace PosInventori.Core.Bll;

public interface IClock { DateTime Now { get; } }
public class SystemClock : IClock { public DateTime Now => DateTime.Now; }

/// <summary>Logger sederhana ke logs/appyyyyMMdd.log</summary>
public static class AppLogger
{
    private static readonly object Gate = new();
    public static string LogDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "logs");

    public static void Log(string level, string message, Exception ex = null)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(LogDirectory);
                string file = Path.Combine(LogDirectory, "app" + DateTime.Now.ToString("yyyyMMdd") + ".log");
                var sb = new StringBuilder();
                sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append(" [").Append(level).Append("] ").Append(message);
                if (ex != null) sb.Append(Environment.NewLine).Append(ex);
                File.AppendAllText(file, sb.AppendLine().ToString());
            }
        }
        catch { /* logger tidak boleh menjatuhkan aplikasi */ }
    }
}

/// <summary>SHA-256 + salt unik per user.</summary>
public static class PasswordHasher
{
    public static string NewSalt()
    {
        var b = new byte[16];
        RandomNumberGenerator.Fill(b);
        return Convert.ToBase64String(b);
    }

    public static string Hash(string password, string salt)
    {
        byte[] data = SHA256.HashData(Encoding.UTF8.GetBytes(salt + password));
        return Convert.ToHexString(data).ToLowerInvariant();
    }

    public static bool Verify(string password, string salt, string expectedHash) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Hash(password, salt)), Encoding.ASCII.GetBytes(expectedHash ?? ""));
}

public enum Permission
{
    ManageUsers, ViewAudit, Backup, ViewReports,
    ViewProducts, ManageProducts, ManageSuppliers, ManagePurchase, ViewStock,
    Sell, Return
}

/// <summary>Hak akses per role. Dipakai UI (sembunyikan menu) dan dicek ulang di setiap service (blokir di BLL).</summary>
public static class RolePermissions
{
    private static readonly Dictionary<string, HashSet<Permission>> Map = new()
    {
        [RoleNames.Admin] = new HashSet<Permission>(Enum.GetValues<Permission>()),
        [RoleNames.Kasir] = new HashSet<Permission> { Permission.Sell, Permission.Return, Permission.ViewProducts },
        [RoleNames.Gudang] = new HashSet<Permission>
        {
            Permission.ViewProducts, Permission.ManageProducts, Permission.ManageSuppliers,
            Permission.ManagePurchase, Permission.ViewStock
        }
    };

    public static bool Can(string role, Permission p) => role != null && Map.TryGetValue(role, out var set) && set.Contains(p);
}

public class Session
{
    public User CurrentUser { get; set; }
    public bool Can(Permission p) => CurrentUser != null && RolePermissions.Can(CurrentUser.Role, p);

    public void Require(Permission p)
    {
        if (CurrentUser == null) throw new UnauthorizedAccessException("Anda belum login.");
        if (!Can(p)) throw new UnauthorizedAccessException("Anda tidak memiliki hak akses untuk fitur ini.");
    }
}
