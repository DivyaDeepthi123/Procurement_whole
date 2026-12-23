"""Generates the Procurement Portal Postman collection (v2.1) and expected-results.json."""
import json
import re
import sys
import uuid
from pathlib import Path

OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parent
OUT.mkdir(parents=True, exist_ok=True)

ROLE_TOKEN = {
    "SystemAdmin": "adminToken",
    "InventoryAdmin": "inventoryAdminToken",
    "Manager": "managerToken",
    "Employee": "employeeToken",
}

expected_rows = []


# ------------------------------------------------------------------ test-script helpers (JavaScript lines)

def js_common(status):
    return [
        f'pm.test("Status code is {status}", function () {{ pm.response.to.have.status({status}); }});',
        'pm.test("Response time is under 2000 ms", function () { pm.expect(pm.response.responseTime).to.be.below(2000); });',
        "let body = {};",
        "try { body = pm.response.json(); } catch (e) { }",
    ]


def js_message(contains=None):
    lines = ['pm.test("Body has a message", function () { pm.expect(body.message).to.be.a("string").and.not.empty; });']
    if contains:
        lines.append(
            f'pm.test("Message mentions {esc(contains)}", function () {{ pm.expect(body.message).to.include("{esc(contains)}"); }});'
        )
    return lines


def js_new_id(var):
    return [
        'pm.test("data is the new id (a number)", function () { pm.expect(body.data).to.be.a("number"); });',
        f'if (typeof body.data === "number") {{ pm.collectionVariables.set("{var}", body.data); }}',
    ]


def js_array(contains_field=None, contains_var=None):
    lines = ['pm.test("data is a list", function () { pm.expect(body.data).to.be.an("array"); });']
    if contains_field and contains_var:
        lines.append(
            f'pm.test("List contains {contains_field} = {{{{{contains_var}}}}}", function () {{ '
            f'pm.expect((body.data || []).some(function (x) {{ return String(x.{contains_field}) === String(pm.collectionVariables.get("{contains_var}")); }})).to.be.true; }});'
        )
    return lines


def js_fields(*fields):
    lines = ['pm.test("data is an object", function () { pm.expect(body.data).to.be.an("object"); });']
    for f in fields:
        lines.append(f'pm.test("data has {f}", function () {{ pm.expect(body.data).to.have.property("{f}"); }});')
    return lines


def js_equals(field, var):
    return [
        f'pm.test("data.{field} equals {{{{{var}}}}}", function () {{ '
        f'pm.expect(String(body.data && body.data.{field})).to.eql(String(pm.collectionVariables.get("{var}"))); }});'
    ]


def js_value(field, value):
    v = json.dumps(value)
    return [f'pm.test("data.{field} is {esc(str(value))}", function () {{ pm.expect(body.data && body.data.{field}).to.eql({v}); }});']


def js_null_data():
    return ['pm.test("data is null", function () { pm.expect(body.data).to.be.null; });']


def js_problem(status, detail=None):
    lines = [
        f'pm.test("Body is a ProblemDetails with status {status}", function () {{ pm.expect(body.status).to.eql({status}); }});',
        'pm.test("Body has a title and detail", function () { pm.expect(body.title).to.be.a("string"); pm.expect(body.detail).to.be.a("string"); });',
    ]
    if detail:
        lines.append(f'pm.test("Detail mentions {esc(detail)}", function () {{ pm.expect(body.detail).to.include("{esc(detail)}"); }});')
    return lines


def esc(s):
    return s.replace("\\", "\\\\").replace('"', '\\"')


# ------------------------------------------------------------------ request builder

def req(name, method, path, status, *, body=None, query=None, tests=(), pre=(), auth=None,
        desc="", doc="", doc_message="", key_values=None, folder=None):
    raw_path = path + ("?" + "&".join(f"{k}={v}" for k, v in query) if query else "")
    request = {
        "method": method,
        "header": [],
        "url": {
            "raw": "{{baseUrl}}" + raw_path,
            "host": ["{{baseUrl}}"],
            "path": [p for p in path.strip("/").split("/")],
        },
        "description": desc,
    }
    if query:
        request["url"]["query"] = [{"key": k, "value": v} for k, v in query]
    if body is not None:
        request["header"].append({"key": "Content-Type", "value": "application/json"})
        request["body"] = {
            "mode": "raw",
            "raw": unquote_numbers(json.dumps(body, indent=2)),
            "options": {"raw": {"language": "json"}},
        }
    if auth == "none":
        request["auth"] = {"type": "noauth"}
    elif auth:
        request["auth"] = bearer(auth)
    events = [{"listen": "test", "script": {"type": "text/javascript", "exec": js_common(status) + list(tests)}}]
    if pre:
        events.insert(0, {"listen": "prerequest", "script": {"type": "text/javascript", "exec": list(pre)}})
    all_tests = "\n".join(tests)
    contains = re.findall(r'pm\.expect\(body\.(?:message|detail)\)\.to\.include\("((?:[^"\\]|\\.)*)"\)', all_tests)
    expected_rows.append({
        "folder": folder,
        "name": name,
        "method": method,
        "url": "{{baseUrl}}" + raw_path,
        "expectedStatus": status,
        "expectedMessage": doc_message,
        "expectedMessageContains": contains[0].replace('\\"', '"') if contains else "",
        "keyExpectedValues": key_values or {},
        "documentSection": doc,
    })
    return {"name": name, "event": events, "request": request}


