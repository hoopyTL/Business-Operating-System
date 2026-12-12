# Hệ thống Quản trị Kinh doanh (QTKD) — Web API

Ứng dụng ASP.NET Core Web API quản lý khách hàng (`Customer`), hợp đồng (`Contract` + `ContractAttachment`), bảng giá (`PriceList` / `PriceItem`) và luồng trình duyệt hợp đồng (`US03`) kèm cưỡng chế các quy tắc nghiệp vụ `CTR-01`, `CTR-02`, `CTR-03` cho doanh nghiệp logistics, sử dụng Entity Framework Core và PostgreSQL.

## Yêu cầu môi trường

- .NET SDK `10.0` (kiểm tra bằng `dotnet --version`)
- EF Core CLI `dotnet-ef` (`dotnet tool install --global dotnet-ef`)
- Docker Desktop (hoặc PostgreSQL 16 cục bộ)

## 1. Khởi chạy PostgreSQL bằng Docker Compose

Sao chép tệp mẫu môi trường và khởi động container PostgreSQL (tự động tạo 2 database `qtkd_dev` và `qtkd_test`):

```bash
cp .env.example .env
# (Tùy chọn) Chỉnh sửa POSTGRES_PASSWORD trong .env — tệp .env được Git bỏ qua
docker compose up -d --wait
```

Kiểm tra container đang chạy:

```bash
docker compose ps
```

## 2. Cấu hình chuỗi kết nối (không lưu mật khẩu trên Git)

Sử dụng `dotnet user-secrets` cho môi trường phát triển cục bộ (khớp thông tin trong `.env`):

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Host=localhost;Port=5432;Database=qtkd_dev;Username=qtkd_user;Password=<POSTGRES_PASSWORD>" \
  --project src/QTKD.Api
```

Ngoài ra có thể cấu hình qua biến môi trường `ConnectionStrings__DefaultConnection` hoặc tệp `src/QTKD.Api/appsettings.Local.json` (đã nằm trong `.gitignore`).

## 3. Chạy Migration tạo bảng

```bash
dotnet ef database update --project src/QTKD.Api
```

Kiểm tra các bảng đã tạo trong PostgreSQL:

```bash
docker exec qtkd-postgres psql -U qtkd_user -d qtkd_dev -c "\dt"
```

## 4. Khởi động API

```bash
dotnet run --project src/QTKD.Api
```

Khi khởi chạy ở môi trường `Development`, ứng dụng tự động nạp dữ liệu mẫu (nếu database đang trống):
- 2 khách hàng (`KH-2026-001` — Công ty Minh Phát, `KH-2026-002` — Công ty TNHH Vận Tải Biển Đông)
- 1 hợp đồng ở trạng thái `Draft` (`HD-2026-018`) kèm 1 tệp đính kèm mẫu
- 1 bảng giá có 2 hạng mục dịch vụ (`CONT-20FT`, `WAREHOUSE-DAY`)

Mở Swagger UI tại `http://localhost:5014/swagger` (cổng mặc định trong `Properties/launchSettings.json`).

## 5. Kiểm thử luồng nghiệp vụ đầy đủ

### 5.1. Luồng US03: Tạo Customer -> Tạo Contract Draft -> Submit lỗi (CTR-02) -> Bổ sung -> Submit thành công -> Kiểm tra Double-Submit & CTR-01/CTR-03

