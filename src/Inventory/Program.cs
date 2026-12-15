using Inventory;
string dbPath = Environment.GetEnvironmentVariable("INVENTORY_DB") ?? "inventory.json";
var svc = InventoryService.Load(dbPath);
if (args.Length == 0 || args[0] == "demo")
{
    var demo = new InventoryService();
    demo.AddProduct("KB-01", "Keyboard", 49.99m, reorderLevel: 5);
    demo.AddProduct("MS-01", "Mouse", 24.50m, reorderLevel: 10);
    demo.Receive("KB-01", 20); demo.Receive("MS-01", 8);
    demo.Reserve("KB-01", 3, "order #1001"); demo.Issue("MS-01", 2);
    Console.WriteLine(demo.Report());
    Console.WriteLine("\nCommands: add <sku> <name> <price> [reorder] | receive|issue|reserve|release <sku> <qty> | adjust <sku> <newQty> <reason> | report | movements");
    return 0;
}
try
{
    switch (args[0].ToLowerInvariant())
    {
        case "add": svc.AddProduct(args[1], args[2], decimal.Parse(args[3]), args.Length > 4 ? int.Parse(args[4]) : 0); break;
        case "receive": svc.Receive(args[1], int.Parse(args[2])); break;
        case "issue": svc.Issue(args[1], int.Parse(args[2])); break;
        case "reserve": svc.Reserve(args[1], int.Parse(args[2])); break;
        case "release": svc.Release(args[1], int.Parse(args[2])); break;
        case "adjust": svc.Adjust(args[1], int.Parse(args[2]), string.Join(' ', args.Skip(3))); break;
        case "report": Console.WriteLine(svc.Report()); return 0;
        case "movements": foreach (var m in svc.Movements)
            Console.WriteLine($"{m.AtUtc:yyyy-MM-dd HH:mm} {m.Sku,-10} {m.Type,-8} {m.Quantity,+5} -> on hand {m.OnHandAfter}  ({m.Reason})"); return 0;
        default: Console.Error.WriteLine($"Unknown command: {args[0]}"); return 1;
    }
    svc.Save(dbPath); Console.WriteLine("OK"); return 0;
}
catch (Exception ex) when (ex is InventoryException or InvalidDataException or FormatException or IndexOutOfRangeException)
{ Console.Error.WriteLine($"Error: {ex.Message}"); return 1; }
