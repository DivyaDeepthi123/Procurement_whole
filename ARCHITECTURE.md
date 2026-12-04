## Layered Architecture

```mermaid
%%{init: {'theme': 'neutral'}}%%
flowchart TB
    Browser["Browser"]
    Web["Procurement.Web (MVC)<br/>Controllers · Razor Views · ViewModels · Identity"]
    Business["Procurement.Business<br/>Service Interfaces · Service Implementations"]
    Data["Procurement.Data<br/>DbContext · Repositories · Migrations"]
    DB[("SQL Server")]
    Models["Procurement.Models<br/>Entities · DTOs · Enums"]
    Tests["Procurement.Tests<br/>xUnit · Moq"]

    Browser --> Web
    Web --> Business
    Business --> Data
    Data --> DB
    Web -.-> Models
    Business -.-> Models
    Data -.-> Models
    Tests -.-> Business
    Tests -.-> Models
```

## Layer Responsibilities

| Layer | Project | Responsibilities | Must Not |
|---|---|---|---|
| MVC | Procurement.Web | Handle HTTP requests, authentication and role authorization, model validation, map DTOs to ViewModels, render Razor views, expose REST APIs, global exception handling, logging | Contain business rules or access DbContext directly |
| Business | Procurement.Business | Business rules and workflows: request creation, total cost calculation, approve/reject/cancel rules, stock validation, low-stock checks, dashboard and report logic | Reference Web, ViewModels or HttpContext |
| Data | Procurement.Data | AppDbContext, entity configuration, keys, indexes, constraints, repositories, Unit of Work, migrations, seed data, audit fields | Contain business rules or return ViewModels |
| Models | Procurement.Models | Entities, DTOs, enums, shared contracts | Reference any other project |
| Tests | Procurement.Tests | Unit tests for services and workflow rules, success and failure cases, using mocked repositories | Be referenced by any other project |

## Layer Dependencies

| Project | References |
|---|---|
| Procurement.Web | Procurement.Business, Procurement.Models (Procurement.Data only for DI registration) |
| Procurement.Business | Procurement.Data, Procurement.Models |
| Procurement.Data | Procurement.Models |
| Procurement.Models | None |
| Procurement.Tests | Procurement.Business, Procurement.Data, Procurement.Models |

## Database Architecture

```mermaid
%%{init: {'theme': 'neutral'}}%%
erDiagram
    Users ||--o{ UserRoles : has
    Roles ||--o{ UserRoles : has
    Categories ||--o{ Products : contains
    Suppliers ||--o{ Products : supplies
    Users ||--o{ PurchaseRequests : creates
    PurchaseRequests ||--|{ PurchaseRequestItems : contains
    Products ||--o{ PurchaseRequestItems : "requested in"
    PurchaseRequests ||--o{ ApprovalHistory : has
    Users ||--o{ ApprovalHistory : "acts on"
    Products ||--o{ InventoryTransactions : has

    Users {
        string Id PK
        string UserName
        string Email
        string PasswordHash
        string FullName
        string Department
        bool IsActive
    }
    Roles {
        string Id PK
        string Name
    }
    UserRoles {
        string UserId PK, FK
        string RoleId PK, FK
    }
    Categories {
        int Id PK
        string Name UK
        string Description
        bool IsActive
    }
    Suppliers {
        int Id PK
        string Name
        string ContactPerson
        string Email
        string Phone
        string Address
        bool IsActive
    }
    Products {
        int Id PK
        string Name
        string SKU UK
        string Description
        decimal Price
        int Quantity
        int ReorderLevel
        int CategoryId FK
        int SupplierId FK
        bool IsActive
    }
    PurchaseRequests {
        int Id PK
        string RequestNumber UK
        string RequestedById FK
        string Status
        decimal TotalEstimatedCost
        datetime SubmittedAt
    }
    PurchaseRequestItems {
        int Id PK
        int PurchaseRequestId FK
        int ProductId FK
        int Quantity
        decimal UnitPrice
        decimal LineTotal
    }
    ApprovalHistory {
        int Id PK
        int PurchaseRequestId FK
        string ActionById FK
        string Action
        string Comments
        datetime ActionDate
    }
    InventoryTransactions {
        int Id PK
        int ProductId FK
        string Type
        int Quantity
        string Reference
        datetime CreatedAt
    }
```