# Ids must reach the API as JSON numbers: "{{productId}}" (a string) would fail model binding with 400.
NUMERIC_VARS = {"categoryId", "supplierId", "supplier2Id", "productId", "offerId", "offer2Id", "purchaseOrderId",
                "purchaseOrder2Id", "managerUserId", "createdManagerId", "createdEmployeeId"}


def unquote_numbers(raw):
    return re.sub(r'"\{\{(\w+)\}\}"', lambda m: "{{%s}}" % m.group(1) if m.group(1) in NUMERIC_VARS else m.group(0), raw)


def bearer(token_var):
    return {"type": "bearer", "bearer": [{"key": "token", "value": "{{" + token_var + "}}", "type": "string"}]}


def folder(name, items, desc="", auth=None):
    for it in items:
        # expected rows were recorded before the folder name was known
        pass
    f = {"name": name, "description": desc, "item": items}
    if auth == "none":
        f["auth"] = {"type": "noauth"}
    elif auth:
        f["auth"] = bearer(auth)
    return f


def tag_folder(name, start):
    for row in expected_rows[start:]:
        row["folder"] = name


# ================================================================== 00 - Login

start = len(expected_rows)
login_items = []
for role, user_var, pass_var, token_var, id_var in [
    ("SystemAdmin", "adminUsername", "adminPassword", "adminToken", "adminUserId"),
    ("InventoryAdmin", "inventoryAdminUsername", "inventoryAdminPassword", "inventoryAdminToken", "inventoryAdminUserId"),
    ("Manager", "managerUsername", "managerPassword", "managerToken", "managerUserId"),
    ("Employee", "employeeUsername", "employeePassword", "employeeToken", "employeeUserId"),
]:
    pre = []
    if role == "SystemAdmin":
        pre = [
            "// A fresh suffix for every run, so names, SKUs and emails created by this run never clash with earlier runs.",
            'pm.collectionVariables.set("runId", Date.now().toString().slice(-7));',
        ]
    login_items.append(req(
        f"Login - {role}", "POST", "/api/auth/login", 200,
        body={"username": "{{" + user_var + "}}", "password": "{{" + pass_var + "}}"},
        auth="none", pre=pre,
        tests=js_message() + js_fields("token", "expiresAtUtc", "mustChangePassword", "userId", "username", "role") + [
            f'pm.test("Role is {role}", function () {{ pm.expect(body.data && body.data.role).to.eql("{role}"); }});',
            'pm.test("Password already changed (mustChangePassword is false; otherwise every other call returns 403)", function () { pm.expect(body.data && body.data.mustChangePassword).to.eql(false); });',
            "if (body.data && body.data.token) {",
            f'    pm.collectionVariables.set("{token_var}", body.data.token);',
            f'    pm.collectionVariables.set("{id_var}", body.data.userId);',
            "}",
        ],
        desc=f"Logs in as the {role} and saves the JWT into {{{{{token_var}}}}} and the user id into {{{{{id_var}}}}}.",
        doc="1.1", doc_message='"Logged in." (or the must-change-password message when mustChangePassword is true)',
        key_values={"data.role": role},
    ))
login_folder = folder("00 - Login", login_items,
                      "Run first. One login per role; each saves its token into its own collection variable.", auth="none")
tag_folder("00 - Login", start)

# ================================================================== 01 - Public

start = len(expected_rows)
public_folder = folder("01 - Public", [
    req("Login - wrong password", "POST", "/api/auth/login", 401,
        body={"username": "{{employeeUsername}}", "password": "Wrong-Password-1!"},
        tests=js_problem(401, "Invalid username or password."),
        desc="The only endpoint without login is POST /api/auth/login. A wrong password must give 401.",
        doc="1.1", doc_message='401 "Invalid username or password."'),
    req("Login - missing fields", "POST", "/api/auth/login", 400,
        body={"username": "", "password": ""},
        tests=['pm.test("Validation errors are listed", function () { pm.expect(body.errors).to.be.an("object"); });'],
        desc="[Required] Username and Password: model validation answers 400 with an errors object.",
        doc="0 (Validation error)", doc_message=""),
], "Endpoints that need no token (only login). No auth.", auth="none")
tag_folder("01 - Public", start)

# ================================================================== 02 - SystemAdmin

