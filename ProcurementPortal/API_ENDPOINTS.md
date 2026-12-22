# Procurement Portal – API endpoints

Every endpoint of the JSON API in `Procurement.Web`, with the full URL, who may call it, a request body to copy, and a sample response.

The sample ids and values (supplier 1, product 1, `PO-2026-0001`, and so on) belong to one example run. Your own ids and dates will differ.

---

## 0. Before you start

**Host:** `https://localhost:7223`. This is the `https` profile in `Procurement.Web/Properties/launchSettings.json`. The `http` profile uses `http://localhost:5226`.

**Login first.** Call [1.1 Login](#11-any--login) and copy `data.token`. Send it on every other request:

```
Authorization: Bearer <paste token here>
Content-Type: application/json
```

**Each role has its own login.** Log in again as another user to test that role's endpoints.

| Role | Can use |
|---|---|
| Any logged-in user | Account, product catalog |
| SystemAdmin | Users, all purchase requests (read only) |
| InventoryAdmin | Categories, suppliers, products, stock, purchase orders, deliveries |
| Manager | Their team (users), approvals |
| Employee | Their own purchase requests |

**New users must change their password first.** A new user, including the seed SystemAdmin, logs in with `mustChangePassword: true`. Until they call [2.3 Change password](#23-any--change-password) and use the new token, every other endpoint returns 403.

**Suggested test order:**

1. Log in as InventoryAdmin.
2. Create a supplier, then a product (with that supplier), then a purchase order. Receive the order.
3. Log in as Employee. Check the catalog, then create a request.
4. Log in as Manager and approve the request.
5. Log in as InventoryAdmin and deliver it.

### Response formats

**Success**: status 200, or 201 for a create.

```json
{
  "message": "Short text you can show to the user.",
  "data": { }
}
```

`data` is an object, a list, a new id (number) or `null`, depending on the endpoint.

**Error**: status 400, 401, 403, 404, 409 or 500, always in this shape:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "detail": "Purchase order PO-2026-0001 is Fulfilled and can't be cancelled.",
  "instance": "/api/purchase-orders/1/cancel",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"
}
```

**Validation error**: status 400, when a body field is missing or invalid.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "Email": [ "The Email field is not a valid e-mail address." ]
  },
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-9c2b2e1f6a0d4b11-01"
}
```

| Status | Meaning |
|---|---|
| 400 | Invalid input: a required field is missing, the value is out of range, or the start date is after the end date |
| 401 | Not logged in, wrong username or password, account deactivated, or token expired |
| 403 | Logged in, but your role isn't allowed, or you must change your password first |
| 404 | The record in the URL doesn't exist, or isn't yours to see |
| 409 | The current state doesn't allow it: wrong status, duplicate name, not enough stock, or someone else changed it a moment ago |
| 500 | Unexpected error. Quote the `traceId` to whoever checks the server log |

---

## 1. Auth

### 1.1 Any – Login

```
POST https://localhost:7223/api/auth/login
```

No token needed. `username` can also be the email address.

**Request**

```json
{
  "username": "sadmin",
  "password": "YourPassword@1"
}
```

**Response 200**

```json
{
  "message": "Logged in. You must change your temporary password (POST /api/account/change-password) before using the other endpoints.",
  "data": {
    "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
    "expiresAtUtc": "2026-12-15T11:30:00Z",
    "mustChangePassword": true,
    "userId": 1,
    "username": "sadmin",
    "role": "SystemAdmin"
  }
}
```

When `mustChangePassword` is `false`, the message is just `"Logged in."`.

**Errors**

- 401 `"Invalid username or password."`
- 401 `"Your account has been deactivated. Please contact the system administrator."`

---

## 2. Account (any logged-in user)

### 2.1 Any – Get my profile

```
GET https://localhost:7223/api/account/profile
```

**Response 200**

```json
{
  "message": "Your profile.",
  "data": {
    "userId": 5,
    "firstName": "Anil",
    "lastName": "Sharma",
    "fullName": "Anil Sharma",
    "username": "asharma",
    "email": "anil.sharma@example.com",
    "roleId": 4,
    "roleName": "Employee",
    "managerId": 3,
    "managerName": "Ravi Kumar",
    "isActive": true,
    "mustChangePassword": false,
    "createdAt": "2026-12-12T09:15:00",
    "updatedAt": null
  }
}
```

### 2.2 Any – Update my profile

```
PUT https://localhost:7223/api/account/profile
```

**Request**

```json
{
  "firstName": "Anil",
  "lastName": "Sharma",
  "email": "anil.k.sharma@example.com"
}
```

**Response 200**: `"message": "Your profile was updated."`, and `data` is the updated profile, in the same shape as 2.1.

**Errors**

- 409 `"A user with the email 'anil.k.sharma@example.com' already exists."`

### 2.3 Any – Change password

```
POST https://localhost:7223/api/account/change-password
```

This works even while `mustChangePassword` is true. The new password needs at least 8 characters, with an upper-case letter, a lower-case letter, a digit and a symbol.

**Request**

```json
{
  "currentPassword": "TempPass@12",
  "newPassword": "NewPass@123"
}
```

**Response 200**: use the new token from now on.

```json
{
  "message": "Your password was changed. Use the new token from now on.",
  "data": {
    "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
    "expiresAtUtc": "2026-12-15T11:45:00Z",
    "mustChangePassword": false,
    "userId": 1,
    "username": "sadmin",
    "role": "SystemAdmin"
  }
}
```

**Errors**

- 400 `"Your current password is incorrect."`
- 400 `"The new password must contain an upper-case letter, a lower-case letter, a digit and a symbol."`

---

## 3. Users

### 3.1 SystemAdmin – Create user

```
POST https://localhost:7223/api/users
```

- `roleId`: `2` InventoryAdmin, `3` Manager, `4` Employee.
- `managerId` is required for an Employee, and must be an active Manager. It is ignored for other roles.

**Request**

```json
{
  "firstName": "Anil",
  "lastName": "Sharma",
  "email": "anil.sharma@example.com",
  "roleId": 4,
  "managerId": 3
}
```

**Response 201**: the temporary password is shown only this once.

```json
{
  "message": "User Anil Sharma was created. Give them the username and temporary password.",
  "data": {
    "userId": 5,
    "firstName": "Anil",
    "lastName": "Sharma",
    "fullName": "Anil Sharma",
    "username": "asharma",
    "email": "anil.sharma@example.com",
    "roleId": 4,
    "roleName": "Employee",
    "managerId": 3,
    "managerName": "Ravi Kumar",
    "isActive": true,
    "mustChangePassword": true,
    "createdAt": "2026-12-15T10:30:00",
    "updatedAt": null,
    "temporaryPassword": "Xk7#mPq2Rt"
  }
}
```

**Errors**

- 409 `"An employee must have a manager."`
- 409 `"A user with the email '...' already exists."`

### 3.2 SystemAdmin – List users

```
GET https://localhost:7223/api/users
GET https://localhost:7223/api/users?search=sharma&roleId=4&isActive=true
```

All filters are optional. `search` matches the name, username or email.

**Response 200**: `data` is a list of users, each in the same shape as 2.1.

```json
{
  "message": "2 user(s).",
  "data": [
    { "userId": 5, "fullName": "Anil Sharma", "username": "asharma", "roleName": "Employee", "isActive": true, "...": "..." },
    { "userId": 6, "fullName": "Priya Nair", "username": "pnair", "roleName": "Employee", "isActive": true, "...": "..." }
  ]
}
```

### 3.3 SystemAdmin – Get user

```
GET https://localhost:7223/api/users/5
```

**Response 200**: `"message": "User details."`, and `data` is one user (shape as 2.1).

**Errors**

- 404 `"User 5 was not found."`

### 3.4 SystemAdmin – Update user

```
PUT https://localhost:7223/api/users/5
```

**Request**

```json
{
  "firstName": "Anil",
  "lastName": "Sharma",
  "email": "anil.sharma@example.com",
  "roleId": 4,
  "managerId": 3
}
```

**Response 200**: `"message": "User Anil Sharma was updated."`, and `data` is the updated user (shape as 2.1).

**Errors**

- 409 `"The SystemAdmin's role can't be changed."`
- 409 `"... still has active employees. Reassign them to another manager first."`

### 3.5 SystemAdmin or Manager – Deactivate user

```
PATCH https://localhost:7223/api/users/5/deactivate
```

No body. A Manager can only deactivate their own employees.

**Response 200**

```json
{ "message": "User 5 is deactivated.", "data": null }
```

**Errors**

- 409 `"You can't deactivate yourself."`
- 409 `"A SystemAdmin can't be deactivated."`
- 403 `"You are not allowed to deactivate this user."`

### 3.6 SystemAdmin or Manager – Reactivate user

```
PATCH https://localhost:7223/api/users/5/reactivate
```

No body.

**Response 200**

```json
{ "message": "User 5 is active.", "data": null }
```

**Errors**

- 409 `"Anil Sharma's manager is not an active Manager. Assign an active manager first."`

### 3.7 Manager – My team

```
GET https://localhost:7223/api/users/my-team
```

**Response 200**: `"message": "3 team member(s)."`, and `data` is a list of users (shape as 2.1).

### 3.8 Manager – Update team member

```
PUT https://localhost:7223/api/users/my-team/5
```

**Request**

```json
{
  "firstName": "Anil",
  "lastName": "Sharma",
  "email": "anil.sharma@example.com"
}
```

**Response 200**: `"message": "Anil Sharma was updated."`, and `data` is the updated user.

**Errors**

- 403 `"You can only edit employees in your own team."`

---

## 3a. Categories (InventoryAdmin)

There is no delete: rows are never deleted. A category is deactivated instead (see 3a.5).

### 3a.1 InventoryAdmin – Create category

```
POST https://localhost:7223/api/categories
```

**Request**

```json
{ "categoryName": "Office Supplies" }
```

**Response 201**: `data` is the new CategoryId.

```json
{ "message": "Category 'Office Supplies' was created.", "data": 1 }
```

**Errors**

- 400 `"The CategoryName field is required."`, or the name is longer than 100 characters.
- 409 `"Another category is already named 'Office Supplies'."` Capitals and extra spaces are ignored when comparing.

### 3a.2 InventoryAdmin – List categories

```
GET https://localhost:7223/api/categories
GET https://localhost:7223/api/categories?search=office
```

**Response 200**: sorted by name.

```json
{
  "message": "2 category(ies).",
  "data": [
    { "categoryId": 2, "categoryName": "IT Equipment", "productCount": 3 },
    { "categoryId": 1, "categoryName": "Office Supplies", "productCount": 3 }
  ]
}
```

### 3a.3 InventoryAdmin – Get category

```
GET https://localhost:7223/api/categories/1
```

**Response 200**

```json
{
  "message": "Category details.",
  "data": { "categoryId": 1, "categoryName": "Office Supplies", "productCount": 3 }
}
```

**Errors**

- 404 `"Category 1 was not found."`

### 3a.4 InventoryAdmin – Rename category

```
PUT https://localhost:7223/api/categories/1
```

**Request**

```json
{ "categoryName": "Stationery & Office Supplies" }
```

**Response 200**

```json
{ "message": "Category 'Office Supplies' was renamed to 'Stationery & Office Supplies'.", "data": null }
```

If the name didn't change, the message is `"No changes were made to 'Office Supplies'."`.

**Errors**

- 404 `"Category 1 was not found."`
- 409 `"Another category is already named '…'."`

### 3a.5 InventoryAdmin – Deactivate category

```
PATCH https://localhost:7223/api/categories/1/deactivate
```

No body. Products already in the category keep it, but it can't be chosen for a product any more.

**Response 200**

```json
{ "message": "Category 'Office Supplies' was deactivated. Its products keep it, but it can't be chosen for products any more.", "data": null }
```

If it is already inactive, the message is `"'Office Supplies' is already inactive."`.

**Errors**

- 404 `"Category 1 was not found."`

### 3a.6 InventoryAdmin – Reactivate category

```
PATCH https://localhost:7223/api/categories/1/reactivate
```

No body.

**Response 200**

```json
{ "message": "Category 'Office Supplies' was reactivated.", "data": null }
```

If it is already active, the message is `"'Office Supplies' is already active."`.

**Errors**

- 404 `"Category 1 was not found."`

---

## 4. Suppliers (InventoryAdmin)

### 4.1 InventoryAdmin – Create supplier

```
POST https://localhost:7223/api/suppliers
```

Only `supplierName` is required.

**Request**

```json
{
  "supplierName": "ABC Traders",
  "contactPerson": "Suresh Rao",
  "email": "sales@abctraders.example",
  "phone": "+91 98765 43210",
  "address": "12 Market Road, Hyderabad"
}
```

**Response 201**: `data` is the new SupplierId.

```json
{ "message": "Supplier 'ABC Traders' was created.", "data": 1 }
```

**Errors**

- 409 `"Another supplier is already named 'ABC Traders'."`

### 4.2 InventoryAdmin – List suppliers

```
GET https://localhost:7223/api/suppliers
GET https://localhost:7223/api/suppliers?search=abc&isActive=true
```

**Response 200**

```json
{
  "message": "1 supplier(s).",
  "data": [
    {
      "supplierId": 1,
      "supplierName": "ABC Traders",
      "contactPerson": "Suresh Rao",
      "email": "sales@abctraders.example",
      "phone": "+91 98765 43210",
      "isActive": true
    }
  ]
}
```

### 4.3 InventoryAdmin – Get supplier

```
GET https://localhost:7223/api/suppliers/1
```

**Response 200**

```json
{
  "message": "Supplier details.",
  "data": {
    "supplierId": 1,
    "supplierName": "ABC Traders",
    "contactPerson": "Suresh Rao",
    "email": "sales@abctraders.example",
    "phone": "+91 98765 43210",
    "isActive": true,
    "address": "12 Market Road, Hyderabad",
    "createdAt": "2026-12-15T10:00:00",
    "products": [
      {
        "productSupplierId": 1,
        "productId": 1,
        "productName": "Steel Pipe 2 inch",
        "sku": "SP-2IN",
        "productIsActive": true,
        "supplierPrice": 120.50,
        "isPreferred": true,
        "isActive": true
      }
    ]
  }
}
```

**Errors**

- 404 `"Supplier 1 was not found."`

### 4.4 InventoryAdmin – Update supplier

```
PUT https://localhost:7223/api/suppliers/1
```

**Request**

```json
{
  "supplierName": "ABC Traders",
  "contactPerson": "Suresh Rao",
  "email": "sales@abctraders.example",
  "phone": "+91 90000 11111",
  "address": "12 Market Road, Hyderabad"
}
```

**Response 200**

```json
{ "message": "Supplier 'ABC Traders' was updated.", "data": null }
```

If nothing changed, the message is `"No changes were made to 'ABC Traders'."`.

### 4.5 InventoryAdmin – Deactivate supplier

```
PATCH https://localhost:7223/api/suppliers/1/deactivate
```

No body.

**Response 200**

```json
{ "message": "'ABC Traders' was deactivated.", "data": null }
```

### 4.6 InventoryAdmin – Reactivate supplier

```
PATCH https://localhost:7223/api/suppliers/1/reactivate
```

No body.

**Response 200**

```json
{ "message": "'ABC Traders' was reactivated.", "data": null }
```

---

## 5. Products

### 5.1 InventoryAdmin – Create product

```
POST https://localhost:7223/api/products
```

- `categoryId` must be an existing category.
- Stock starts at 0.
- At most one supplier can be preferred.

**Request**

```json
{
  "productName": "Steel Pipe 2 inch",
  "sku": "SP-2IN",
  "categoryId": 1,
  "reorderLevel": 10,
  "suppliers": [
    { "supplierId": 1, "supplierPrice": 120.50, "isPreferred": true }
  ]
}
```

**Response 201**: `data` is the new ProductId.

```json
{ "message": "Product 'Steel Pipe 2 inch' was created.", "data": 1 }
```

**Errors**

- 400 `"Category 1 does not exist."`
- 409 `"Product code 'SP-2IN' is already used by another product."`

### 5.2 InventoryAdmin – List products

```
GET https://localhost:7223/api/products
GET https://localhost:7223/api/products?search=pipe&isActive=true
```

**Response 200**

```json
{
  "message": "1 product(s).",
  "data": [
    {
      "productId": 1,
      "productName": "Steel Pipe 2 inch",
      "sku": "SP-2IN",
      "categoryName": "Plumbing",
      "availableQuantity": 0,
      "reorderLevel": 10,
      "isActive": true
    }
  ]
}
```

### 5.3 InventoryAdmin – Get product

```
GET https://localhost:7223/api/products/1
```

**Response 200**

```json
{
  "message": "Product details.",
  "data": {
    "productId": 1,
    "productName": "Steel Pipe 2 inch",
    "sku": "SP-2IN",
    "categoryName": "Plumbing",
    "availableQuantity": 0,
    "reorderLevel": 10,
    "isActive": true,
    "categoryId": 1,
    "createdAt": "2026-12-15T10:05:00",
    "updatedAt": null,
    "suppliers": [
      {
        "productSupplierId": 1,
        "supplierId": 1,
        "supplierName": "ABC Traders",
        "supplierIsActive": true,
        "supplierPrice": 120.50,
        "isPreferred": true,
        "isActive": true
      }
    ]
  }
}
```

**Errors**

- 404 `"Product 1 was not found."`

### 5.4 InventoryAdmin – Update product

```
PUT https://localhost:7223/api/products/1
```

**Request**

```json
{
  "productName": "Steel Pipe 2 inch (galvanised)",
  "sku": "SP-2IN-G",
  "categoryId": 1,
  "reorderLevel": 15
}
```

`reorderLevel` is optional (left out = unchanged). The product is low when its total stock, over all its suppliers, is below it.

**Response 200**

```json
{ "message": "Product 'Steel Pipe 2 inch (galvanised)' was updated.", "data": null }
```

### 5.5 InventoryAdmin – Deactivate product

```
PATCH https://localhost:7223/api/products/1/deactivate
```

No body.

**Response 200**

```json
{ "message": "'Steel Pipe 2 inch' was deactivated.", "data": null }
```

### 5.6 InventoryAdmin – Reactivate product

```
PATCH https://localhost:7223/api/products/1/reactivate
```

No body.

**Response 200**

```json
{ "message": "'Steel Pipe 2 inch' was reactivated.", "data": null }
```

### 5.7 InventoryAdmin – Add supplier to product

```
POST https://localhost:7223/api/products/1/suppliers
```

**Request**

```json
{
  "supplierId": 2,
  "supplierPrice": 118.00,
  "isPreferred": false
}
```

**Response 201**: `data` is the new ProductSupplierId.

```json
{ "message": "Supplier was added to 'Steel Pipe 2 inch'.", "data": 2 }
```

**Errors**

- 409 `"This supplier already supplies this product. Update its price instead."`

### 5.8 InventoryAdmin – Update offer price

```
PUT https://localhost:7223/api/products/offers/1
```

`1` is the ProductSupplierId. Only the price is changed here: the reorder level belongs to the product (see 5.4).

**Request**

```json
{
  "supplierPrice": 125.00
}
```

**Response 200**

```json
{ "message": "The price was updated for 'Steel Pipe 2 inch' from 'ABC Traders'.", "data": null }
```

### 5.9 InventoryAdmin – Deactivate supplier offer

```
PATCH https://localhost:7223/api/products/offers/2/deactivate
```

No body.

**Response 200**

```json
{ "message": "The offer from 'XYZ Supplies' for 'Steel Pipe 2 inch' was deactivated.", "data": null }
```

### 5.10 Any – Product catalog

```
GET https://localhost:7223/api/products/catalog
```

This shows only offers where the product, supplier and offer are all active. It shows `inStock`, never the stock quantity.

**Response 200**

```json
{
  "message": "1 item(s) in the catalog.",
  "data": [
    {
      "productSupplierId": 1,
      "productId": 1,
      "productName": "Steel Pipe 2 inch",
      "sku": "SP-2IN",
      "categoryName": "Plumbing",
      "supplierId": 1,
      "supplierName": "ABC Traders",
      "supplierPrice": 125.00,
      "isPreferred": true,
      "inStock": true
    }
  ]
}
```

---

## 6. Purchase orders (InventoryAdmin)

### 6.1 InventoryAdmin – Create purchase order

```
POST https://localhost:7223/api/purchase-orders
```

The order goes to one supplier, which must actively offer every product on it. Each product can appear only once.

**Request**

```json
{
  "supplierId": 1,
  "items": [
    { "productId": 1, "quantityOrdered": 50 }
  ]
}
```

**Response 201**: `data` is the new PurchaseOrderId.

```json
{ "message": "Purchase order PO-2026-0001 was placed with ABC Traders. Total: 6,250.00.", "data": 1 }
```

**Errors**

- 409 `"ABC Traders doesn't supply 'Copper Wire'. Add the product to this supplier first."`

### 6.2 InventoryAdmin – List purchase orders

```
GET https://localhost:7223/api/purchase-orders
GET https://localhost:7223/api/purchase-orders?status=Ordered&supplierId=1&from=2026-12-01&to=2026-12-31
```

`status` is one of `Ordered`, `Fulfilled` or `Cancelled`.

**Response 200**

```json
{
  "message": "1 purchase order(s).",
  "data": [
    {
      "purchaseOrderId": 1,
      "orderNumber": "PO-2026-0001",
      "supplierId": 1,
      "supplierName": "ABC Traders",
      "status": "Ordered",
      "totalAmount": 6250.00,
      "createdByName": "Meena Iyer",
      "createdAt": "2026-12-15T10:20:00",
      "updatedAt": null
    }
  ]
}
```

### 6.3 InventoryAdmin – Get purchase order

```
GET https://localhost:7223/api/purchase-orders/1
```

**Response 200**

```json
{
  "message": "Purchase order details.",
  "data": {
    "purchaseOrderId": 1,
    "orderNumber": "PO-2026-0001",
    "supplierId": 1,
    "supplierName": "ABC Traders",
    "status": "Ordered",
    "totalAmount": 6250.00,
    "createdByName": "Meena Iyer",
    "createdAt": "2026-12-15T10:20:00",
    "updatedAt": null,
    "items": [
      {
        "orderItemId": 1,
        "productId": 1,
        "productName": "Steel Pipe 2 inch",
        "sku": "SP-2IN",
        "quantityOrdered": 50,
        "quantityReceived": 0,
        "unitPrice": 125.00,
        "totalPrice": 6250.00
      }
    ]
  }
}
```

### 6.4 InventoryAdmin – Update purchase order

```
PUT https://localhost:7223/api/purchase-orders/1
```

This only works while the order is `Ordered`. Send the complete new list of lines; lines you leave out are removed. Existing lines keep their locked price, and the supplier can't change.

**Request**

```json
{
  "items": [
    { "productId": 1, "quantityOrdered": 60 }
  ]
}
```

**Response 200**

```json
{ "message": "Purchase order PO-2026-0001 was updated. New total: 7,500.00.", "data": null }
```

### 6.5 InventoryAdmin – Receive purchase order

```
POST https://localhost:7223/api/purchase-orders/1/receive
```

No body. Everything still due goes into stock and the order becomes `Fulfilled`, all or nothing.

**Response 200**

```json
{ "message": "Purchase order PO-2026-0001 was received: 60 unit(s) added to stock.", "data": null }
```

**Errors**

- 409 `"Purchase order PO-2026-0001 is Fulfilled; only Ordered orders can be received."`
- 409 `"'Steel Pipe 2 inch' is no longer an active product of ABC Traders. Nothing was received."`

### 6.6 InventoryAdmin – Cancel purchase order

```
POST https://localhost:7223/api/purchase-orders/1/cancel
```

No body.

**Response 200**

```json
{ "message": "Purchase order PO-2026-0001 was cancelled.", "data": null }
```

**Errors**

- 409 `"Purchase order PO-2026-0001 is Fulfilled and can't be cancelled."`

### 6.7 InventoryAdmin – Reorder suggestions

```
GET https://localhost:7223/api/purchase-orders/reorder-suggestions
```

The suggested quantity is (reorder level × 2) − stock, and never less than 1. Nothing is created.

**Response 200**

```json
{
  "message": "1 supplier(s) with products to reorder.",
  "data": [
    {
      "supplierId": 1,
      "supplierName": "ABC Traders",
      "items": [
        {
          "productId": 1,
          "productName": "Steel Pipe 2 inch",
          "sku": "SP-2IN",
          "supplierPrice": 125.00,
          "isPreferred": true,
          "availableQuantity": 4,
          "reorderLevel": 15,
          "suggestedQuantity": 26
        }
      ]
    }
  ]
}
```

---

## 7. Stock (InventoryAdmin)

### 7.1 InventoryAdmin – Record stock in

```
POST https://localhost:7223/api/stock/offers/1/stock-in
```

`1` is the ProductSupplierId. The purchase order must be `Ordered`, placed with this offer's supplier, and include the product. You can't receive more than was ordered.

**Request**

```json
{
  "purchaseOrderId": 1,
  "quantity": 10,
  "remarks": "First part of the delivery"
}
```

**Response 200**

```json
{ "message": "10 unit(s) of 'Steel Pipe 2 inch' received. Stock is now 10.", "data": null }
```

**Errors**

- 409 `"Only 50 more unit(s) of 'Steel Pipe 2 inch' are due on PO-2026-0001."`

### 7.2 InventoryAdmin – Reorder list

```
GET https://localhost:7223/api/stock/reorder-list
```

**Response 200**

```json
{
  "message": "1 item(s) below the reorder level.",
  "data": [
    {
      "productSupplierId": 1,
      "productId": 1,
      "productName": "Steel Pipe 2 inch",
      "sku": "SP-2IN",
      "supplierId": 1,
      "supplierName": "ABC Traders",
      "supplierPrice": 125.00,
      "isPreferred": true,
      "availableQuantity": 4,
      "reorderLevel": 15
    }
  ]
}
```

### 7.3 InventoryAdmin – Transactions

```
GET https://localhost:7223/api/stock/transactions
GET https://localhost:7223/api/stock/transactions?from=2026-12-01&to=2026-12-31&productId=1
```

The results are newest first, and `to` includes that whole day.

**Response 200**

```json
{
  "message": "2 transaction(s).",
  "data": [
    {
      "transactionId": 2,
      "transactionDate": "2026-12-15T11:10:00",
      "productId": 1,
      "productName": "Steel Pipe 2 inch",
      "transactionType": "StockOut",
      "quantity": 5,
      "previousQuantity": 60,
      "newQuantity": 55,
      "purchaseOrderId": null,
      "purchaseRequestId": 1,
      "remarks": "Issued to Anil Sharma for PR-2026-0001",
      "performedByName": "Meena Iyer"
    },
    {
      "transactionId": 1,
      "transactionDate": "2026-12-15T10:40:00",
      "productId": 1,
      "productName": "Steel Pipe 2 inch",
      "transactionType": "StockIn",
      "quantity": 60,
      "previousQuantity": 0,
      "newQuantity": 60,
      "purchaseOrderId": 1,
      "purchaseRequestId": null,
      "remarks": "Received from ABC Traders on PO-2026-0001",
      "performedByName": "Meena Iyer"
    }
  ]
}
```

**Errors**

- 400 `"The start date must be on or before the end date."`

---

## 8. Purchase requests

### 8.1 Employee – Create purchase request

```
POST https://localhost:7223/api/purchase-requests
```

- Take `productSupplierId` from [5.10 Product catalog](#510-any--product-catalog).
- Prices are copied and locked now.
- The employee needs an active manager.
- `requiredDate` can't be in the past.

**Request**

```json
{
  "requiredDate": "2027-01-15",
  "description": "Pipes for the site extension",
  "items": [
    { "productSupplierId": 1, "quantity": 5 }
  ]
}
```

**Response 201**: `data` is the new RequestId.

```json
{ "message": "Request PR-2026-0001 was submitted for approval. Total: 625.00.", "data": 1 }
```

**Errors**

- 409 `"'Steel Pipe 2 inch' is out of stock."`
- 409 `"You don't have an active manager to approve your request. Please contact the system administrator."`

### 8.2 Employee – Update purchase request

```
PUT https://localhost:7223/api/purchase-requests/1
```

This only works on your own request, while it is `Pending`. Send the complete new list of lines. Existing lines keep their locked price; new lines take the current price.

**Request**

```json
{
  "items": [
    { "productSupplierId": 1, "quantity": 8 }
  ]
}
```

**Response 200**

```json
{ "message": "Request PR-2026-0001 was updated. New total: 1,000.00.", "data": null }
```

**Errors**

- 409 `"Request PR-2026-0001 is Approved and can no longer be changed."`

### 8.3 Employee – Cancel purchase request

```
POST https://localhost:7223/api/purchase-requests/1/cancel
```

No body.

**Response 200**

```json
{ "message": "Request PR-2026-0001 was cancelled.", "data": null }
```

### 8.4 Employee – My requests

```
GET https://localhost:7223/api/purchase-requests/mine
GET https://localhost:7223/api/purchase-requests/mine?status=Pending
```

`status` is one of `Pending`, `Approved`, `Rejected`, `Cancelled` or `Delivered`.

**Response 200**

```json
{
  "message": "1 request(s).",
  "data": [
    {
      "requestId": 1,
      "requestNumber": "PR-2026-0001",
      "employeeId": 5,
      "employeeName": "Anil Sharma",
      "status": "Pending",
      "requiredDate": "2027-01-15",
      "estimatedTotal": 625.00,
      "approverName": null,
      "createdAt": "2026-12-15T10:50:00"
    }
  ]
}
```

### 8.5 Employee – My request by id

```
GET https://localhost:7223/api/purchase-requests/mine/1
```

**Response 200**

```json
{
  "message": "Request details.",
  "data": {
    "requestId": 1,
    "requestNumber": "PR-2026-0001",
    "employeeId": 5,
    "employeeName": "Anil Sharma",
    "status": "Pending",
    "requiredDate": "2027-01-15",
    "estimatedTotal": 625.00,
    "approverName": null,
    "createdAt": "2026-12-15T10:50:00",
    "description": "Pipes for the site extension",
    "approvalComments": null,
    "updatedAt": null,
    "items": [
      {
        "requestItemId": 1,
        "productSupplierId": 1,
        "productId": 1,
        "productName": "Steel Pipe 2 inch",
        "supplierId": 1,
        "supplierName": "ABC Traders",
        "quantity": 5,
        "quantityIssued": 0,
        "unitPrice": 125.00,
        "totalPrice": 625.00
      }
    ]
  }
}
```

**Errors**

- 404 `"Request 1 was not found."` This is also what you get for another employee's request.

### 8.6 SystemAdmin – All requests (read only)

```
GET https://localhost:7223/api/purchase-requests
GET https://localhost:7223/api/purchase-requests?status=Pending&employeeId=5&from=2026-12-01&to=2026-12-31
```

**Response 200**: `"message": "3 request(s)."`, and `data` is a list in the same shape as 8.4.

---

## 9. Approvals (Manager)

### 9.1 Manager – Team pending requests

```
GET https://localhost:7223/api/approvals/pending
```

**Response 200**: `"message": "1 request(s) waiting for your decision."`, and `data` is a list in the same shape as 8.4.

### 9.2 Manager – Get request for approval

```
GET https://localhost:7223/api/approvals/1
```

**Response 200**: `"message": "Request details."`, and `data` has the same shape as 8.5 (items, locked prices, total).

**Errors**

- 404 `"Request 1 was not found."` This is also what you get when the employee isn't in your team.

### 9.3 Manager – Approve request

```
POST https://localhost:7223/api/approvals/1/approve
```

The comment is optional; send `{}` for none.

**Request**

```json
{
  "comments": "Approved for the site work."
}
```

**Response 200**

```json
{ "message": "Request PR-2026-0001 from Anil Sharma was approved.", "data": null }
```

**Errors**

- 409 `"Request PR-2026-0001 is already Approved and can't be approved."`
- 409 `"Request PR-2026-0001 was already decided a moment ago. Please refresh the page."`

### 9.4 Manager – Reject request

```
POST https://localhost:7223/api/approvals/1/reject
```

The comment is required.

**Request**

```json
{
  "comments": "Please order from the preferred supplier."
}
```

**Response 200**

```json
{ "message": "Request PR-2026-0001 from Anil Sharma was rejected.", "data": null }
```

**Errors**

- 400 `"Please give a reason for rejecting this request."`

### 9.5 Manager – My decisions

```
GET https://localhost:7223/api/approvals/my-decisions
```

**Response 200**: `"message": "4 decision(s)."`, and `data` is a list in the same shape as 8.4, with `approverName` filled in.

---

## 10. Deliveries (InventoryAdmin)

### 10.1 InventoryAdmin – Approved requests

```
GET https://localhost:7223/api/deliveries/approved
```

**Response 200**: `"message": "1 request(s) waiting for delivery."`, and `data` is a list in the same shape as 8.4.

### 10.2 InventoryAdmin – Mark delivered

```
POST https://localhost:7223/api/deliveries/1/deliver
```

No body. Stock is taken for every line and the request becomes `Delivered`, all or nothing.

**Response 200**

```json
{ "message": "Request PR-2026-0001 was delivered to Anil Sharma.", "data": null }
```

**Errors**

- 409 `"Not enough stock of 'Steel Pipe 2 inch' (from ABC Traders) to deliver 5 unit(s). Nothing was delivered."`
- 409 `"Request PR-2026-0001 is Pending; only Approved requests can be delivered."`

### 10.3 InventoryAdmin – Delivered requests

```
GET https://localhost:7223/api/deliveries/delivered
GET https://localhost:7223/api/deliveries/delivered?from=2026-12-01&to=2026-12-31
```

**Response 200**

```json
{
  "message": "1 delivered request(s).",
  "data": [
    {
      "requestId": 1,
      "requestNumber": "PR-2026-0001",
      "employeeId": 5,
      "employeeName": "Anil Sharma",
      "status": "Delivered",
      "requiredDate": "2027-01-15",
      "estimatedTotal": 625.00,
      "approverName": "Ravi Kumar",
      "createdAt": "2026-12-15T10:50:00",
      "deliveredAt": "2026-12-15T11:10:00"
    }
  ]
}
```
