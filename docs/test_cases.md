# Test Case Manual

| No | Fitur | Skenario | Langkah | Hasil yang Diharapkan | Status |
|---|---|---|---|---|---|
| 1 | Login | Login valid | Masuk sebagai kasir1 / Kasir#123 | Masuk, menu hanya Penjualan dan Retur | |
| 2 | Login | Password salah | Isi password salah 1 kali | Pesan "Username atau password salah", tercatat LOGIN_FAILED | |
| 3 | Login | Kunci akun | Salah password 3 kali berturut-turut | Akun terkunci 5 menit, tercatat ACCOUNT_LOCKED di audit_logs | |
| 4 | Otorisasi | Kasir buka form Admin | Login Kasir, cari menu User/Audit | Menu tidak tampil; pemanggilan service ditolak di BLL | |
| 5 | Produk | Tambah produk | Isi data lengkap, Simpan | Produk muncul di grid | |
| 6 | Produk | Validasi input | Kosongkan nama/barcode, Simpan | ErrorProvider tampil, data tidak tersimpan | |
| 7 | Produk | Barcode duplikat | Simpan barcode yang sudah ada | Pesan "Data sudah ada (duplikat)" | |
| 8 | Produk | Pencarian real-time | Ketik nama produk | Grid terfilter setelah jeda 300 ms | |
| 9 | Produk | SQL Injection | Ketik `' OR '1'='1' --` di kolom cari | Tidak ada error/kebocoran data, hasil kosong | |
| 10 | Penjualan | Checkout normal | Tambah 3 produk, bayar, F9 | Transaksi tersimpan, stok berkurang, struk dapat dicetak | |
| 11 | Penjualan | Stok kurang | Jual qty melebihi stok | Pesan "Stok tidak mencukupi", tidak ada data tersimpan | |
| 12 | Penjualan | Uang kurang | Bayar kurang dari total | Pesan pembayaran kurang | |
| 13 | Penjualan | Concurrency | Dua instance jual produk stok 1 bersamaan | Hanya satu berhasil | |
| 14 | Penjualan | Rollback | Matikan MySQL di tengah checkout | Tidak ada data setengah tersimpan | |
| 15 | Pembelian | Terima PO | Buat PO lalu Terima Barang | Stok bertambah, kartu stok tercatat PURCHASE | |
| 16 | Pembelian | Terima dua kali | Terima PO yang sama lagi | Pesan "PO sudah diterima" | |
| 17 | Retur | Retur sebagian | Retur 1 dari 3 item transaksi lama | Total, stok, dan audit log benar | |
| 18 | Stok | Stok minimum | Buka menu Stok | Produk stok <= minimum tampil | |
| 19 | Laporan | Rentang tanggal | Pilih rentang, Tampilkan, Export CSV | Data benar, file CSV terbuat | |
| 20 | Backup | Backup/restore | Login Admin, Backup lalu Restore | File .sql terbuat dan data kembali | |