start = len(expected_rows)
sa = [
    req("List users", "GET", "/api/users", 200, tests=js_message("user(s)") + js_array(),
        doc="3.2", doc_message='"2 user(s)."', key_values={"data": "<list>"}),
    req("List users - filtered", "GET", "/api/users", 200, query=[("roleId", "4"), ("isActive", "true")],
        tests=js_message() + js_array() + [
            'pm.test("Every user is an active Employee", function () { (body.data || []).forEach(function (u) { pm.expect(u.roleId).to.eql(4); pm.expect(u.isActive).to.eql(true); }); });'],
        doc="3.2", doc_message=""),
    req("Create user - Manager", "POST", "/api/users", 201,
        body={"firstName": "Postman", "lastName": "Mgr{{runId}}", "email": "pm.mgr.{{runId}}@techwave.com", "roleId": 3, "managerId": None},
        tests=js_message("was created") + js_fields("userId", "username", "temporaryPassword") + [
            'pm.test("Role is Manager and reports to the SystemAdmin", function () { pm.expect(body.data.roleName).to.eql("Manager"); pm.expect(String(body.data.managerId)).to.eql(String(pm.collectionVariables.get("adminUserId"))); });',
            'pm.test("Must change the temporary password", function () { pm.expect(body.data.mustChangePassword).to.eql(true); });',
            'if (body.data) { pm.collectionVariables.set("createdManagerId", body.data.userId); }'],
        desc="Creates a test Manager (roleId 3). Managers always report to the SystemAdmin; managerId is ignored.",
        doc="3.1", doc_message='"User Anil Sharma was created. Give them the username and temporary password."',
        key_values={"data.roleName": "Manager", "data.mustChangePassword": True}),
    req("Create user - Employee", "POST", "/api/users", 201,
        body={"firstName": "Postman", "lastName": "Emp{{runId}}", "email": "pm.emp.{{runId}}@techwave.com", "roleId": 4, "managerId": "{{managerUserId}}"},
        tests=js_message("was created") + js_fields("userId", "username", "temporaryPassword") + js_equals("managerId", "managerUserId") + [
            'if (body.data) { pm.collectionVariables.set("createdEmployeeId", body.data.userId); }'],
        desc="Creates a test Employee in the Manager account's team, so the Manager folder can edit, deactivate and reactivate it.",
        doc="3.1", doc_message='"User Anil Sharma was created. Give them the username and temporary password."',
        key_values={"data.roleName": "Employee", "data.mustChangePassword": True}),
    req("Get user", "GET", "/api/users/{{createdEmployeeId}}", 200,
        tests=js_message("User details.") + js_fields("userId", "email", "roleName") + js_equals("userId", "createdEmployeeId"),
        doc="3.3", doc_message='"User details."'),
    req("Update user", "PUT", "/api/users/{{createdEmployeeId}}", 200,
        body={"firstName": "Postman", "lastName": "Emp{{runId}}b", "email": "pm.emp.{{runId}}@techwave.com", "roleId": 4, "managerId": "{{managerUserId}}"},
        tests=js_message("was updated") + js_fields("lastName") + [
            'pm.test("Last name was changed", function () { pm.expect(body.data.lastName).to.eql("Emp" + pm.collectionVariables.get("runId") + "b"); });'],
        doc="3.4", doc_message='"User Anil Sharma was updated."'),
    req("Deactivate user (test Manager)", "PATCH", "/api/users/{{createdManagerId}}/deactivate", 200,
        tests=js_message("is deactivated") + js_null_data(),
        doc="3.5", doc_message='"User 5 is deactivated."', key_values={"data": None}),
    req("Reactivate user (test Manager)", "PATCH", "/api/users/{{createdManagerId}}/reactivate", 200,
        tests=js_message("is active") + js_null_data(),
        doc="3.6", doc_message='"User 5 is active."', key_values={"data": None}),
    req("All purchase requests (read only)", "GET", "/api/purchase-requests", 200,
        tests=js_message("request(s)") + js_array(),
        doc="8.6", doc_message='"3 request(s)."'),
]
sa_folder = folder("02 - SystemAdmin", sa,
                   "Endpoints with [Authorize(Roles = SystemAdmin)] (and SystemAdmin,Manager). Bearer {{adminToken}}.",
                   auth="adminToken")
tag_folder("02 - SystemAdmin", start)

# ================================================================== 03 - InventoryAdmin

