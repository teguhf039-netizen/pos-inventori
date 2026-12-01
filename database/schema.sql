-- =====================================================
-- schema.sql : Sistem POS & Inventori (MySQL 8.x)
-- Normalisasi 3NF, 14 tabel
-- =====================================================
DROP DATABASE IF EXISTS db_pos;
CREATE DATABASE db_pos CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE db_pos;

CREATE TABLE roles (
  id        INT AUTO_INCREMENT PRIMARY KEY,
  name      VARCHAR(30) NOT NULL UNIQUE          -- Admin, Kasir, Gudang
) ENGINE=InnoDB;

CREATE TABLE users (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  username        VARCHAR(50)  NOT NULL UNIQUE,
  password_hash   CHAR(64)     NOT NULL,          -- SHA-256(salt + password), hex
  password_salt   VARCHAR(40)  NOT NULL,          -- salt unik per user (Base64)
  full_name       VARCHAR(100) NOT NULL,
  role_id         INT NOT NULL,
  failed_attempts INT NOT NULL DEFAULT 0,
  locked_until    DATETIME NULL,
  is_active       TINYINT(1) NOT NULL DEFAULT 1,
  created_at      DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  CONSTRAINT fk_users_role FOREIGN KEY (role_id) REFERENCES roles(id),
  CONSTRAINT ck_users_failed CHECK (failed_attempts >= 0)
) ENGINE=InnoDB;

CREATE TABLE categories (
  id    INT AUTO_INCREMENT PRIMARY KEY,
  name  VARCHAR(80) NOT NULL UNIQUE
) ENGINE=InnoDB;

CREATE TABLE suppliers (
  id       INT AUTO_INCREMENT PRIMARY KEY,
  name     VARCHAR(100) NOT NULL,
  phone    VARCHAR(30),
  address  VARCHAR(200),
  INDEX idx_suppliers_name (name)
) ENGINE=InnoDB;

CREATE TABLE customers (
  id       INT AUTO_INCREMENT PRIMARY KEY,
  name     VARCHAR(100) NOT NULL,
  phone    VARCHAR(30),
  INDEX idx_customers_name (name)
) ENGINE=InnoDB;

CREATE TABLE products (
  id           INT AUTO_INCREMENT PRIMARY KEY,
  barcode      VARCHAR(30)  NOT NULL UNIQUE,
  name         VARCHAR(120) NOT NULL,
  category_id  INT NOT NULL,
  supplier_id  INT NULL,
  price        DECIMAL(12,2) NOT NULL,
  cost         DECIMAL(12,2) NOT NULL DEFAULT 0,
  stock        INT NOT NULL DEFAULT 0,
  min_stock    INT NOT NULL DEFAULT 5,
  image_path   VARCHAR(255) NULL,
  version      INT NOT NULL DEFAULT 0,
  is_active    TINYINT(1) NOT NULL DEFAULT 1,
  CONSTRAINT fk_products_cat FOREIGN KEY (category_id) REFERENCES categories(id),
  CONSTRAINT fk_products_sup FOREIGN KEY (supplier_id) REFERENCES suppliers(id),
  CONSTRAINT ck_products_price CHECK (price >= 0),
  CONSTRAINT ck_products_stock CHECK (stock >= 0),
  INDEX idx_products_name (name),
  INDEX idx_products_cat (category_id)
) ENGINE=InnoDB;

CREATE TABLE sales (
  id            INT AUTO_INCREMENT PRIMARY KEY,
  invoice_no    VARCHAR(30) NOT NULL UNIQUE,
  sale_date     DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  user_id       INT NOT NULL,
  customer_id   INT NULL,
  subtotal      DECIMAL(14,2) NOT NULL DEFAULT 0,
  discount      DECIMAL(14,2) NOT NULL DEFAULT 0,
  tax           DECIMAL(14,2) NOT NULL DEFAULT 0,
  total         DECIMAL(14,2) NOT NULL DEFAULT 0,
  paid          DECIMAL(14,2) NOT NULL DEFAULT 0,
  change_amount DECIMAL(14,2) NOT NULL DEFAULT 0,
  CONSTRAINT fk_sales_user FOREIGN KEY (user_id) REFERENCES users(id),
  CONSTRAINT fk_sales_cust FOREIGN KEY (customer_id) REFERENCES customers(id),
  CONSTRAINT ck_sales_paid CHECK (paid >= 0),
  INDEX idx_sales_date (sale_date)
) ENGINE=InnoDB;

