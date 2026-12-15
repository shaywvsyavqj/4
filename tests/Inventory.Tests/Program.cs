using Inventory;

int passed=0, failed=0;
void Check(string name, bool cond){ if(cond){passed++; Console.WriteLine($"  PASS {name}");} else {failed++; Console.WriteLine($"  FAIL {name}");} }
void Throws<T>(string name, Action a) where T:Exception { try{a(); Check(name,false);}catch(T){Check(name,true);}catch{Check(name,false);} }
int Finish(string suite){ Console.WriteLine($"{suite}: {passed} passed, {failed} failed, {passed+failed} total"); return failed==0?0:1; }

var svc = new InventoryService();
svc.AddProduct("KB-01", "Keyboard", 50m, reorderLevel: 5);
svc.AddProduct("MS-01", "Mouse", 25m, reorderLevel: 10);
Throws<InventoryException>("duplicate SKU rejected", () => svc.AddProduct("kb-01", "Other", 1m));
Throws<InventoryException>("negative price rejected", () => svc.AddProduct("X", "X", -1m));
Throws<InventoryException>("unknown SKU throws", () => svc.Get("NOPE"));

svc.Receive("KB-01", 20);
Check("receive increases on-hand", svc.Get("KB-01").OnHand == 20);
Throws<InventoryException>("receive zero rejected", () => svc.Receive("KB-01", 0));
svc.Issue("KB-01", 5);
Check("issue decreases on-hand", svc.Get("KB-01").OnHand == 15);
Throws<InventoryException>("oversell prevented", () => svc.Issue("KB-01", 16));

svc.Reserve("KB-01", 10);
Check("available = onHand - reserved", svc.Get("KB-01").Available == 5);
Throws<InventoryException>("issue beyond available prevented despite on-hand", () => svc.Issue("KB-01", 6));
Throws<InventoryException>("reserve beyond available prevented", () => svc.Reserve("KB-01", 6));
svc.Release("KB-01", 4);
Check("release frees stock", svc.Get("KB-01").Available == 9);
Throws<InventoryException>("release beyond reserved prevented", () => svc.Release("KB-01", 99));

var adj = svc.Adjust("KB-01", 12, "stock-take: 3 damaged");
Check("adjust sets absolute quantity", svc.Get("KB-01").OnHand == 12);
Check("adjust records delta + reason", adj.Quantity == -3 && adj.Reason.Contains("damaged"));
Throws<InventoryException>("adjust without reason rejected", () => svc.Adjust("KB-01", 10, " "));
Throws<InventoryException>("adjust below reserved rejected", () => svc.Adjust("KB-01", 2, "shrink"));
Check("every change is a movement", svc.Movements.Count == 5);
Check("movement ledger has balance-after", svc.Movements[^1].OnHandAfter == 12);

svc.Receive("MS-01", 8);
Check("low-stock alert fires", svc.LowStock().Any(p => p.Sku == "MS-01"));
Check("inventory value", svc.InventoryValue() == 12 * 50m + 8 * 25m);
Check("report mentions low stock + total", svc.Report().Contains("LOW STOCK") && svc.Report().Contains("800"));

string dir = Path.Combine(Path.GetTempPath(), "inv-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
try
{
    string path = Path.Combine(dir, "inventory.json");
    svc.Save(path);
    Check("atomic save leaves no temp", File.Exists(path) && !File.Exists(path + ".tmp"));
    var loaded = InventoryService.Load(path);
    Check("load round-trips stock + ledger", loaded.Get("KB-01").OnHand == 12 && loaded.Movements.Count == svc.Movements.Count);
    Check("load missing file -> empty", InventoryService.Load(Path.Combine(dir, "none.json")).Products.Count == 0);
}
finally { Directory.Delete(dir, recursive: true); }
return Finish("Inventory tests");