start = len(expected_rows)
ia = [
    # ---- categories
    req("Create category", "POST", "/api/categories", 201,
        body={"categoryName": "Postman Category {{runId}}"},
        tests=js_message("was created") + js_new_id("categoryId"),
        doc="3a.1", doc_message='"Category \'Office Supplies\' was created."', key_values={"data": "<number>"}),
    req("List categories", "GET", "/api/categories", 200,
        tests=js_message("category(ies)") + js_array("categoryId", "categoryId"),
        doc="3a.2", doc_message='"2 category(ies)."'),
    req("Get category", "GET", "/api/categories/{{categoryId}}", 200,
        tests=js_message("Category details.") + js_fields("categoryId", "categoryName", "productCount", "isActive") + js_equals("categoryId", "categoryId"),
        doc="3a.3", doc_message='"Category details."'),
    req("Rename category", "PUT", "/api/categories/{{categoryId}}", 200,
        body={"categoryName": "Postman Category {{runId}} renamed"},
        tests=js_message("was renamed") + js_null_data(),
        doc="3a.4", doc_message='"Category \'Office Supplies\' was renamed to \'Stationery & Office Supplies\'."'),
    req("Deactivate category", "PATCH", "/api/categories/{{categoryId}}/deactivate", 200,
        tests=js_message("was deactivated"),
        doc="3a.5", doc_message='"Category \'Office Supplies\' was deactivated. Its products keep it, but it can\'t be chosen for products any more."'),
    req("Reactivate category", "PATCH", "/api/categories/{{categoryId}}/reactivate", 200,
        tests=js_message("was reactivated"),
        doc="3a.6", doc_message='"Category \'Office Supplies\' was reactivated."'),
    # ---- suppliers
    req("Create supplier", "POST", "/api/suppliers", 201,
        body={"supplierName": "Postman Supplier {{runId}}", "contactPerson": "Suresh Rao", "email": "sales{{runId}}@supplier.example",
              "phone": "+91 98765 43210", "address": "12 Market Road, Hyderabad"},
        tests=js_message("was created") + js_new_id("supplierId"),
        doc="4.1", doc_message='"Supplier \'ABC Traders\' was created."', key_values={"data": "<number>"}),
    req("Create second supplier", "POST", "/api/suppliers", 201,
        body={"supplierName": "Postman Supplier {{runId}} B"},
        tests=js_message("was created") + js_new_id("supplier2Id"),
        desc="Only supplierName is required.", doc="4.1", doc_message='"Supplier \'ABC Traders\' was created."'),
    req("List suppliers", "GET", "/api/suppliers", 200, query=[("search", "Postman Supplier {{runId}}"), ("isActive", "true")],
        tests=js_message("supplier(s)") + js_array("supplierId", "supplierId"),
        doc="4.2", doc_message='"1 supplier(s)."'),
    req("Get supplier", "GET", "/api/suppliers/{{supplierId}}", 200,
        tests=js_message("Supplier details.") + js_fields("supplierId", "supplierName", "address", "createdAt", "products") + js_equals("supplierId", "supplierId"),
        doc="4.3", doc_message='"Supplier details."'),
    req("Update supplier", "PUT", "/api/suppliers/{{supplierId}}", 200,
        body={"supplierName": "Postman Supplier {{runId}}", "contactPerson": "Suresh Rao", "email": "sales{{runId}}@supplier.example",
              "phone": "+91 90000 11111", "address": "12 Market Road, Hyderabad"},
        tests=js_message("was updated") + js_null_data(),
        doc="4.4", doc_message='"Supplier \'ABC Traders\' was updated."'),
    req("Deactivate supplier", "PATCH", "/api/suppliers/{{supplier2Id}}/deactivate", 200,
        tests=js_message("was deactivated"),
        doc="4.5", doc_message='"\'ABC Traders\' was deactivated."'),
    req("Reactivate supplier", "PATCH", "/api/suppliers/{{supplier2Id}}/reactivate", 200,
        tests=js_message("was reactivated"),
        doc="4.6", doc_message='"\'ABC Traders\' was reactivated."'),
    # ---- products
    req("Create product", "POST", "/api/products", 201,
        body={"productName": "Postman Product {{runId}}", "sku": "PM-{{runId}}", "categoryId": "{{categoryId}}", "reorderLevel": 10,
              "suppliers": [{"supplierId": "{{supplierId}}", "supplierPrice": 125.00, "isPreferred": True}]},
        tests=js_message("was created") + js_new_id("productId"),
        doc="5.1", doc_message='"Product \'Steel Pipe 2 inch\' was created."', key_values={"data": "<number>"}),
    req("List products", "GET", "/api/products", 200, query=[("search", "PM-{{runId}}")],
        tests=js_message("product(s)") + js_array("productId", "productId"),
        doc="5.2", doc_message='"1 product(s)."'),
    req("Get product", "GET", "/api/products/{{productId}}", 200,
        tests=js_message("Product details.") + js_fields("productId", "sku", "availableQuantity", "suppliers") + js_value("availableQuantity", 0) + [
            'const offer = (body.data && body.data.suppliers || []).find(function (s) { return String(s.supplierId) === String(pm.collectionVariables.get("supplierId")); });',
            'pm.test("The supplier offer is there and preferred", function () { pm.expect(offer).to.be.an("object"); pm.expect(offer.isPreferred).to.eql(true); });',
            'if (offer) { pm.collectionVariables.set("offerId", offer.productSupplierId); }'],
        desc="Saves the offer of the first supplier into {{offerId}} (the employee requests from it).",
        doc="5.3", doc_message='"Product details."', key_values={"data.availableQuantity": 0}),
    req("Update product", "PUT", "/api/products/{{productId}}", 200,
        body={"productName": "Postman Product {{runId}}", "sku": "PM-{{runId}}", "categoryId": "{{categoryId}}", "reorderLevel": 20},
        tests=js_message("was updated") + js_null_data(),
        desc="Raises the reorder level to 20, so after receiving 12 units the product shows on the reorder lists.",
        doc="5.4", doc_message='"Product \'Steel Pipe 2 inch (galvanised)\' was updated."'),
    req("Add supplier to product", "POST", "/api/products/{{productId}}/suppliers", 201,
        body={"supplierId": "{{supplier2Id}}", "supplierPrice": 118.00, "isPreferred": False},
        tests=js_message("was added") + js_new_id("offer2Id"),
        doc="5.7", doc_message='"Supplier was added to \'Steel Pipe 2 inch\'."', key_values={"data": "<number>"}),
    req("Update offer price", "PUT", "/api/products/offers/{{offer2Id}}", 200,
        body={"supplierPrice": 119.50},
        tests=js_message("price was updated") + js_null_data(),
        doc="5.8", doc_message='"The price was updated for \'Steel Pipe 2 inch\' from \'ABC Traders\'."'),
    req("Set preferred offer", "POST", "/api/products/offers/{{offer2Id}}/set-preferred", 200,
        tests=js_message("preferred supplier"),
        desc="NOTE: this action has no [Authorize(Roles = InventoryAdmin)] attribute; only the service enforces the role. Not in API_ENDPOINTS.md.",
        doc="", doc_message=""),
    req("Deactivate supplier offer", "PATCH", "/api/products/offers/{{offer2Id}}/deactivate", 200,
        tests=js_message("was deactivated"),
        doc="5.9", doc_message='"The offer from \'XYZ Supplies\' for \'Steel Pipe 2 inch\' was deactivated."'),
    req("Deactivate product", "PATCH", "/api/products/{{productId}}/deactivate", 200,
        tests=js_message("was deactivated"),
        doc="5.5", doc_message='"\'Steel Pipe 2 inch\' was deactivated."'),
    req("Reactivate product", "PATCH", "/api/products/{{productId}}/reactivate", 200,
        tests=js_message("was reactivated"),
        doc="5.6", doc_message='"\'Steel Pipe 2 inch\' was reactivated."'),
    # ---- purchase orders
    req("Create purchase order", "POST", "/api/purchase-orders", 201,
        body={"supplierId": "{{supplierId}}", "items": [{"productId": "{{productId}}", "quantityOrdered": 10}]},
        tests=js_message("was placed") + js_new_id("purchaseOrderId"),
        doc="6.1", doc_message='"Purchase order PO-2026-0001 was placed with ABC Traders. Total: 6,250.00."', key_values={"data": "<number>"}),
    req("List purchase orders", "GET", "/api/purchase-orders", 200, query=[("status", "Ordered"), ("supplierId", "{{supplierId}}")],
        tests=js_message("purchase order(s)") + js_array("purchaseOrderId", "purchaseOrderId"),
        doc="6.2", doc_message='"1 purchase order(s)."'),
    req("Get purchase order", "GET", "/api/purchase-orders/{{purchaseOrderId}}", 200,
        tests=js_message("Purchase order details.") + js_fields("orderNumber", "status", "totalAmount", "items") + js_value("status", "Ordered") + js_value("totalAmount", 1250) + [
            'pm.test("One line, nothing received yet", function () { pm.expect(body.data.items).to.have.lengthOf(1); pm.expect(body.data.items[0].quantityReceived).to.eql(0); });'],
        doc="6.3", doc_message='"Purchase order details."', key_values={"data.status": "Ordered"}),
    req("Update purchase order", "PUT", "/api/purchase-orders/{{purchaseOrderId}}", 200,
        body={"items": [{"productId": "{{productId}}", "quantityOrdered": 12}]},
        tests=js_message("was updated") + js_null_data(),
        doc="6.4", doc_message='"Purchase order PO-2026-0001 was updated. New total: 7,500.00."'),
    req("Receive purchase order", "POST", "/api/purchase-orders/{{purchaseOrderId}}/receive", 200,
        tests=js_message("12 unit(s) added to stock"),
        doc="6.5", doc_message='"Purchase order PO-2026-0001 was received: 60 unit(s) added to stock."'),
    req("Create second purchase order (to cancel)", "POST", "/api/purchase-orders", 201,
        body={"supplierId": "{{supplierId}}", "items": [{"productId": "{{productId}}", "quantityOrdered": 1}]},
        tests=js_message("was placed") + js_new_id("purchaseOrder2Id"),
        doc="6.1", doc_message='"Purchase order PO-2026-0001 was placed with ABC Traders. Total: 6,250.00."'),
    req("Cancel purchase order", "POST", "/api/purchase-orders/{{purchaseOrder2Id}}/cancel", 200,
        tests=js_message("was cancelled"),
        doc="6.6", doc_message='"Purchase order PO-2026-0001 was cancelled."'),
    req("Reorder suggestions", "GET", "/api/purchase-orders/reorder-suggestions", 200,
        tests=js_message("supplier(s) with products to reorder") + js_array("supplierId", "supplierId"),
        desc="The product has 12 in stock and reorder level 20, so its supplier must be listed.",
        doc="6.7", doc_message='"1 supplier(s) with products to reorder."'),
    # ---- stock
    req("Stock reorder list", "GET", "/api/stock/reorder-list", 200,
        tests=js_message("below the reorder level") + js_array("productId", "productId"),
        doc="7.2", doc_message='"1 item(s) below the reorder level."'),
    req("Stock transactions", "GET", "/api/stock/transactions", 200, query=[("productId", "{{productId}}")],
        tests=js_message("transaction(s)") + js_array() + [
            'pm.test("The receipt is recorded as StockIn of 12", function () { pm.expect((body.data || []).some(function (t) { return t.transactionType === "StockIn" && t.quantity === 12; })).to.be.true; });'],
        doc="7.3", doc_message='"2 transaction(s)."'),
]
ia_folder = folder("03 - InventoryAdmin", ia,
                   "Endpoints with [Authorize(Roles = InventoryAdmin)]. Bearer {{inventoryAdminToken}}. Creates the category, suppliers, product and stock the later folders use.",
                   auth="inventoryAdminToken")
