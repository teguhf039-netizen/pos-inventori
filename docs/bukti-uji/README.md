# Bukti Uji (Screenshot)

Folder ini berisi screenshot bukti pengujian aplikasi Sistem POS & Inventori.
Nama file diawali kode uji supaya urut. Format: PNG.

- `uji-penguji/`        : 6 skenario uji dari penguji (video demo juga menunjukkan keenamnya)
- `test-case-manual/`   : bukti baris test case manual yang belum dirujuk dari gambar di laporan

Bukti yang sudah ada sebagai gambar di laporan PDF (login, menu per role, produk, penjualan,
struk, pembelian, retur, stok, laporan, EXPLAIN, Test Explorer) tidak diulang di sini.

## 1. uji-penguji/

| Kode | File | Yang harus terlihat | Status |
|---|---|---|---|
| Uji 1 | `uji1_rollback_1_sebelum.png` | Jumlah baris `sales` dan stok 5 produk sebelum checkout | [ ] |
| Uji 1 | `uji1_rollback_2_koneksi_putus.png` | Pesan ramah di aplikasi saat MySQL dimatikan di tengah proses | [x] |
| Uji 1 | `uji1_rollback_3_sesudah.png` | Jumlah `sales` dan stok sama seperti sebelumnya (tidak tersimpan setengah) | [ ] |
| Uji 2 | `uji2_concurrency_sebelum.png` | Produk uji bersisa stok 1 sebelum dua jendela membayar | [x] |
| Uji 2 | `uji2_concurrency_dua_jendela.png` | Dua jendela berdampingan: satu transaksi berhasil, satu ditolak "Stok tidak mencukupi" | [x] |
| Uji 2 | `uji2_concurrency_hasil.png` | Stok akhir 0 (tidak negatif) setelah dua jendela membayar | [x] |
| Uji 3 | `uji3_sql_injection.png` | `' OR '1'='1' --` di kolom cari: tidak error, tidak bocor semua data | [x] |
| Uji 4 | `uji4_kasir_ditolak.png` | Login Kasir: menu Admin tidak ada (dan/atau pesan penolakan) | [x] |
| Uji 6 | `uji6_retur_1_sebelum.png` | Transaksi lama berisi 3 item: total dan stok sebelum retur | [x] |
| Uji 6 | `uji6_retur_2_sesudah.png` | Setelah retur 1 item: total dan stok benar | [x] |
| Uji 6 | `uji6_retur_3_audit.png` | Baris audit log retur | [x] |
| Uji 5 | `uji5_10000_produk_paging.png` | 10.000 produk dimuat, paging berjalan, UI responsif | [x] |
| Uji 5 | `uji5_10000_produk_count.png` | Hasil `SELECT COUNT(*) FROM products;` setelah skrip (10051) | [x] |
| Uji 5 | `uji5_10000_produk_cari.png` | Pencarian di data 10.000 produk | [x] |

### Catatan per uji

**Uji 1 (rollback).** Sebelum checkout, catat:
`SELECT COUNT(*) FROM sales;` dan stok produk yang dijual.
Checkout 5 item, lalu matikan service MySQL di tengah proses (Windows: `services.msc`,
Stop pada service MySQL). Nyalakan lagi, jalankan query yang sama, hasilnya harus sama.

**Uji 2 (concurrency).** Buat satu produk bersisa stok 1, jalankan dua instance aplikasi
(login kasir di keduanya), isi keranjang produk itu di keduanya, tekan Bayar hampir bersamaan.

**Uji 3.** Ketik persis `' OR '1'='1' --` di kolom cari form Produk.

**Uji 6 (retur).** Cari transaksi seed yang berisi 3 item:
```sql
USE db_pos;
SELECT s.invoice_no, s.total, COUNT(*) AS jumlah_item
FROM sales s JOIN sale_items si ON si.sale_id = s.id
GROUP BY s.id HAVING COUNT(*) = 3 LIMIT 5;
```
Retur satu item dari salah satunya, lalu catat total, stok produk yang diretur, dan audit log:
```sql
SELECT total FROM sales WHERE invoice_no = '<isi invoice>';
SELECT log_time, action, detail FROM audit_logs ORDER BY id DESC LIMIT 5;
```

**Uji 5 (10.000 produk).** Skrip data uji (tidak ada di seed; jalankan di Workbench):
```sql
USE db_pos;
SET SESSION cte_max_recursion_depth = 10000;
INSERT INTO products (barcode, name, category_id, supplier_id, price, cost, stock, min_stock)
WITH RECURSIVE n AS (SELECT 1 AS i UNION ALL SELECT i + 1 FROM n WHERE i < 10000)
SELECT CONCAT('99', LPAD(i, 8, '0')), CONCAT('Produk Uji ', i),
       (SELECT MIN(id) FROM categories), NULL,
       1000 + (i % 50) * 500, 800 + (i % 50) * 400, 100, 10
FROM n;
```
Skrip ini belum dijalankan oleh penyusun; bila ada error, kirim pesan errornya.
Setelah uji, hapus data uji:
```sql
DELETE FROM products WHERE name LIKE 'Produk Uji %';
```

## 2. test-case-manual/

| Baris | File | Yang harus terlihat | Status |
|---|---|---|---|
| 2 | `tc02_password_salah.png` | Pesan salah saat password salah 1 kali | [x] |
| 3 | `tc03_audit_locked.png` | Hasil `SELECT action, COUNT(*) FROM audit_logs GROUP BY action;` (ada ACCOUNT_LOCKED) | [x] |
| 5 | `tc05_tambah_produk.png` | Produk baru muncul di grid | [x] |
| 6 | `tc06_validasi_kosong.png` | ErrorProvider pada nama/barcode kosong | [x] |
| 7 | `tc07_barcode_duplikat.png` | Pesan data sudah ada | [x] |
| 8 | `tc08_cari_realtime.png` | Grid terfilter setelah mengetik | [x] |
| 11 | `tc11_stok_kurang.png` | Pesan stok tidak mencukupi | [x] |
| 12 | `tc12_uang_kurang.png` | Pesan pembayaran kurang | [x] |
| 13 | `tc13_kartu_stok_purchase.png` | Baris PURCHASE di kartu stok Mi Instan Goreng | [x] |
| 14 | `tc14_po_dua_kali.png` | Pesan PO sudah diterima | [x] |
| 18 | `tc18_backup_restore.png` | File .sql terbentuk dan data kembali setelah restore | [x] |

Baris 9 (SQL injection) memakai bukti yang sama dengan `uji3_sql_injection.png`.
