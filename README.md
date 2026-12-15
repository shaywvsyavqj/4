# 04 — Basic Inventory System / نظام مخزون أساسي

**المشكلة:** تتبع مخزون بلا تعديل صامت: كل تغيير حركة مسجلة بسببها، وبلا بيع زائد حتى مع الحجوزات.
**Problem:** Track stock with no silent edits — every change is a recorded movement — and no overselling, even with reservations.

## التشغيل / Run
```bash
dotnet run --project src/Inventory                 # عرض تجريبي + تقرير
dotnet run --project src/Inventory -- add KB-01 Keyboard 49.99 5
dotnet run --project src/Inventory -- receive KB-01 20
dotnet run --project src/Inventory -- reserve KB-01 3
dotnet run --project src/Inventory -- issue KB-01 2
dotnet run --project src/Inventory -- adjust KB-01 12 "stock-take"
dotnet run --project src/Inventory -- report
dotnet run --project src/Inventory -- movements
```
ملف البيانات `inventory.json` (أو `INVENTORY_DB`).

## الاختبار / Test
```bash
dotnet run --project tests/Inventory.Tests
```

## البنية / Structure
- `src/Inventory/InventoryService.cs` — المنتجات، الحركات، الحجز، التنبيهات، القيمة، الحفظ الذري.
- `src/Inventory/Program.cs` — CLI رقيق. `tests/` — Harness بلا حزم خارجية.

## قرارات / Decisions
- **سجل حركات (ledger) لا تعديل صامت:** استلام/صرف/تعديل/حجز/تحرير، كلٌّ بكمية موقعة ورصيد بعدها وسبب ووقت.
- `Available = OnHand - Reserved`؛ الصرف والحجز يُفحصان ضد المتاح لا الموجود، فلا بيع زائد.
- التعديل (جرد) لقيمة مطلقة ويتطلب سبباً إلزامياً ويُسجل فرقاً؛ لا ينزل تحت المحجوز.
- تنبيه حد أدنى عند `Available <= ReorderLevel`؛ قيمة المخزون `Σ OnHand × UnitPrice`؛ حفظ JSON ذري.
