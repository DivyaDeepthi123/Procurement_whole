# Sample data – Inventory Admin

Values to add, table by table, logged in as the **InventoryAdmin**. Run the steps in order: each step uses ids created by the steps before it.

All requests go to `https://localhost:7223`. Use Swagger at **https://localhost:7223/swagger**, or any client with `Authorization: Bearer <token>`.

The ids below assume the tables are empty, which they were when this file was written. **If an id in a response differs from the one shown here, use the id from the response** in the later steps.

| Step | Table(s) filled | How |
|---|---|---|
| 0 | – | Log in as InventoryAdmin |
| 1 | Categories | `POST /api/categories` ×4 |
| 2 | Suppliers | `POST /api/suppliers` ×5 |
| 3 | Products, ProductSuppliers | `POST /api/products` ×10 |
| 4 | PurchaseOrders, PurchaseOrderItems | `POST /api/purchase-orders` ×5 |
| 5 | InventoryTransactions, Products.AvailableQuantity | Stock in, receive and cancel orders |
| 6 | – | Check the results |

---

## Step 0 – Log in as InventoryAdmin

```
POST https://localhost:7223/api/auth/login
```

```json
{
  "username": "<the InventoryAdmin's username>",
  "password": "<their password>"
}
```

If the response says `"mustChangePassword": true`, call `POST /api/account/change-password` first:

```json
{
  "currentPassword": "<temporary password>",
  "newPassword": "Inventory@123"
}
```

In Swagger the token is saved for you. In another client, copy `data.token` into the `Authorization: Bearer <token>` header.

---

## Step 1 – Categories

```
POST https://localhost:7223/api/categories
```

Send each body separately, in this order, so the ids match the products in step 3. The response is `"Category '…' was created."`, with `data` set to the new CategoryId.

```json
{ "categoryName": "Office Supplies" }
```

```json
{ "categoryName": "IT Equipment" }
```

```json
{ "categoryName": "Furniture" }
```

```json
{ "categoryName": "Cleaning Supplies" }
```

**Expected CategoryIds**

| CategoryId | CategoryName |
|---|---|
| 1 | Office Supplies |
| 2 | IT Equipment |
| 3 | Furniture |
| 4 | Cleaning Supplies |

To check: `GET https://localhost:7223/api/categories`. To rename one: `PUT https://localhost:7223/api/categories/{id}` with the same body.

---

## Step 2 – Suppliers

```
POST https://localhost:7223/api/suppliers
```

Send each body separately. The response is `"Supplier '…' was created."`, with `data` set to the new SupplierId.

**Supplier 1 – stationery**

```json
{
  "supplierName": "Sri Lakshmi Stationers",
  "contactPerson": "Ramesh Gupta",
  "email": "orders@srilakshmistationers.example",
  "phone": "+91 98480 11223",
  "address": "14 Abids Road, Hyderabad 500001"
}
```

**Supplier 2 – IT equipment**

```json
{
  "supplierName": "TechNova Systems",
  "contactPerson": "Kavya Reddy",
  "email": "sales@technova.example",
  "phone": "+91 99890 44556",
  "address": "Plot 22, HITEC City, Hyderabad 500081"
}
```

**Supplier 3 – furniture**

```json
{
  "supplierName": "Comfort Furniture Works",
  "contactPerson": "Imran Khan",
  "email": "contact@comfortfurniture.example",
  "phone": "+91 90100 77889",
  "address": "5 Industrial Estate, Balanagar, Hyderabad 500037"
}
```

**Supplier 4 – cleaning**

```json
{
  "supplierName": "CleanPro Distributors",
  "contactPerson": "Lakshmi Narayana",
  "email": "supply@cleanpro.example",
  "phone": "+91 91234 55667",
  "address": "88 Kukatpally Main Road, Hyderabad 500072"
}
```

**Supplier 5 – general (a second supplier for some products)**

```json
{
  "supplierName": "Global Office Mart",
  "contactPerson": "Anita Desai",
  "email": "b2b@globalofficemart.example",
  "phone": "+91 97000 33445",
  "address": "3rd Floor, Banjara Hills Road No. 1, Hyderabad 500034"
}
```