```bash
# 1. Tạo khách hàng mới (HTTP 201)
curl -i -s -X POST http://localhost:5014/api/customers \
  -H "Content-Type: application/json" \
  -d '{"code":"KH-2026-003","name":"Công ty Logistics Phương Nam","taxCode":"0315556677","address":"TP.HCM","representative":"Lê Hoàng Nam","contactInfo":"sales@phuongnam.vn"}'

# 2. Tạo hợp đồng ở trạng thái Draft nhưng còn thiếu TotalValue (> 0), ServiceTerms và Attachment (HTTP 201)
curl -i -s -X POST http://localhost:5014/api/contracts \
  -H "Content-Type: application/json" \
  -d '{"contractNo":"HD-2026-019","customerId":3,"startDate":"2026-06-01","endDate":"2027-05-31","totalValue":0,"paymentTerms":"Net 30","serviceTerms":null}'

# 3. Thử chuyển Draft thẳng sang Approved qua PUT -> bị chặn theo CTR-03 (HTTP 422)
curl -i -s -X PUT http://localhost:5014/api/contracts/2 \
  -H "Content-Type: application/json" \
  -d '{"contractNo":"HD-2026-019","customerId":3,"startDate":"2026-06-01","endDate":"2027-05-31","totalValue":0,"paymentTerms":"Net 30","serviceTerms":null,"status":"Approved"}'

# 4. Gửi trình duyệt khi còn thiếu dữ liệu -> bị từ chối theo CTR-02, DB giữ nguyên Draft (HTTP 422)
curl -i -s -X POST http://localhost:5014/api/contracts/2/submit

# 5. Bổ sung TotalValue, ServiceTerms và tệp đính kèm (HTTP 200 & HTTP 201)
curl -i -s -X PUT http://localhost:5014/api/contracts/2 \
  -H "Content-Type: application/json" \
  -d '{"contractNo":"HD-2026-019","customerId":3,"startDate":"2026-06-01","endDate":"2027-05-31","totalValue":850000000,"paymentTerms":"Net 30","serviceTerms":"Dịch vụ vận chuyển container tuyến Nam-Bắc"}'

curl -i -s -X POST http://localhost:5014/api/contracts/2/attachments \
  -H "Content-Type: application/json" \
  -d '{"fileName":"HD-2026-019-draft.pdf","fileUrl":"/storage/contracts/HD-2026-019-draft.pdf"}'

# 6. Gửi lại trình duyệt kèm Idempotency-Key -> thành công, chuyển sang PendingApproval (HTTP 200)
curl -i -s -X POST http://localhost:5014/api/contracts/2/submit \
  -H "Idempotency-Key: sub-hd-2026-019-v1"

# 7. Gửi lặp cùng Idempotency-Key -> trả kết quả idempotent (HTTP 200, isIdempotentReplay=true, không ghi DB)
curl -i -s -X POST http://localhost:5014/api/contracts/2/submit \
  -H "Idempotency-Key: sub-hd-2026-019-v1"

# 8. Gửi lặp không có khóa hoặc khác khóa -> bị chặn xung đột (HTTP 409)
curl -i -s -X POST http://localhost:5014/api/contracts/2/submit

# 9. Thử sửa hợp đồng đang ở PendingApproval -> bị chặn theo CTR-01 (HTTP 422)
curl -i -s -X PUT http://localhost:5014/api/contracts/2 \
  -H "Content-Type: application/json" \
  -d '{"contractNo":"HD-2026-019","customerId":3,"startDate":"2026-06-01","endDate":"2027-05-31","totalValue":999000000,"paymentTerms":"Net 15","serviceTerms":"Thử sửa sau khi gửi"}'
```

### 5.2. Kiểm thử Pricing (`PriceList` & `PriceItem`)

```bash
# Tạo bảng giá mới (HTTP 201)
curl -i -s -X POST http://localhost:5014/api/pricelists \
  -H "Content-Type: application/json" \
  -d '{"name":"Bảng giá Logistics 2026 - Phương Nam","customerId":3,"contractId":2,"effectiveDate":"2026-06-01","endDate":"2027-05-31"}'

# Thêm hạng mục đơn giá hợp lệ (HTTP 201) và kiểm tra đơn giá <= 0 (HTTP 422)
curl -i -s -X POST http://localhost:5014/api/pricelists/2/items \
  -H "Content-Type: application/json" \
  -d '{"serviceCode":"CONT-40FT","serviceName":"Bốc xếp container 40ft","unit":"Container","unitPrice":2400000}'

curl -i -s -X POST http://localhost:5014/api/pricelists/2/items \
  -H "Content-Type: application/json" \
  -d '{"serviceCode":"BAD-ITEM","serviceName":"Đơn giá không hợp lệ","unit":"Container","unitPrice":0}'
```

### 5.3. Đối chiếu dữ liệu trong PostgreSQL

```bash
docker exec -it qtkd-postgres psql -U qtkd_user -d qtkd_dev \
  -c 'SELECT "Id", "Code", "Name", "Status" FROM customers ORDER BY "Id";' \
  -c 'SELECT "Id", "ContractNo", "CustomerId", "TotalValue", "Status", "SubmittedAt", "SubmissionKey" FROM contracts ORDER BY "Id";' \
  -c 'SELECT "Id", "ContractId", "FileName", "FileUrl" FROM contract_attachments ORDER BY "Id";' \
  -c 'SELECT "Id", "Name", "CustomerId", "ContractId", "EffectiveDate" FROM price_lists ORDER BY "Id";' \
  -c 'SELECT "Id", "PriceListId", "ServiceCode", "ServiceName", "Unit", "UnitPrice" FROM price_items ORDER BY "Id";'
```

## 6. Chạy kiểm thử tự động (xUnit)

Hệ thống tách riêng 2 project kiểm thử trong thư mục `tests/`:
- `tests/QTKD.UnitTests`: kiểm thử thuần C# cho các quy tắc nghiệp vụ `CTR-01`, `CTR-02`, `CTR-03` (không cần cơ sở dữ liệu).
- `tests/QTKD.IntegrationTests`: kiểm thử API kết hợp PostgreSQL thật trên database kiểm thử riêng **`qtkd_test`** (tự áp dụng migration, chạy ở môi trường `Testing` không auto-seed, có safety guard chặn chạy nhầm lên `qtkd_dev`, và làm sạch bảng trước mỗi test).

### 6.1. Chạy riêng Unit Tests (không cần Docker)

