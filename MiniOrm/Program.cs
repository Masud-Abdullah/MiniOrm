using MiniOrm.Data;
using MiniOrm.Models;

var connStr = Environment.GetEnvironmentVariable("MINIORM_CONN")
    ?? "Host=localhost;Port=5432;Username=postgres;Password=postgres;Database=miniorm_db";

using var db = new AppDbContext(connStr);

Console.WriteLine("=== MiniOrm Demo ===\n");

// ─── INSERT ───────────────────────────────────────────────────
Console.WriteLine("--- INSERT ---");

var keyboard = new Product
{
    Name = "Keyboard",
    Price = 89.99m,
    Discount = null,
    InStock = true
};
int keyboardId = db.Products.Insert(keyboard);
Console.WriteLine($"Inserted Product Id={keyboardId}, Discount={keyboard.Discount?.ToString() ?? "NULL"} ✓");

var mouse = new Product
{
    Name = "Mouse",
    Price = 49.99m,
    Discount = 5.00m,
    InStock = true
};
int mouseId = db.Products.Insert(mouse);
Console.WriteLine($"Inserted Product Id={mouseId}, Discount={mouse.Discount} ✓");

// ─── FIND BY ID ───────────────────────────────────────────────
Console.WriteLine("\n--- FIND BY ID ---");
var found = db.Products.FindById(keyboardId);
if (found != null)
    Console.WriteLine($"Found → {found.Name}, Price={found.Price}, Discount={found.Discount?.ToString() ?? "NULL"} ✓");
else
    Console.WriteLine("Not found.");

// ─── GET ALL ──────────────────────────────────────────────────
Console.WriteLine("\n--- GET ALL ---");
var all = db.Products.GetAll();
foreach (var p in all)
    Console.WriteLine($"  Id={p.Id}, Name={p.Name}, Price={p.Price}, Discount={p.Discount?.ToString() ?? "NULL"}, InStock={p.InStock}");

// ─── UPDATE ───────────────────────────────────────────────────
Console.WriteLine("\n--- UPDATE ---");
found!.Price = 79.99m;
found.Discount = 5.00m;
db.Products.Update(found);
var updated = db.Products.FindById(keyboardId);
Console.WriteLine($"Updated → Price={updated!.Price}, Discount={updated.Discount} ✓");

// ─── DELETE ───────────────────────────────────────────────────
Console.WriteLine("\n--- DELETE ---");
db.Products.Delete(keyboardId);
var remaining = db.Products.GetAll();
Console.WriteLine($"Deleted Id={keyboardId} ✓ — {remaining.Count()} product(s) remaining");

// ─── ORDERS ───────────────────────────────────────────────────
Console.WriteLine("\n--- ORDERS ---");
var order = new Order
{
    ProductId = mouseId,
    Quantity = 2,
    TotalPrice = 99.98m,
    OrderedAt = DateTime.UtcNow,
    Note = null
};
int orderId = db.Orders.Insert(order);
Console.WriteLine($"Inserted Order Id={orderId}, Note={order.Note?.ToString() ?? "NULL"} ✓");

var foundOrder = db.Orders.FindById(orderId);
Console.WriteLine($"Found Order → ProductId={foundOrder!.ProductId}, Quantity={foundOrder.Quantity}, Total={foundOrder.TotalPrice}");

Console.WriteLine("\n=== Demo Complete ===");