**Expected SupplierIds:** 1 Sri Lakshmi Stationers, 2 TechNova Systems, 3 Comfort Furniture Works, 4 CleanPro Distributors, 5 Global Office Mart.

---

## Step 3 – Products and their suppliers

```
POST https://localhost:7223/api/products
```

Each product is created with its supplier offers (rows in ProductSuppliers) in one call. Stock starts at 0. The response is `"Product '…' was created."`, with `data` set to the new ProductId.

**Product 1 – A4 Paper Ream** (two suppliers)

```json
{
  "productName": "A4 Paper Ream (500 sheets)",
  "sku": "OFF-A4-500",
  "categoryId": 1,
  "reorderLevel": 20,
  "suppliers": [
    { "supplierId": 1, "supplierPrice": 250.00, "isPreferred": true },
    { "supplierId": 5, "supplierPrice": 265.00, "isPreferred": false }
  ]
}
```

**Product 2 – Blue Ballpoint Pens** (two suppliers)

```json
{
  "productName": "Blue Ballpoint Pens (box of 50)",
  "sku": "OFF-PEN-BLU-50",
  "categoryId": 1,
  "reorderLevel": 10,
  "suppliers": [
    { "supplierId": 1, "supplierPrice": 180.00, "isPreferred": true },
    { "supplierId": 5, "supplierPrice": 175.00, "isPreferred": false }
  ]
}
```

**Product 3 – Stapler**

```json
{
  "productName": "Heavy Duty Stapler",
  "sku": "OFF-STP-01",
  "categoryId": 1,
  "reorderLevel": 5,
  "suppliers": [
    { "supplierId": 1, "supplierPrice": 120.00, "isPreferred": true }
  ]
}
```

**Product 4 – Wireless Mouse** (two suppliers)

```json
{
  "productName": "Wireless Mouse",
  "sku": "IT-MSE-WL",
  "categoryId": 2,
  "reorderLevel": 10,
  "suppliers": [
    { "supplierId": 2, "supplierPrice": 650.00, "isPreferred": true },
    { "supplierId": 5, "supplierPrice": 699.00, "isPreferred": false }
  ]
}
```

**Product 5 – USB Keyboard**

```json
{
  "productName": "USB Keyboard",
  "sku": "IT-KBD-USB",
  "categoryId": 2,
  "reorderLevel": 10,
  "suppliers": [
    { "supplierId": 2, "supplierPrice": 750.00, "isPreferred": true }
  ]
}
```

**Product 6 – Monitor**

```json
{
  "productName": "24-inch LED Monitor",
  "sku": "IT-MON-24",
  "categoryId": 2,
  "reorderLevel": 3,
  "suppliers": [
    { "supplierId": 2, "supplierPrice": 9500.00, "isPreferred": true }
  ]
}
```

**Product 7 – Office Chair**

```json
{
  "productName": "Ergonomic Office Chair",
  "sku": "FUR-CHR-ERG",
  "categoryId": 3,
  "reorderLevel": 2,
  "suppliers": [
    { "supplierId": 3, "supplierPrice": 6500.00, "isPreferred": true }
  ]
}
```

**Product 8 – Office Desk**

```json
{
  "productName": "Office Desk 120 cm",
  "sku": "FUR-DSK-120",
  "categoryId": 3,
  "reorderLevel": 2,
  "suppliers": [
    { "supplierId": 3, "supplierPrice": 8900.00, "isPreferred": true }
  ]
}
```

**Product 9 – Floor Cleaner**

```json
{
  "productName": "Floor Cleaner 5 L",
  "sku": "CLN-FLR-5L",
  "categoryId": 4,
  "reorderLevel": 5,
  "suppliers": [
    { "supplierId": 4, "supplierPrice": 450.00, "isPreferred": true }
  ]
}
```

**Product 10 – Hand Sanitizer** (two suppliers)

