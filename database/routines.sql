-- =====================================================
-- routines.sql : function, view, trigger, stored procedure
-- Jalankan setelah schema.sql (mysql -u root -p db_pos < routines.sql)
-- =====================================================
USE db_pos;

DROP FUNCTION IF EXISTS fn_calc_total;
DROP VIEW IF EXISTS v_sales_daily;
DROP VIEW IF EXISTS v_low_stock;
DROP TRIGGER IF EXISTS trg_products_au_price;
DROP TRIGGER IF EXISTS trg_sales_ad;
DROP PROCEDURE IF EXISTS sp_checkout;
DROP PROCEDURE IF EXISTS sp_receive_purchase;
DROP PROCEDURE IF EXISTS sp_return_sale;

DELIMITER $$

-- ---------- FUNCTION: total = subtotal + pajak 11% - diskon ----------
CREATE FUNCTION fn_calc_total(p_subtotal DECIMAL(14,2), p_discount DECIMAL(14,2))
RETURNS DECIMAL(14,2)
DETERMINISTIC
BEGIN
  RETURN ROUND(p_subtotal + (p_subtotal * 0.11) - p_discount, 2);
END$$

-- ---------- TRIGGER 1: catat perubahan harga ----------
CREATE TRIGGER trg_products_au_price
AFTER UPDATE ON products
FOR EACH ROW
BEGIN
  IF OLD.price <> NEW.price THEN
    INSERT INTO audit_logs(action, detail)
    VALUES ('PRICE_CHANGE',
            CONCAT('Produk ', NEW.barcode, ' harga ', OLD.price, ' -> ', NEW.price));
  END IF;
END$$

-- ---------- TRIGGER 2: catat penghapusan transaksi ----------
CREATE TRIGGER trg_sales_ad
AFTER DELETE ON sales
FOR EACH ROW
BEGIN
  INSERT INTO audit_logs(user_id, action, detail)
  VALUES (OLD.user_id, 'SALE_DELETED', CONCAT('Invoice ', OLD.invoice_no, ' total ', OLD.total));
END$$

-- ---------- SP 1: checkout (transaksi + ROLLBACK + EXIT HANDLER) ----------
-- p_items = JSON: [{"product_id":1,"qty":2,"discount":0}, ...]
CREATE PROCEDURE sp_checkout(
  IN  p_user_id      INT,
  IN  p_customer_id  INT,
  IN  p_items        JSON,
  IN  p_trx_discount DECIMAL(14,2),
  IN  p_paid         DECIMAL(14,2),
  OUT p_sale_id      INT,
  OUT p_invoice      VARCHAR(30))
BEGIN
  DECLARE v_done     INT DEFAULT 0;
  DECLARE v_pid      INT;
  DECLARE v_qty      INT;
  DECLARE v_disc     DECIMAL(12,2);
  DECLARE v_stock    INT;
  DECLARE v_price    DECIMAL(12,2);
  DECLARE v_after    INT;
  DECLARE v_subtotal DECIMAL(14,2) DEFAULT 0;
  DECLARE v_total    DECIMAL(14,2);

  DECLARE cur CURSOR FOR
    SELECT product_id, qty, discount FROM tmp_cart ORDER BY product_id; -- urutan lock konsisten
  DECLARE CONTINUE HANDLER FOR NOT FOUND SET v_done = 1;
  DECLARE EXIT HANDLER FOR SQLEXCEPTION
  BEGIN
    ROLLBACK;
    DROP TEMPORARY TABLE IF EXISTS tmp_cart;
    RESIGNAL;
  END;

  IF p_items IS NULL OR JSON_LENGTH(p_items) = 0 THEN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Keranjang kosong';
  END IF;

  DROP TEMPORARY TABLE IF EXISTS tmp_cart;
  CREATE TEMPORARY TABLE tmp_cart (
    product_id INT NOT NULL, qty INT NOT NULL, discount DECIMAL(12,2) NOT NULL DEFAULT 0);
  INSERT INTO tmp_cart(product_id, qty, discount)
    SELECT j.product_id, SUM(j.qty), SUM(j.discount)
    FROM JSON_TABLE(p_items, '$[*]' COLUMNS (
           product_id INT PATH '$.product_id',
           qty        INT PATH '$.qty',
           discount   DECIMAL(12,2) PATH '$.discount' DEFAULT '0' ON EMPTY)) AS j
    GROUP BY j.product_id;

  START TRANSACTION;

  INSERT INTO sales(invoice_no, user_id, customer_id)
  VALUES (CONCAT('TMP', UNIX_TIMESTAMP(), FLOOR(RAND() * 100000)), p_user_id, p_customer_id);
  SET p_sale_id = LAST_INSERT_ID();
  SET p_invoice = CONCAT('INV-', DATE_FORMAT(NOW(), '%y%m%d'), '-', LPAD(p_sale_id, 6, '0'));

  OPEN cur;
  read_loop: LOOP
    FETCH cur INTO v_pid, v_qty, v_disc;
    IF v_done = 1 THEN LEAVE read_loop; END IF;

    IF v_qty <= 0 THEN
      SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Qty harus lebih dari 0';
    END IF;

    SET v_stock = NULL;
    -- kunci baris produk: kasir lain menunggu sampai transaksi ini selesai
    SELECT stock, price INTO v_stock, v_price
    FROM products WHERE id = v_pid AND is_active = 1 FOR UPDATE;

    IF v_stock IS NULL THEN
      SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Produk tidak ditemukan';
    END IF;
    IF v_stock < v_qty THEN
      SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Stok tidak mencukupi';
    END IF;

    SET v_after = v_stock - v_qty;
    UPDATE products SET stock = v_after, version = version + 1 WHERE id = v_pid;

    INSERT INTO sale_items(sale_id, product_id, qty, price, discount)
    VALUES (p_sale_id, v_pid, v_qty, v_price, v_disc);

    INSERT INTO stock_movements(product_id, move_type, qty_change, stock_after, ref_no)
    VALUES (v_pid, 'SALE', -v_qty, v_after, p_invoice);

    SET v_subtotal = v_subtotal + (v_qty * v_price) - v_disc;
  END LOOP;
  CLOSE cur;

  SET v_total = fn_calc_total(v_subtotal, p_trx_discount);
  IF p_paid < v_total THEN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Pembayaran kurang';
  END IF;

  UPDATE sales
     SET invoice_no = p_invoice, subtotal = v_subtotal, discount = p_trx_discount,
         tax = ROUND(v_subtotal * 0.11, 2), total = v_total,
         paid = p_paid, change_amount = p_paid - v_total
   WHERE id = p_sale_id;

  INSERT INTO audit_logs(user_id, action, detail)
  VALUES (p_user_id, 'CHECKOUT', CONCAT('Invoice ', p_invoice, ' total ', v_total));

  COMMIT;
  DROP TEMPORARY TABLE IF EXISTS tmp_cart;
