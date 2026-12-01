namespace PosInventori.Core.Models;

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Kasir = "Kasir";
    public const string Gudang = "Gudang";
}

public class User
{
    public int Id { get; set; }
    public string Username { get; set; }
    public string PasswordHash { get; set; }
    public string PasswordSalt { get; set; }
    public string FullName { get; set; }
    public string Role { get; set; }
    public int FailedAttempts { get; set; }
    public DateTime? LockedUntil { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Category { public int Id { get; set; } public string Name { get; set; } public override string ToString() => Name; }

public class Supplier
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Phone { get; set; }
    public string Address { get; set; }
    public override string ToString() => Name;
}

public class Product
{
    public int Id { get; set; }
    public string Barcode { get; set; }
    public string Name { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; }
    public int? SupplierId { get; set; }
    public decimal Price { get; set; }
    public decimal Cost { get; set; }
    public int Stock { get; set; }
    public int MinStock { get; set; } = 5;
    public string ImagePath { get; set; }
    public int Version { get; set; }
}

public class CartItem
{
    public int ProductId { get; set; }
    public string Barcode { get; set; }
    public string Name { get; set; }
    public decimal Price { get; set; }
    public int Qty { get; set; }
    public decimal Discount { get; set; }          // diskon per item (nominal)
    public decimal LineTotal => Price * Qty - Discount;
}

public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(Total / (double)PageSize);
}

public class ReceiptLine
{
    public int SaleItemId { get; set; }
    public string ProductName { get; set; }
    public int Qty { get; set; }
    public decimal Price { get; set; }
    public decimal Discount { get; set; }
    public int ReturnedQty { get; set; }
}

public class SaleReceipt
{
    public int SaleId { get; set; }
    public string Invoice { get; set; }
    public DateTime Date { get; set; }
    public string Cashier { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public decimal Change { get; set; }
    public List<ReceiptLine> Lines { get; set; } = new();
}

public class PurchaseItemInput { public int ProductId { get; set; } public int Qty { get; set; } public decimal Cost { get; set; } }
public class ReturnItemInput { public int SaleItemId { get; set; } public int Qty { get; set; } }

public class LoginResult
{
    public bool Success { get; set; }
    public string Message { get; set; }
    public User User { get; set; }
}