```json
{
  "productName": "Hand Sanitizer 500 ml",
  "sku": "CLN-SAN-500",
  "categoryId": 4,
  "reorderLevel": 10,
  "suppliers": [
    { "supplierId": 4, "supplierPrice": 120.00, "isPreferred": true },
    { "supplierId": 5, "supplierPrice": 130.00, "isPreferred": false }
  ]
}
```

**Expected ids** (ProductSupplierIds are assigned in the order above; step 5 uses them):

| ProductId | Product | ProductSupplierId → supplier, price |
|---|---|---|
| 1 | A4 Paper Ream | **1** → Sri Lakshmi 250.00 (preferred) · **2** → Global Office Mart 265.00 |
| 2 | Blue Ballpoint Pens | **3** → Sri Lakshmi 180.00 (preferred) · **4** → Global Office Mart 175.00 |
| 3 | Heavy Duty Stapler | **5** → Sri Lakshmi 120.00 (preferred) |
| 4 | Wireless Mouse | **6** → TechNova 650.00 (preferred) · **7** → Global Office Mart 699.00 |
| 5 | USB Keyboard | **8** → TechNova 750.00 (preferred) |
| 6 | 24-inch LED Monitor | **9** → TechNova 9500.00 (preferred) |
| 7 | Ergonomic Office Chair | **10** → Comfort Furniture 6500.00 (preferred) |
| 8 | Office Desk 120 cm | **11** → Comfort Furniture 8900.00 (preferred) |
| 9 | Floor Cleaner 5 L | **12** → CleanPro 450.00 (preferred) |
| 10 | Hand Sanitizer 500 ml | **13** → CleanPro 120.00 (preferred) · **14** → Global Office Mart 130.00 |

To check the ProductSupplierIds, call `GET /api/products/{id}` and look at `suppliers[].productSupplierId`.

---

## Step 4 – Purchase orders

```
POST https://localhost:7223/api/purchase-orders
```

Each order goes to one supplier and may only include products that supplier offers. The price is copied from the offer and locked. The response is `"Purchase order PO-2026-000N was placed with … Total: …"`, with `data` set to the new PurchaseOrderId.

The Heavy Duty Stapler is left off on purpose: its stock stays at 0, so it shows up in the reorder list and the suggestions in step 6.

**PO 1 – Sri Lakshmi Stationers** (expected total 16,100.00)

```json
{
  "supplierId": 1,
  "items": [
    { "productId": 1, "quantityOrdered": 50 },
    { "productId": 2, "quantityOrdered": 20 }
  ]
}
```

**PO 2 – TechNova Systems** (expected total 71,750.00)

```json
{
  "supplierId": 2,
  "items": [
    { "productId": 4, "quantityOrdered": 20 },
    { "productId": 5, "quantityOrdered": 15 },
    { "productId": 6, "quantityOrdered": 5 }
  ]
}
```

**PO 3 – Comfort Furniture Works** (expected total 52,700.00)

```json
{
  "supplierId": 3,
  "items": [
    { "productId": 7, "quantityOrdered": 4 },
    { "productId": 8, "quantityOrdered": 3 }
  ]
}
```

**PO 4 – CleanPro Distributors** (expected total 7,500.00)

```json
{
  "supplierId": 4,
  "items": [
    { "productId": 9, "quantityOrdered": 10 },
    { "productId": 10, "quantityOrdered": 25 }
  ]
}
```

**PO 5 – Global Office Mart** (expected total 1,750.00; it gets cancelled in step 5)

```json
{
  "supplierId": 5,
  "items": [
    { "productId": 2, "quantityOrdered": 10 }
  ]
}
```

**Optional: update an order before it is received.** This changes PO 2's mouse quantity from 20 to 25, which makes the new total 75,000.00. Send the full list of lines.

```
PUT https://localhost:7223/api/purchase-orders/2
```

```json
{
  "items": [
    { "productId": 4, "quantityOrdered": 25 },
    { "productId": 5, "quantityOrdered": 15 },
    { "productId": 6, "quantityOrdered": 5 }
  ]
}
```

