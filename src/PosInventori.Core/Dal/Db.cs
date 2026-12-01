using System.Data;
using MySql.Data.MySqlClient;

namespace PosInventori.Core.Dal;

/// <summary>Pesan yang aman ditampilkan ke pengguna.</summary>
public class BusinessException : Exception
{
    public BusinessException(string message) : base(message) { }
    public BusinessException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>Pabrik koneksi. Connection string diisi dari App.config oleh aplikasi (bukan ditulis di kode).</summary>
public static class Db
{
    public static string ConnectionString { get; set; }

    public static MySqlConnection Create() => new MySqlConnection(ConnectionString);

    public static async Task<DataTable> QueryTableAsync(string sql, params MySqlParameter[] ps)
    {
        try
        {
            using var conn = Create();
            await conn.OpenAsync();
            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddRange(ps);
            using var rd = await cmd.ExecuteReaderAsync();
            var dt = new DataTable();
            dt.Load(rd);
            return dt;
        }
        catch (MySqlException ex) { throw Translate(ex); }
    }

    public static async Task<object> ScalarAsync(string sql, params MySqlParameter[] ps)
    {
        try
        {
            using var conn = Create();
            await conn.OpenAsync();
            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddRange(ps);
            return await cmd.ExecuteScalarAsync();
        }
        catch (MySqlException ex) { throw Translate(ex); }
    }

    public static async Task<int> ExecAsync(string sql, params MySqlParameter[] ps)
    {
        try
        {
            using var conn = Create();
            await conn.OpenAsync();
            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddRange(ps);
            return await cmd.ExecuteNonQueryAsync();
        }
        catch (MySqlException ex) { throw Translate(ex); }
    }

    /// <summary>Ubah MySqlException menjadi pesan ramah. Detail teknis hanya masuk log.</summary>
    public static Exception Translate(MySqlException ex)
    {
        Bll.AppLogger.Log("ERROR", "MySQL error " + ex.Number, ex);
        if (ex.Number == 1644) return new BusinessException(ex.Message);              // SIGNAL dari stored procedure
        if (ex.Number == 1062) return new BusinessException("Data sudah ada (duplikat).");
        if (ex.Number == 1451) return new BusinessException("Data masih dipakai data lain dan tidak dapat dihapus.");
        if (ex.Number == 3819) return new BusinessException("Data tidak memenuhi aturan database.");
        return new BusinessException("Terjadi gangguan pada database. Transaksi dibatalkan, silakan coba lagi.", ex);
    }
}
