using System.Text.Json;
namespace Inventory;
public enum MovementType { Receive, Issue, Adjust, Reserve, Release }
public sealed class Product
{
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public int ReorderLevel { get; set; }
    public int OnHand { get; set; }
    public int Reserved { get; set; }
    public int Available => OnHand - Reserved;
}
public sealed record Movement(Guid Id, string Sku, MovementType Type, int Quantity, int OnHandAfter, string Reason, DateTime AtUtc);
public sealed class InventoryException(string message) : Exception(message);

/// <summary>Stock changes only through recorded movements — never silent edits.</summary>
public sealed class InventoryService
{
    private readonly Dictionary<string, Product> _products = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Movement> _movements = new();
    public IReadOnlyList<Product> Products => _products.Values.OrderBy(p => p.Sku).ToList();
    public IReadOnlyList<Movement> Movements => _movements;

    public Product AddProduct(string sku, string name, decimal unitPrice, int reorderLevel = 0)
    {
        if (string.IsNullOrWhiteSpace(sku)) throw new InventoryException("SKU is required.");
        if (string.IsNullOrWhiteSpace(name)) throw new InventoryException("Name is required.");
        if (unitPrice < 0) throw new InventoryException("Unit price cannot be negative.");
        if (_products.ContainsKey(sku)) throw new InventoryException($"Duplicate SKU: '{sku}'.");
        var p = new Product { Sku = sku.Trim(), Name = name.Trim(), UnitPrice = unitPrice, ReorderLevel = reorderLevel };
        _products[p.Sku] = p; return p;
    }
    public Product Get(string sku) => _products.TryGetValue(sku, out var p) ? p
        : throw new InventoryException($"Unknown SKU: '{sku}'.");

    private Movement Record(Product p, MovementType type, int qty, string reason)
    { var m = new Movement(Guid.NewGuid(), p.Sku, type, qty, p.OnHand, reason, DateTime.UtcNow);
      _movements.Add(m); return m; }
    private static void RequirePositive(int qty, string op)
    { if (qty <= 0) throw new InventoryException($"{op} quantity must be positive, got {qty}."); }

    public Movement Receive(string sku, int qty, string reason = "receipt")
    { RequirePositive(qty, "Receive"); var p = Get(sku); p.OnHand += qty; return Record(p, MovementType.Receive, qty, reason); }

    public Movement Issue(string sku, int qty, string reason = "sale")
    { RequirePositive(qty, "Issue"); var p = Get(sku);
      if (qty > p.Available) throw new InventoryException(
          $"Cannot issue {qty} of '{sku}': only {p.Available} available ({p.OnHand} on hand, {p.Reserved} reserved).");
      p.OnHand -= qty; return Record(p, MovementType.Issue, -qty, reason); }

    public Movement Reserve(string sku, int qty, string reason = "reservation")
    { RequirePositive(qty, "Reserve"); var p = Get(sku);
      if (qty > p.Available) throw new InventoryException($"Cannot reserve {qty} of '{sku}': only {p.Available} available.");
      p.Reserved += qty; return Record(p, MovementType.Reserve, qty, reason); }

    public Movement Release(string sku, int qty, string reason = "release")
    { RequirePositive(qty, "Release"); var p = Get(sku);
      if (qty > p.Reserved) throw new InventoryException($"Cannot release {qty} of '{sku}': only {p.Reserved} reserved.");
      p.Reserved -= qty; return Record(p, MovementType.Release, -qty, reason); }

    /// <summary>Stock-take adjustment to an absolute quantity; reason is mandatory and the delta is recorded.</summary>
    public Movement Adjust(string sku, int newOnHand, string reason)
    { if (string.IsNullOrWhiteSpace(reason)) throw new InventoryException("Adjustment requires a reason.");
      if (newOnHand < 0) throw new InventoryException("On-hand cannot be negative.");
      var p = Get(sku);
      if (newOnHand < p.Reserved) throw new InventoryException($"Cannot adjust '{sku}' to {newOnHand}: {p.Reserved} are reserved.");
      int delta = newOnHand - p.OnHand; p.OnHand = newOnHand;
      return Record(p, MovementType.Adjust, delta, reason); }

    public IReadOnlyList<Product> LowStock() => Products.Where(p => p.Available <= p.ReorderLevel).ToList();
    public decimal InventoryValue() => Products.Sum(p => p.OnHand * p.UnitPrice);
    public string Report()
    {
        var lines = new List<string> { "SKU        Name                 OnHand Reserved Available  UnitPrice      Value" };
        foreach (var p in Products)
            lines.Add($"{p.Sku,-10} {p.Name,-20} {p.OnHand,6} {p.Reserved,8} {p.Available,9} {p.UnitPrice,10:F2} {p.OnHand * p.UnitPrice,10:F2}" +
                      (p.Available <= p.ReorderLevel ? "  <-- LOW STOCK" : ""));
        lines.Add($"Total inventory value: {InventoryValue():F2}   Movements recorded: {_movements.Count}");
        return string.Join('\n', lines);
    }

    private sealed record State(List<Product> Products, List<Movement> Movements);
    public void Save(string path)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(new State(Products.ToList(), _movements),
            new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, path, overwrite: true); // atomic replace
    }
    public static InventoryService Load(string path)
    {
        var svc = new InventoryService();
        if (!File.Exists(path)) return svc;
        var state = JsonSerializer.Deserialize<State>(File.ReadAllText(path))
            ?? throw new InvalidDataException($"Corrupt inventory file: {path}");
        foreach (var p in state.Products) svc._products[p.Sku] = p;
        svc._movements.AddRange(state.Movements);
        return svc;
    }
}