END$$

-- ---------- SP 2: penerimaan barang dari PO ----------
CREATE PROCEDURE sp_receive_purchase(IN p_purchase_id INT, IN p_user_id INT)
BEGIN
  DECLARE v_done   INT DEFAULT 0;
  DECLARE v_status VARCHAR(10);
  DECLARE v_po_no  VARCHAR(30);
  DECLARE v_pid    INT;
  DECLARE v_qty    INT;
  DECLARE v_cost   DECIMAL(12,2);
  DECLARE v_after  INT;

  DECLARE cur CURSOR FOR
    SELECT product_id, qty, cost FROM purchase_items
    WHERE purchase_id = p_purchase_id ORDER BY product_id;
  DECLARE CONTINUE HANDLER FOR NOT FOUND SET v_done = 1;
  DECLARE EXIT HANDLER FOR SQLEXCEPTION
  BEGIN
    ROLLBACK;
    RESIGNAL;
  END;

  START TRANSACTION;

  SELECT status, po_no INTO v_status, v_po_no
  FROM purchases WHERE id = p_purchase_id FOR UPDATE;

  IF v_status IS NULL THEN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'PO tidak ditemukan';
  END IF;
  IF v_status = 'RECEIVED' THEN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'PO sudah diterima';
  END IF;

  SET v_done = 0;
  OPEN cur;
  read_loop: LOOP
    FETCH cur INTO v_pid, v_qty, v_cost;
    IF v_done = 1 THEN LEAVE read_loop; END IF;

    UPDATE products SET stock = stock + v_qty, cost = v_cost, version = version + 1
    WHERE id = v_pid;
    SELECT stock INTO v_after FROM products WHERE id = v_pid;

    INSERT INTO stock_movements(product_id, move_type, qty_change, stock_after, ref_no)
    VALUES (v_pid, 'PURCHASE', v_qty, v_after, v_po_no);
  END LOOP;
  CLOSE cur;

  UPDATE purchases SET status = 'RECEIVED', received_at = NOW() WHERE id = p_purchase_id;

  INSERT INTO audit_logs(user_id, action, detail)
  VALUES (p_user_id, 'RECEIVE_PO', CONCAT('PO ', v_po_no, ' diterima'));

  COMMIT;
END$$

-- ---------- SP 3: retur penjualan (sebagian item) ----------
-- p_items = JSON: [{"sale_item_id":10,"qty":1}, ...]
CREATE PROCEDURE sp_return_sale(
  IN  p_sale_id INT, IN p_user_id INT, IN p_items JSON, OUT p_return_id INT)