CREATE TABLE sale_items (
  id          INT AUTO_INCREMENT PRIMARY KEY,
  sale_id     INT NOT NULL,
  product_id  INT NOT NULL,
  qty         INT NOT NULL,
  price       DECIMAL(12,2) NOT NULL,
  discount    DECIMAL(12,2) NOT NULL DEFAULT 0,     -- diskon per item (nominal)
  returned_qty INT NOT NULL DEFAULT 0,
  CONSTRAINT fk_si_sale FOREIGN KEY (sale_id) REFERENCES sales(id) ON DELETE CASCADE,
  CONSTRAINT fk_si_prod FOREIGN KEY (product_id) REFERENCES products(id),
  CONSTRAINT ck_si_qty CHECK (qty > 0),
  CONSTRAINT ck_si_ret CHECK (returned_qty >= 0 AND returned_qty <= qty),
  INDEX idx_si_sale (sale_id),
  INDEX idx_si_prod (product_id)
) ENGINE=InnoDB;

CREATE TABLE purchases (
  id             INT AUTO_INCREMENT PRIMARY KEY,
  po_no          VARCHAR(30) NOT NULL UNIQUE,
  po_date        DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  supplier_id    INT NOT NULL,
  user_id        INT NOT NULL,
  status         ENUM('ORDERED','RECEIVED') NOT NULL DEFAULT 'ORDERED',
  received_at    DATETIME NULL,
  CONSTRAINT fk_pur_sup  FOREIGN KEY (supplier_id) REFERENCES suppliers(id),
  CONSTRAINT fk_pur_user FOREIGN KEY (user_id) REFERENCES users(id),
  INDEX idx_pur_status (status)
) ENGINE=InnoDB;

CREATE TABLE purchase_items (
  id           INT AUTO_INCREMENT PRIMARY KEY,
  purchase_id  INT NOT NULL,
  product_id   INT NOT NULL,
  qty          INT NOT NULL,
  cost         DECIMAL(12,2) NOT NULL,
  CONSTRAINT fk_pi_pur  FOREIGN KEY (purchase_id) REFERENCES purchases(id) ON DELETE CASCADE,
  CONSTRAINT fk_pi_prod FOREIGN KEY (product_id) REFERENCES products(id),
  CONSTRAINT ck_pi_qty CHECK (qty > 0)
) ENGINE=InnoDB;

CREATE TABLE sale_returns (
  id          INT AUTO_INCREMENT PRIMARY KEY,
  sale_id     INT NOT NULL,
  user_id     INT NOT NULL,
  return_date DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  total_refund DECIMAL(14,2) NOT NULL DEFAULT 0,
  CONSTRAINT fk_sr_sale FOREIGN KEY (sale_id) REFERENCES sales(id),
  CONSTRAINT fk_sr_user FOREIGN KEY (user_id) REFERENCES users(id)
) ENGINE=InnoDB;

CREATE TABLE sale_return_items (
  id             INT AUTO_INCREMENT PRIMARY KEY,
  return_id      INT NOT NULL,
  sale_item_id   INT NOT NULL,
  qty            INT NOT NULL,
  refund         DECIMAL(14,2) NOT NULL,
  CONSTRAINT fk_sri_ret  FOREIGN KEY (return_id) REFERENCES sale_returns(id) ON DELETE CASCADE,
  CONSTRAINT fk_sri_item FOREIGN KEY (sale_item_id) REFERENCES sale_items(id),
  CONSTRAINT ck_sri_qty CHECK (qty > 0)
) ENGINE=InnoDB;

CREATE TABLE stock_movements (
  id           BIGINT AUTO_INCREMENT PRIMARY KEY,
  product_id   INT NOT NULL,
  move_date    DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  move_type    ENUM('SALE','PURCHASE','RETURN','ADJUST') NOT NULL,
  qty_change   INT NOT NULL,                       -- + masuk, - keluar
  stock_after  INT NOT NULL,
  ref_no       VARCHAR(30) NULL,
  CONSTRAINT fk_sm_prod FOREIGN KEY (product_id) REFERENCES products(id),
  INDEX idx_sm_prod_date (product_id, move_date)
) ENGINE=InnoDB;

CREATE TABLE audit_logs (
  id          BIGINT AUTO_INCREMENT PRIMARY KEY,
  log_time    DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  user_id     INT NULL,
  username    VARCHAR(50) NULL,
  action      VARCHAR(50) NOT NULL,
  detail      VARCHAR(500) NULL,
  INDEX idx_audit_time (log_time),
  INDEX idx_audit_action (action)
) ENGINE=InnoDB;
