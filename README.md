# Sistem POS & Manajemen Inventori (C# WinForms x MySQL)

Tugas Praktik Pemrograman Visual - Kelompok 5.

## Instalasi
1. Pasang Visual Studio 2022 (workload .NET desktop), .NET 8 SDK, dan MySQL 8.x (course memakai MySQL 8.4 + MySQL Workbench).
2. Buat database, jalankan **berurutan** di MySQL Workbench / CLI:
   ```
   mysql -u root -p < database/schema.sql
   mysql -u root -p < database/seed.sql
   mysql -u root -p < database/routines.sql
   ```
3. Buka `PosInventori.sln`, klik kanan solution > Restore NuGet Packages (paket `MySql.Data`, xunit).
4. Sesuaikan `Uid` dan `Pwd` pada `src/PosInventori.App/App.config` (connection string `PosDb`). Isi juga `MySqlBinPath` bila ingin memakai backup/restore.
5. Set `PosInventori.App` sebagai Startup Project, lalu F5.

## Akun default
| Username | Password | Role |
|---|---|---|
| admin | Admin#123 | Admin |
| kasir1 | Kasir#123 | Kasir |
| gudang1 | Gudang#123 | Gudang |

Password disimpan sebagai SHA-256 + salt unik per user (bukan plaintext).

## Hak akses
| Role | Menu |
|---|---|
| Admin | semua menu, user, audit log, laporan, backup/restore |
| Kasir | Penjualan (+struk), Retur Penjualan |
| Gudang | Produk, Supplier, Pembelian, Stok |

Menu tanpa hak akses disembunyikan di UI dan tetap diblokir di lapisan BLL (`Session.Require`).
Login gagal 3 kali: akun terkunci 5 menit dan tercatat di `audit_logs`.

## Arsitektur (3 lapis)
```
PosInventori.App   (UI WinForms, tanpa SQL)
      |
PosInventori.Core
  Bll/   aturan bisnis: AuthService, SaleService, ReturnService, PurchaseService, ReportService, Session/Permission
  Dal/   pola Repository (interface + implementasi MySQL, semua query parameterized @param)
  Models/
      |
MySQL db_pos  (tabel, view, trigger, function, stored procedure)
```
Connection string ada di `App.config`, bukan di kode.

## Database
- 14 tabel: `roles, users, categories, suppliers, customers, products, sales, sale_items, purchases, purchase_items, sale_returns, sale_return_items, stock_movements, audit_logs`
- Stored procedure: `sp_checkout`, `sp_receive_purchase`, `sp_return_sale` (START TRANSACTION, ROLLBACK, EXIT HANDLER)
- Trigger: `trg_products_au_price`, `trg_sales_ad`
- View: `v_sales_daily`, `v_low_stock`
- Function: `fn_calc_total` (total + pajak 11% - diskon)
- Concurrency: `SELECT ... FOR UPDATE` pada baris produk di dalam `sp_checkout` (produk dikunci berurutan menurut id).

## Unit test
`dotnet test` (15 test xUnit untuk lapisan BLL, tanpa database memakai fake repository).

## Catatan
- Kode belum dikompilasi/dijalankan di lingkungan penyusun (tidak ada .NET dan MySQL); build dan uji dulu di Visual Studio, lalu perbaiki bila ada error kompilasi.
- Bukti EXPLAIN: Laporan > tombol EXPLAIN.