```bash
dotnet test tests/QTKD.UnitTests
```

### 6.2. Chạy Integration Tests trên database `qtkd_test`

Đảm bảo container PostgreSQL đang chạy (`docker compose up -d --wait`). Nếu cấu hình `ConnectionStrings:DefaultConnection` đã có sẵn trong `dotnet user-secrets` của `src/QTKD.Api`, `QTKD.IntegrationTests` sẽ tự động chuyển database sang `qtkd_test`. Bạn cũng có thể chỉ định tường minh chuỗi kết nối qua biến môi trường `QTKD_TEST_CONNECTION_STRING` (đặc biệt hữu ích khi đổi `POSTGRES_PORT` cục bộ, ví dụ `5433`):

```bash
QTKD_TEST_CONNECTION_STRING="Host=localhost;Port=5432;Database=qtkd_test;Username=qtkd_user;Password=<POSTGRES_PASSWORD>" \
  dotnet test tests/QTKD.IntegrationTests
```

### 6.3. Chạy toàn bộ test và xuất báo cáo TRX

```bash
dotnet test QTKD.sln

# Xuất riêng 2 file TRX vào docs/evidence/ (tránh ghi đè giữa 2 project test)
dotnet test tests/QTKD.UnitTests --results-directory docs/evidence --logger "trx;LogFileName=unit-tests.trx"
dotnet test tests/QTKD.IntegrationTests --results-directory docs/evidence --logger "trx;LogFileName=integration-tests.trx"
```

Chi tiết bảng kiểm thử `TC01–TC08`, thống kê Unit/Integration Tests và nhật ký các lỗi đã phát hiện & khắc phục được lưu tại `docs/test-report.md`.

### 6.4. Lưu ý vận hành và giới hạn phiên bản hiện tại

- **Xung đột cổng PostgreSQL `5432`:** Nếu máy cục bộ đã có tiến trình khác dùng cổng `5432`, chạy `POSTGRES_PORT=5433 docker compose up -d --wait` và cập nhật `Port=5433` trong `ConnectionStrings:DefaultConnection` / `QTKD_TEST_CONNECTION_STRING`.
- **Lỗi còn tồn tại:** Không còn lỗi chức năng trong phạm vi `Customer`, `Contract`, `ContractAttachment`, `US03 Submit` và `Pricing` (toàn bộ 67 test tự động đều đạt).
- **Giới hạn phạm vi:** Chưa triển khai luồng phê duyệt nhiều cấp (`Approval`), xác thực/phân quyền, lưu trữ file nhị phân, thanh toán (`Payment`) và giao diện web.

## 7. Kiểm tra chất lượng mã nguồn

```bash
dotnet format QTKD.sln --verify-no-changes
dotnet build QTKD.sln --no-incremental
```

## 8. Cấu trúc dự án và tài liệu

```text
.
├── QTKD.sln
├── .editorconfig
├── Directory.Build.props
├── compose.yaml
├── .env.example
├── docker/
│   └── init-db.sql
├── src/
│   └── QTKD.Api/
│       ├── Common/                  # Mẫu phản hồi chuẩn ApiResponse<T> & ApiErrorResponse
│       ├── Exceptions/              # Ngoại lệ ứng dụng ánh xạ 400 / 404 / 409 / 422
│       ├── Middleware/              # GlobalExceptionMiddleware xử lý lỗi tập trung
│       ├── Controllers/             # CustomersController, ContractsController, PriceListsController
│       ├── Services/                # CustomerService, ContractService, PricingService
│       ├── Domain/
│       │   ├── Entities/            # Entities thuần C#
│       │   ├── Enums/               # CustomerStatus, ContractStatus
│       │   └── Rules/               # Quy tắc nghiệp vụ ContractRules (CTR-01..03)
│       ├── DTOs/                    # Customers/, Contracts/, Pricing/
│       ├── Data/                    # QtkdDbContext, Fluent Configurations và Seed
│       └── Migrations/              # EF Core Migrations
├── tests/
│   ├── QTKD.UnitTests/              # Unit tests cho quy tắc CTR-01, CTR-02, CTR-03
│   └── QTKD.IntegrationTests/       # Integration tests TC01–TC08 & Pricing trên qtkd_test
└── docs/
    ├── api-specification.md         # Danh sách API, mẫu phản hồi/lỗi và request/response mẫu
    ├── business-rules.md            # Đặc tả US03, giả định CTR-02, giới hạn mô phỏng, bảng đối chiếu code
    ├── database-design.md           # Sơ đồ thành phần kiến trúc và ERD cơ sở dữ liệu
    ├── test-report.md               # Bảng kiểm thử TC01–TC08, thống kê test và nhật ký sửa lỗi
    ├── evidence/                    # Minh chứng API, PostgreSQL và kết quả TRX
    └── requirements/                # Tài liệu đề bài và yêu cầu nộp bài
```