tag_folder("03 - InventoryAdmin", start)

# ================================================================== 04 - Any logged-in user

start = len(expected_rows)
any_items = [
    req("Get my profile", "GET", "/api/account/profile", 200,
        tests=js_message("Your profile.") + js_fields("userId", "username", "email", "roleName") + js_equals("userId", "employeeUserId") + [
            "if (body.data) {",
            '    pm.collectionVariables.set("profileFirstName", body.data.firstName);',
            '    pm.collectionVariables.set("profileLastName", body.data.lastName);',
            '    pm.collectionVariables.set("profileEmail", body.data.email);',
            "}"],
        desc="Saves the current name and email so the next request can send them back unchanged.",
        doc="2.1", doc_message='"Your profile."'),
    req("Update my profile (same values)", "PUT", "/api/account/profile", 200,
        body={"firstName": "{{profileFirstName}}", "lastName": "{{profileLastName}}", "email": "{{profileEmail}}"},
        tests=js_message("Your profile was updated.") + js_fields("email") + js_equals("email", "profileEmail"),
        desc="Sends the values just read, so the account is left as it was.",
        doc="2.2", doc_message='"Your profile was updated."'),
    req("Change password - wrong current password", "POST", "/api/account/change-password", 400,
        body={"currentPassword": "Not-The-Password-1!", "newPassword": "NewPass@123"},
        tests=js_problem(400, "Your current password is incorrect."),
        desc="Exercises the endpoint without changing the real password (a successful change would invalidate the saved credentials).",
        doc="2.3", doc_message='400 "Your current password is incorrect."'),
    req("Product catalog", "GET", "/api/products/catalog", 200,
        tests=js_message("item(s) in the catalog") + js_array("productSupplierId", "offerId") + [
            'const item = (body.data || []).find(function (x) { return String(x.productSupplierId) === String(pm.collectionVariables.get("offerId")); });',
            'pm.test("The new offer is in stock", function () { pm.expect(item && item.inStock).to.eql(true); });',
            'pm.test("The stock quantity is never shown", function () { (body.data || []).forEach(function (x) { pm.expect(x).to.not.have.property("quantityInStock"); pm.expect(x).to.not.have.property("availableQuantity"); }); });'],
        doc="5.10", doc_message='"1 item(s) in the catalog."'),
]
any_folder = folder("04 - Any logged-in user", any_items,
                    "Endpoints with no role in [Authorize]: any logged-in user may call them (account, catalog). Run as the Employee: Bearer {{employeeToken}}.",
                    auth="employeeToken")