If you send this update, the mouse stock in step 6 will be 25 instead of 20.

---

## Step 5 – Receive stock (InventoryTransactions)

### 5a. Receive whole orders

No body. Everything still due goes into stock, one StockIn transaction is written per line, and the order becomes `Fulfilled`.

```
POST https://localhost:7223/api/purchase-orders/1/receive
POST https://localhost:7223/api/purchase-orders/2/receive
POST https://localhost:7223/api/purchase-orders/3/receive
```

The response is `"Purchase order PO-2026-0001 was received: 70 unit(s) added to stock."`. PO 2 adds 40 units (45 if you sent the update) and PO 3 adds 7.

### 5b. Part delivery: stock in by supplier offer

CleanPro delivers 4 of the 10 floor cleaners first. `12` is the ProductSupplierId of Floor Cleaner from CleanPro.

```
POST https://localhost:7223/api/stock/offers/12/stock-in
```

```json
{
  "purchaseOrderId": 4,
  "quantity": 4,
  "remarks": "First part of the CleanPro delivery"
}
```

The response is `"4 unit(s) of 'Floor Cleaner 5 L' received. Stock is now 4."`.

Then receive the rest of PO 4: the other 6 floor cleaners and the 25 sanitizers.

```
POST https://localhost:7223/api/purchase-orders/4/receive
```

The response is `"Purchase order PO-2026-0004 was received: 31 unit(s) added to stock."`.

### 5c. Cancel an order

```
POST https://localhost:7223/api/purchase-orders/5/cancel
```

The response is `"Purchase order PO-2026-0005 was cancelled."`. No stock is added.

---

## Step 6 – Check the results

**Products and stock**

```
GET https://localhost:7223/api/products
```

| Product | availableQuantity | reorderLevel |
|---|---|---|
| A4 Paper Ream | 50 | 20 |
| Blue Ballpoint Pens | 20 | 10 |
| Heavy Duty Stapler | **0** | 5 |
| Wireless Mouse | 20 (25 if updated) | 10 |
| USB Keyboard | 15 | 10 |
| 24-inch LED Monitor | 5 | 3 |
| Ergonomic Office Chair | 4 | 2 |
| Office Desk 120 cm | 3 | 2 |
| Floor Cleaner 5 L | 10 | 5 |
| Hand Sanitizer 500 ml | 25 | 10 |

**Purchase orders**

```
GET https://localhost:7223/api/purchase-orders
```

PO-2026-0001 to 0004 should be `Fulfilled`, and PO-2026-0005 `Cancelled`.

**Stock transactions**

```
GET https://localhost:7223/api/stock/transactions
```

You should see 10 `StockIn` rows: 2 from PO 1, 3 from PO 2, 2 from PO 3, and 3 from PO 4 (the stock-in of 4, then 6 + 25 from the receive).

**Reorder list and suggestions**

```
GET https://localhost:7223/api/stock/reorder-list
GET https://localhost:7223/api/purchase-orders/reorder-suggestions
```

Only the Heavy Duty Stapler should appear (stock 0, reorder level 5), from Sri Lakshmi Stationers. The suggested quantity is 5 × 2 − 0 = **10**.

**Catalog** (what employees will see)

```
GET https://localhost:7223/api/products/catalog
```

It has 14 offers. The stapler shows `"inStock": false`; all the others show `true`.

---

## If a step fails

| Message | Cause |
|---|---|
| `Category 1 does not exist.` | The categories from step 1 haven't been added. |
| `Another category is already named '…'` | That category already exists. Skip it. |
| `Another supplier is already named '…'` / `Another product is already named '…'` / `Product code '…' is already used…` | That row already exists: it was added earlier. Skip it, or change the name or SKU. |
| `… doesn't supply '…'. Add the product to this supplier first.` | The order's supplierId and productId don't match the offers in step 3. |
| `… is Fulfilled; only Ordered orders can be received.` | That order was already received. |
| 403 "Your role is not allowed…" | You're not logged in as the InventoryAdmin. |
| 403 "You must change your temporary password…" | Do the change-password call in step 0. |
