# Procurement Portal – Postman collection

This collection checks every JSON API endpoint in `Procurement.Web`. Each request tests three things:

- the status code
- the key fields of the response
- that the response arrives in under 2000 ms

## Files

| File | What it is |
|---|---|
| `ProcurementPortal.postman_collection.json` | The collection (Postman v2.1): 79 requests in 8 folders |
| `expected-results.json` | One row per request: folder, name, method, URL, expected status, the message and values given in `API_ENDPOINTS.md`, and the document section. These fields are empty where the document says nothing. Postman checks these rows on every run (see below). |
| `generate_collection.py` | Writes the collection and `expected-results.json` from one list of requests, so the two always match. |

## Before you run it

1. **Start the API.** Run the `https` profile of `Procurement.Web`, which serves `https://localhost:7223`. The app redirects HTTP to HTTPS, so keep `baseUrl` on https.
2. **Turn off SSL certificate verification** in Postman (*Settings → General*), because the local development certificate is self-signed. Alternatively, trust the certificate with `dotnet dev-certs https --trust`.
3. **Have one active user per role:**
   - **SystemAdmin:** created on the first start from the `SeedAdmin__*` values in `.env`. Its username is the first letter of the first name plus the last name (for example `sadmin`).
   - **InventoryAdmin, Manager, Employee:** create these as the SystemAdmin, in the web app or with `POST /api/users`.
   - **The Employee must report to the Manager.** The Employee folder raises requests and the Manager folder decides them.
4. **Change every temporary password first.** A user who still has a temporary password gets 403 on every endpoint except login and change-password. Log in once as each user and change the password, in the web app or with `POST /api/account/change-password`.

## Import

1. In Postman, select **Import** and choose `ProcurementPortal.postman_collection.json`.
2. Open the collection, select the **Variables** tab, and fill in the **Current value** of these variables:
   - `adminUsername`, `adminPassword`
   - `inventoryAdminUsername`, `inventoryAdminPassword`
   - `managerUsername`, `managerPassword`
   - `employeeUsername`, `employeePassword`
   - `baseUrl`, only if your API isn't at `https://localhost:7223`
3. Select **Save**.

Leave the other variables empty: the requests fill them in as they run. These include the tokens, the ids of the records each run creates, and `runId`.

## Run order

Run the whole collection with the **Collection Runner**, keeping the folders in the order shown:

1. **00 - Login.** Logs in as each role and saves the tokens into `adminToken`, `inventoryAdminToken`, `managerToken` and `employeeToken`. The SystemAdmin login also starts a new `runId`.
2. **The role folders, in order:**
   - **01 - Public:** login without a token (a wrong password gives 401, missing fields give 400).
   - **02 - SystemAdmin:** users, plus all purchase requests (read only). Creates a test Manager and a test Employee in your Manager's team.
   - **03 - InventoryAdmin:** categories, suppliers, products, supplier offers, purchase orders and stock. Creates the product and receives 12 units into stock.
   - **04 - Any logged-in user:** profile, change password and catalog, run as the Employee.
   - **05 - Employee:** raises three purchase requests, then updates and cancels one of them.
   - **06 - Manager:** approves one request and rejects one, then edits, deactivates and reactivates the test Employee.
3. **07 - Negative.** Calls protected endpoints with the wrong role (expects 403), and with no token or an invalid token (expects 401).

The folders depend on each other: later folders use ids saved by earlier ones, so run them in this order. To re-run a single folder, run **00 - Login** first so the tokens are fresh (they expire after 60 minutes).

## What a run changes

The collection works on real data, so run it against a development database:

- **New records every run:** a category, two suppliers, a product, two purchase orders, three purchase requests and two test users. Their names include `runId`, so they don't clash with earlier runs.
- **Nothing is deleted.** The API has no delete endpoints.
- **Your four accounts are left as they were:**
  - Your profile is saved back with the same values.
  - Change password is called with a wrong current password, so it returns 400 and changes nothing.
  - Deactivate and reactivate act only on the test users created by the run.

## How the expected results are checked in Postman

You don't import `expected-results.json` separately. The collection already contains a copy of it in a collection-level **Tests** script. That script runs after every request, finds the row with the request's name, and adds these tests (their names start with "Expected results:"):

- **Status:** the response status equals `expectedStatus`.
- **Message:** the response's `message` (or `detail`, for an error) contains `expectedMessageContains`. This is the fixed part of the documented message, because names and numbers differ from run to run.
- **Key values:** every entry in `keyExpectedValues` matches. `"<number>"` means the value must be a number (such as a new id), `"<list>"` means it must be a list, and any other value must be equal.

A request with no row in the file fails the test "Expected results: a row exists for this request".

**To change an expectation**, edit the request in `generate_collection.py` and run `python generate_collection.py` in this folder, then import the collection again. Don't edit `expected-results.json` by hand: Postman wouldn't see the change, and the next generator run would overwrite it.

## Reading the results

| Symptom | Likely cause |
|---|---|
| Every request after login returns 403, and the login test "Password already changed" fails | The user still has a temporary password. See step 4 above. |
| Login returns 401 | Wrong username or password in the variables, or the account is deactivated. |
| `Create purchase request` returns 409 "You don't have an active manager…" | The Employee account doesn't report to an active Manager. |
| A later folder fails with 404 or 400 | An earlier folder didn't run, or it failed, so an id variable is empty. |
| Every request fails with "Could not get response" | The API isn't running, or SSL verification is still on. |

## Differences between the code and API_ENDPOINTS.md

The collection is built from the controllers in `Procurement.Web/Controllers/Api`. `API_ENDPOINTS.md` was used only for the expected messages. The two disagree in these places:

- **Endpoints documented but not in the code:** `POST /api/stock/offers/{id}/stock-in`, `GET /api/deliveries/approved`, `POST /api/deliveries/{id}/deliver` and `GET /api/deliveries/delivered` don't exist; they would return 404, so the collection leaves them out. In the code, stock goes in when a purchase order is received and out when a request is approved.
- **Endpoints in the code but not documented:** `POST /api/products/offers/{id}/set-preferred` and `GET /api/approvals/team`. Their rows in `expected-results.json` have no message.
- **set-preferred has no role attribute:** unlike the other InventoryAdmin endpoints, it has no `[Authorize(Roles = InventoryAdmin)]`. Only the service checks the role, so another role gets 403 from the service, with the message "Only a InventoryAdmin can perform this action.", not the usual "Your role is not allowed to use this endpoint." The Negative folder tests this case. The XML summary above it also wrongly says "deactivates a supplier offer".
- **Approve message:** the document gives "…was approved." but the code returns "…was approved and its items were taken out of stock." The test only checks for "was approved", so it passes either way.
- **Email domain:** the document's examples use `@example.com`, but the API only accepts emails ending in `@techwave.com`. The collection uses `@techwave.com`.
- **Sample values:** the messages in `expected-results.json` are the document's samples ("ABC Traders", "PO-2026-0001"). Your run uses other names and numbers, so the tests check the fixed part of each message, such as "was created".