tag_folder("04 - Any logged-in user", start)

# ================================================================== 05 - Employee

start = len(expected_rows)
required_date_pre = [
    "// requiredDate can't be in the past: two weeks from today, as yyyy-MM-dd.",
    "const d = new Date(Date.now() + 14 * 24 * 60 * 60 * 1000);",
    'pm.collectionVariables.set("requiredDate", d.toISOString().slice(0, 10));',
]
emp = []
for label, var, desc in [
    ("to approve", "requestApproveId", "The Manager folder approves this one."),
    ("to update and cancel", "requestCancelId", "Updated and cancelled below."),
    ("to reject", "requestRejectId", "The Manager folder rejects this one."),
]:
    emp.append(req(f"Create purchase request ({label})", "POST", "/api/purchase-requests", 201,
                   body={"requiredDate": "{{requiredDate}}", "description": f"Postman request {label} {{{{runId}}}}",
                         "items": [{"productSupplierId": "{{offerId}}", "quantity": 1}]},
                   pre=required_date_pre,
                   tests=js_message("was submitted for approval") + js_new_id(var),
                   desc=desc + " Prices are copied from the offer and locked.",
                   doc="8.1", doc_message='"Request PR-2026-0001 was submitted for approval. Total: 625.00."',
                   key_values={"data": "<number>"}))
emp += [
    req("My requests", "GET", "/api/purchase-requests/mine", 200, query=[("status", "Pending")],
        tests=js_message("request(s)") + js_array("requestId", "requestApproveId"),
        doc="8.4", doc_message='"1 request(s)."'),
    req("My request by id", "GET", "/api/purchase-requests/mine/{{requestApproveId}}", 200,
        tests=js_message("Request details.") + js_fields("requestNumber", "status", "estimatedTotal", "items") + js_value("status", "Pending") + js_value("estimatedTotal", 125) + js_equals("employeeId", "employeeUserId"),
        doc="8.5", doc_message='"Request details."', key_values={"data.status": "Pending"}),
    req("Update purchase request", "PUT", "/api/purchase-requests/{{requestCancelId}}", 200,
        body={"items": [{"productSupplierId": "{{offerId}}", "quantity": 2}]},
        tests=js_message("was updated") + js_null_data(),
        doc="8.2", doc_message='"Request PR-2026-0001 was updated. New total: 1,000.00."'),
    req("Cancel purchase request", "POST", "/api/purchase-requests/{{requestCancelId}}/cancel", 200,
        tests=js_message("was cancelled"),
        doc="8.3", doc_message='"Request PR-2026-0001 was cancelled."'),
]
emp_folder = folder("05 - Employee", emp,
                    "Endpoints with [Authorize(Roles = Employee)]. Bearer {{employeeToken}}. The Employee account must report to the Manager account.",
                    auth="employeeToken")
tag_folder("05 - Employee", start)

# ================================================================== 06 - Manager