BEGIN
  DECLARE v_done     INT DEFAULT 0;
  DECLARE v_iid      INT;
  DECLARE v_rqty     INT;
  DECLARE v_qty      INT;
  DECLARE v_retd     INT;
  DECLARE v_price    DECIMAL(12,2);
  DECLARE v_disc     DECIMAL(12,2);
  DECLARE v_pid      INT;
  DECLARE v_net      DECIMAL(14,2);
  DECLARE v_after    INT;
  DECLARE v_invoice  VARCHAR(30);
  DECLARE v_old_total DECIMAL(14,2);
  DECLARE v_subtotal DECIMAL(14,2);
  DECLARE v_trxdisc  DECIMAL(14,2);
  DECLARE v_new_total DECIMAL(14,2);
  DECLARE v_net_sum  DECIMAL(14,2) DEFAULT 0;

  DECLARE cur CURSOR FOR SELECT sale_item_id, qty FROM tmp_ret ORDER BY sale_item_id;
  DECLARE CONTINUE HANDLER FOR NOT FOUND SET v_done = 1;
  DECLARE EXIT HANDLER FOR SQLEXCEPTION
  BEGIN
    ROLLBACK;
    DROP TEMPORARY TABLE IF EXISTS tmp_ret;
    RESIGNAL;
  END;

  IF p_items IS NULL OR JSON_LENGTH(p_items) = 0 THEN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Tidak ada item retur';
  END IF;

  DROP TEMPORARY TABLE IF EXISTS tmp_ret;
  CREATE TEMPORARY TABLE tmp_ret (sale_item_id INT NOT NULL, qty INT NOT NULL);
  INSERT INTO tmp_ret(sale_item_id, qty)
    SELECT j.sale_item_id, SUM(j.qty)
    FROM JSON_TABLE(p_items, '$[*]' COLUMNS (
           sale_item_id INT PATH '$.sale_item_id', qty INT PATH '$.qty')) AS j
    GROUP BY j.sale_item_id;

  START TRANSACTION;

  SELECT invoice_no, subtotal, discount, total
    INTO v_invoice, v_subtotal, v_trxdisc, v_old_total
  FROM sales WHERE id = p_sale_id FOR UPDATE;
  IF v_invoice IS NULL THEN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Transaksi tidak ditemukan';
  END IF;

  INSERT INTO sale_returns(sale_id, user_id) VALUES (p_sale_id, p_user_id);
  SET p_return_id = LAST_INSERT_ID();

  OPEN cur;
  read_loop: LOOP
    FETCH cur INTO v_iid, v_rqty;
    IF v_done = 1 THEN LEAVE read_loop; END IF;

    SET v_qty = NULL;
    SELECT qty, returned_qty, price, discount, product_id
      INTO v_qty, v_retd, v_price, v_disc, v_pid
    FROM sale_items WHERE id = v_iid AND sale_id = p_sale_id FOR UPDATE;

    IF v_qty IS NULL THEN
      SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Item tidak ada pada transaksi';
    END IF;
    IF v_rqty <= 0 OR v_rqty > (v_qty - v_retd) THEN
      SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Qty retur melebihi sisa yang bisa diretur';
    END IF;

    -- nilai bersih item yang diretur (harga dikurangi diskon item secara proporsional)
    SET v_net = ROUND((v_price * v_rqty) - (v_disc * v_rqty / v_qty), 2);
    SET v_net_sum = v_net_sum + v_net;

    UPDATE sale_items SET returned_qty = returned_qty + v_rqty WHERE id = v_iid;
    UPDATE products SET stock = stock + v_rqty, version = version + 1 WHERE id = v_pid;
    SELECT stock INTO v_after FROM products WHERE id = v_pid;

    INSERT INTO stock_movements(product_id, move_type, qty_change, stock_after, ref_no)
    VALUES (v_pid, 'RETURN', v_rqty, v_after, v_invoice);

    INSERT INTO sale_return_items(return_id, sale_item_id, qty, refund)
    VALUES (p_return_id, v_iid, v_rqty, v_net);
  END LOOP;
  CLOSE cur;

  -- total transaksi dikoreksi memakai fungsi yang sama dengan checkout
  SET v_subtotal  = v_subtotal - v_net_sum;
  SET v_new_total = fn_calc_total(v_subtotal, v_trxdisc);
  UPDATE sales SET subtotal = v_subtotal, tax = ROUND(v_subtotal * 0.11, 2),
                   total = v_new_total WHERE id = p_sale_id;
  UPDATE sale_returns SET total_refund = v_old_total - v_new_total WHERE id = p_return_id;

  INSERT INTO audit_logs(user_id, action, detail)
  VALUES (p_user_id, 'RETURN', CONCAT('Retur ', v_invoice, ' refund ', v_old_total - v_new_total));

  COMMIT;
  DROP TEMPORARY TABLE IF EXISTS tmp_ret;
END$$

DELIMITER ;

-- ---------- VIEW 1: ringkasan penjualan harian ----------
CREATE VIEW v_sales_daily AS
SELECT DATE(sale_date) AS sale_day,
       COUNT(*)        AS trx_count,
       SUM(total)      AS total_sales
FROM sales
GROUP BY DATE(sale_date);

-- ---------- VIEW 2: produk di bawah stok minimum ----------
CREATE VIEW v_low_stock AS
SELECT p.id, p.barcode, p.name, c.name AS category, p.stock, p.min_stock
FROM products p
JOIN categories c ON c.id = p.category_id
WHERE p.is_active = 1 AND p.stock <= p.min_stock;
