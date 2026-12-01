using System.Drawing.Printing;
using PosInventori.Core.Models;

namespace PosInventori.App;

static class ReceiptPrinter
{
    public static void Preview(IWin32Window owner, SaleReceipt r)
    {
        var doc = new PrintDocument();
        doc.DefaultPageSettings.PaperSize = new PaperSize("Struk", 300, 800);
        doc.PrintPage += (s, e) =>
        {
            var g = e.Graphics;
            using var f = new Font("Courier New", 8.5f);
            using var fb = new Font("Courier New", 10f, FontStyle.Bold);
            using var fTotal = new Font("Courier New", 8.5f, FontStyle.Bold);
            float y = 10, lh = f.GetHeight(g) + 2;
            void Line(string t, Font ft = null) { g.DrawString(t, ft ?? f, Brushes.Black, 10, y); y += lh; }
            Line("TOKO RETAIL", fb);
            Line(r.Invoice);
            Line(r.Date.ToString("dd/MM/yyyy HH:mm") + "  " + r.Cashier);
            Line(new string('-', 36));
            foreach (var l in r.Lines)
            {
                Line(l.ProductName);
                Line($"  {l.Qty} x {l.Price:N0}".PadRight(22) + (l.Qty * l.Price - l.Discount).ToString("N0").PadLeft(14));
                if (l.Discount > 0) Line("  Diskon item".PadRight(22) + ("-" + l.Discount.ToString("N0")).PadLeft(14));
            }
            Line(new string('-', 36));
            Line("Subtotal".PadRight(22) + r.Subtotal.ToString("N0").PadLeft(14));
            Line("Pajak 11%".PadRight(22) + r.Tax.ToString("N0").PadLeft(14));
            Line("Diskon".PadRight(22) + ("-" + r.Discount.ToString("N0")).PadLeft(14));
            Line("TOTAL".PadRight(22) + r.Total.ToString("N0").PadLeft(14), fTotal);
            Line("Bayar".PadRight(22) + r.Paid.ToString("N0").PadLeft(14));
            Line("Kembali".PadRight(22) + r.Change.ToString("N0").PadLeft(14));
            Line("");
            Line("Terima kasih");
        };
        using var dlg = new PrintPreviewDialog { Document = doc, Width = 480, Height = 720 };
        dlg.ShowDialog(owner);
    }
}