start = len(expected_rows)
mgr = [
    req("Team pending requests", "GET", "/api/approvals/pending", 200,
        tests=js_message("waiting for your decision") + js_array("requestId", "requestApproveId"),
        doc="9.1", doc_message='"1 request(s) waiting for your decision."'),
    req("Team requests (paged)", "GET", "/api/approvals/team", 200, query=[("page", "1"), ("pageSize", "10")],
        tests=js_message("request(s); page") + js_fields("items", "page", "pageSize", "totalCount", "totalPages") + js_value("page", 1),
        desc="Not in API_ENDPOINTS.md.", doc="", doc_message=""),
    req("Get request for approval", "GET", "/api/approvals/{{requestApproveId}}", 200,
        tests=js_message("Request details.") + js_fields("requestNumber", "status", "items") + js_equals("requestId", "requestApproveId"),
        doc="9.2", doc_message='"Request details."'),
    req("Approve request", "POST", "/api/approvals/{{requestApproveId}}/approve", 200,
        body={"comments": "Approved by the Postman run."},
        tests=js_message("was approved"),
        desc="Approval also takes the items out of stock.",
        doc="9.3", doc_message='"Request PR-2026-0001 from Anil Sharma was approved."'),
    req("Reject request", "POST", "/api/approvals/{{requestRejectId}}/reject", 200,
        body={"comments": "Rejected by the Postman run."},
        tests=js_message("was rejected"),
        doc="9.4", doc_message='"Request PR-2026-0001 from Anil Sharma was rejected."'),
    req("My decisions", "GET", "/api/approvals/my-decisions", 200,
        tests=js_message("decision(s)") + js_array("requestId", "requestApproveId") + [
            'const approved = (body.data || []).find(function (r) { return String(r.requestId) === String(pm.collectionVariables.get("requestApproveId")); });',
            'pm.test("The approved request shows as Approved", function () { pm.expect(approved && approved.status).to.eql("Approved"); });'],
        doc="9.5", doc_message='"4 decision(s)."'),
    req("My team", "GET", "/api/users/my-team", 200,
        tests=js_message("team member(s)") + js_array("userId", "employeeUserId"),
        doc="3.7", doc_message='"3 team member(s)."'),
    req("Update team member (test Employee)", "PUT", "/api/users/my-team/{{createdEmployeeId}}", 200,
        body={"firstName": "Postman", "lastName": "Emp{{runId}}c", "email": "pm.emp.{{runId}}@techwave.com"},
        tests=js_message("was updated") + js_fields("lastName") + js_equals("userId", "createdEmployeeId"),
        desc="Edits the test Employee the SystemAdmin folder created in this Manager's team.",
        doc="3.8", doc_message='"Anil Sharma was updated."'),
    req("Deactivate team member (test Employee)", "PATCH", "/api/users/{{createdEmployeeId}}/deactivate", 200,
        tests=js_message("is deactivated") + js_null_data(),
        doc="3.5", doc_message='"User 5 is deactivated."'),
    req("Reactivate team member (test Employee)", "PATCH", "/api/users/{{createdEmployeeId}}/reactivate", 200,
        tests=js_message("is active") + js_null_data(),
        doc="3.6", doc_message='"User 5 is active."'),
]
mgr_folder = folder("06 - Manager", mgr,
                    "Endpoints with [Authorize(Roles = Manager)] (and SystemAdmin,Manager). Bearer {{managerToken}}. Runs after the Employee folder, which raises the requests to decide.",
                    auth="managerToken")
tag_folder("06 - Manager", start)

# ================================================================== 07 - Negative

start = len(expected_rows)
neg = [
    req("Employee calls a SystemAdmin endpoint (GET /api/users)", "GET", "/api/users", 403, auth="employeeToken",
        tests=js_problem(403, "Your role is not allowed"), doc="0 (Status 403)", doc_message=""),
    req("Manager calls an InventoryAdmin endpoint (GET /api/categories)", "GET", "/api/categories", 403, auth="managerToken",
        tests=js_problem(403, "Your role is not allowed"), doc="0 (Status 403)", doc_message=""),
    req("InventoryAdmin calls a Manager endpoint (GET /api/approvals/pending)", "GET", "/api/approvals/pending", 403, auth="inventoryAdminToken",
        tests=js_problem(403, "Your role is not allowed"), doc="0 (Status 403)", doc_message=""),
    req("SystemAdmin calls an Employee endpoint (POST /api/purchase-requests)", "POST", "/api/purchase-requests", 403, auth="adminToken",
        body={"requiredDate": "{{requiredDate}}", "items": [{"productSupplierId": "{{offerId}}", "quantity": 1}]},
        tests=js_problem(403, "Your role is not allowed"), doc="0 (Status 403)", doc_message=""),
    req("Employee calls an InventoryAdmin endpoint (GET /api/stock/reorder-list)", "GET", "/api/stock/reorder-list", 403, auth="employeeToken",
        tests=js_problem(403, "Your role is not allowed"), doc="0 (Status 403)", doc_message=""),
    req("Employee calls set-preferred (role checked only in the service)", "POST", "/api/products/offers/{{offerId}}/set-preferred", 403, auth="employeeToken",
        tests=js_problem(403, "Only a InventoryAdmin"),
        desc="No [Authorize(Roles)] on this action, so the token check lets it through; the service refuses (UnauthorizedAccessException -> 403).",
        doc="", doc_message=""),
    req("No token: GET /api/account/profile", "GET", "/api/account/profile", 401, auth="none",
        tests=js_problem(401, "Please log in"), doc="0 (Status 401)", doc_message=""),
    req("No token: GET /api/users", "GET", "/api/users", 401, auth="none",
        tests=js_problem(401, "Please log in"), doc="0 (Status 401)", doc_message=""),
    req("No token: POST /api/purchase-orders", "POST", "/api/purchase-orders", 401, auth="none",
        body={"supplierId": "{{supplierId}}", "items": [{"productId": "{{productId}}", "quantityOrdered": 1}]},
        tests=js_problem(401, "Please log in"), doc="0 (Status 401)", doc_message=""),
    req("Invalid token: GET /api/products/catalog", "GET", "/api/products/catalog", 401,
        auth=None,
        tests=js_problem(401), doc="0 (Status 401)", doc_message=""),
]
# The invalid-token request sends a made-up bearer token.
neg[-1]["request"]["auth"] = {"type": "bearer", "bearer": [{"key": "token", "value": "not-a-real-token", "type": "string"}]}
neg_folder = folder("07 - Negative", neg,
                    "Wrong role must give 403; no token or a bad token must give 401. Each request sets its own auth.")
