# Thiết kế Kiến trúc & Cơ sở dữ liệu — QTKD API

## 1. Sơ đồ thành phần Solution

Solution `QTKD.sln` tổ chức theo kiến trúc phân tầng theo thư mục trong `src/QTKD.Api`, đảm bảo tách bạch rõ 4 lớp: API/Middleware, xử lý nghiệp vụ, quy tắc Domain và truy cập dữ liệu.

```mermaid
flowchart LR
    Client["Swagger / Postman / HTTP Client"] --> Middleware["Middleware\n(GlobalExceptionMiddleware)"]
    Middleware --> Controllers["Controllers\n(CustomersController, ContractsController, PriceListsController)"]
    Controllers --> Services["Services\n(CustomerService, ContractService, PricingService)"]
    Services --> Rules["Domain/Rules\n(ContractRules: CTR-01..03)"]
    Services --> Domain["Domain\n(Entities, Enums)"]
    Services --> Data["Data\n(QtkdDbContext, Configurations, Seed)"]
    Data --> Postgres[("PostgreSQL 16\nqtkd_dev")]
```

Nguyên tắc phụ thuộc:
- `Middleware/` xử lý tập trung các ngoại lệ ứng dụng (`AppException`) và lỗi ràng buộc cơ sở dữ liệu sang `ApiErrorResponse` chuẩn.
- `Controllers/` chỉ nhận HTTP request, gọi `Services/` và bọc kết quả trong `ApiResponse<T>`; không truy cập trực tiếp `QtkdDbContext`.
- `Domain/` chứa Entities, Enums và lớp quy tắc thuần `ContractRules` (`CTR-01`, `CTR-02`, `CTR-03`), không phụ thuộc EF Core hay ASP.NET Core.
- `Data/` cấu hình ánh xạ bảng, khóa chính, khóa ngoại và index bằng Fluent API (`IEntityTypeConfiguration<T>`).

## 2. Sơ đồ thực thể quan hệ (ERD)

```mermaid
erDiagram
    customers ||--o{ contracts : "has"
    customers ||--o{ price_lists : "optional_scope"
    contracts ||--o{ contract_attachments : "has"
    contracts ||--o{ price_lists : "optional_scope"
    price_lists ||--o{ price_items : "contains"

    customers {
        int Id PK
        varchar Code UK
        varchar Name
        varchar TaxCode
        varchar Address
        varchar Representative
        varchar ContactInfo
        varchar Status
        timestamptz CreatedAt
        timestamptz UpdatedAt
    }

    contracts {
        int Id PK
        varchar ContractNo UK
        int CustomerId FK
        date StartDate
        date EndDate
        numeric TotalValue
        varchar PaymentTerms
        varchar ServiceTerms
        varchar Status
        timestamptz SubmittedAt
        varchar SubmissionKey UK
        timestamptz CreatedAt
        timestamptz UpdatedAt
    }

    contract_attachments {
        int Id PK
        int ContractId FK
        varchar FileName
        varchar FileUrl
        timestamptz UploadedAt
    }

    price_lists {
        int Id PK
        varchar Name
        int CustomerId FK
        int ContractId FK
        date EffectiveDate
        date EndDate
        timestamptz CreatedAt
    }

    price_items {
        int Id PK
        int PriceListId FK
        varchar ServiceCode
        varchar ServiceName
        varchar Unit
        numeric UnitPrice
    }
```

## 3. Ràng buộc toàn vẹn chính

| Bảng | Khóa chính & Unique | Khóa ngoại & Hành vi xóa | Ghi chú |
| :--- | :--- | :--- | :--- |
| `customers` | PK `Id`; UNIQUE `Code` | — | `Status` lưu dạng chuỗi (`Active`, `Suspended`) |
| `contracts` | PK `Id`; UNIQUE `ContractNo`; Filtered UNIQUE `SubmissionKey` (khi khác `NULL`) | FK `CustomerId` -> `customers(Id)` (`RESTRICT`) | `Status` lưu dạng chuỗi (`Draft`, `PendingApproval`, `RevisionRequested`, `Approved`, `Rejected`, `Cancelled`); `TotalValue` kiểu `numeric(18,2)` |
| `contract_attachments` | PK `Id` | FK `ContractId` -> `contracts(Id)` (`CASCADE`) | Lưu danh sách tệp đính kèm phục vụ kiểm tra điều kiện trình duyệt |
| `price_lists` | PK `Id`; Index `(CustomerId, EffectiveDate)` | FK `CustomerId` -> `customers(Id)` (`SET NULL`); FK `ContractId` -> `contracts(Id)` (`SET NULL`) | Hỗ trợ gắn bảng giá theo khách hàng hoặc hợp đồng |
| `price_items` | PK `Id`; UNIQUE `(PriceListId, ServiceCode)` | FK `PriceListId` -> `price_lists(Id)` (`CASCADE`) | `UnitPrice` kiểu `numeric(18,2)` |