tag_folder("07 - Negative", start)

# ================================================================== collection

variables = [
    ("baseUrl", "https://localhost:7223"),
    ("adminUsername", "sadmin"), ("adminPassword", ""),
    ("inventoryAdminUsername", ""), ("inventoryAdminPassword", ""),
    ("managerUsername", ""), ("managerPassword", ""),
    ("employeeUsername", ""), ("employeePassword", ""),
    ("adminToken", ""), ("inventoryAdminToken", ""), ("managerToken", ""), ("employeeToken", ""),
    ("adminUserId", ""), ("inventoryAdminUserId", ""), ("managerUserId", ""), ("employeeUserId", ""),
    ("runId", ""), ("requiredDate", ""),
    ("categoryId", ""), ("supplierId", ""), ("supplier2Id", ""), ("productId", ""), ("offerId", ""), ("offer2Id", ""),
    ("purchaseOrderId", ""), ("purchaseOrder2Id", ""),
    ("requestApproveId", ""), ("requestCancelId", ""), ("requestRejectId", ""),
    ("createdManagerId", ""), ("createdEmployeeId", ""),
    ("profileFirstName", ""), ("profileLastName", ""), ("profileEmail", ""),
]

names = [r["name"] for r in expected_rows]
dupes = {n for n in names if names.count(n) > 1}
if dupes:
    raise SystemExit(f"Request names must be unique (the expected-results check looks rows up by name): {dupes}")

expected_for_postman = [
    {k: r[k] for k in ("name", "expectedStatus", "expectedMessageContains", "keyExpectedValues")} for r in expected_rows
]
expected_check = [
    "// ---- Expected results check (generated from expected-results.json; do not edit by hand).",
    "// Runs after every request: finds this request's row and checks status, message text and key values.",
    "const EXPECTED = " + json.dumps(expected_for_postman, separators=(",", ":")) + ";",
    "const row = EXPECTED.find(function (r) { return r.name === pm.info.requestName; });",
    "if (!row) {",
    '    pm.test("Expected results: a row exists for this request", function () { pm.expect.fail("No row named \'" + pm.info.requestName + "\' in expected-results.json"); });',
    "} else {",
    "    let actual = {};",
    "    try { actual = pm.response.json(); } catch (e) { }",
    '    pm.test("Expected results: status " + row.expectedStatus, function () { pm.response.to.have.status(row.expectedStatus); });',
    "    if (row.expectedMessageContains) {",
    '        pm.test("Expected results: message contains \'" + row.expectedMessageContains + "\'", function () {',
    "            pm.expect(String(actual.message || actual.detail || \"\")).to.include(row.expectedMessageContains);",
    "        });",
    "    }",
    "    Object.keys(row.keyExpectedValues).forEach(function (path) {",
    "        const want = row.keyExpectedValues[path];",
    "        const got = path.split('.').reduce(function (o, k) { return o === null || o === undefined ? undefined : o[k]; }, actual);",
    '        pm.test("Expected results: " + path + " is " + JSON.stringify(want), function () {',
    '            if (want === "<number>") { pm.expect(got).to.be.a("number"); }',
    '            else if (want === "<list>") { pm.expect(got).to.be.an("array"); }',
    "            else { pm.expect(got).to.eql(want); }",
    "        });",
    "    });",
    "}",
]

collection = {
    "info": {
        "_postman_id": str(uuid.uuid5(uuid.NAMESPACE_URL, "procurement-portal-api")),
        "name": "Procurement Portal API",
        "description": "Every JSON API endpoint of Procurement.Web, grouped by the role in its [Authorize(Roles = ...)]. "
                       "Run order: 00 - Login, then the folders in order, then 07 - Negative. See README.md.",
        "schema": "https://schema.getpostman.com/json/collection/v2.1.0/collection.json",
    },
    "item": [login_folder, public_folder, sa_folder, ia_folder, any_folder, emp_folder, mgr_folder, neg_folder],
    "variable": [{"key": k, "value": v, "type": "string"} for k, v in variables],
    "event": [{"listen": "test", "script": {"type": "text/javascript", "exec": expected_check}}],
}

(OUT / "ProcurementPortal.postman_collection.json").write_text(json.dumps(collection, indent=2), encoding="utf-8")
(OUT / "expected-results.json").write_text(json.dumps(expected_rows, indent=2), encoding="utf-8")
print(f"{len(expected_rows)} requests written to {OUT}")
