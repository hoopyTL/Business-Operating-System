# Hệ thống Quản trị Kinh doanh (QTKD) — Web API

Ứng dụng ASP.NET Core Web API quản lý khách hàng (`Customer`), hợp đồng (`Contract`), bảng giá (`PriceList`/`PriceItem`) và luồng trình duyệt hợp đồng cho doanh nghiệp logistics, sử dụng Entity Framework Core và PostgreSQL.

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

## 5. Kiểm thử các endpoint đọc dữ liệu

```bash
# Lấy danh sách khách hàng (HTTP 200)
curl -i -s http://localhost:5014/api/customers

# Lấy chi tiết hợp đồng theo Id (HTTP 200)
curl -i -s http://localhost:5014/api/contracts/1

# Kiểm tra trường hợp không tồn tại (HTTP 404)
curl -i -s http://localhost:5014/api/contracts/999
```

Đối chiếu trực tiếp với các bảng và dữ liệu trong PostgreSQL:

```bash
docker exec -it qtkd-postgres psql -U qtkd_user -d qtkd_dev \
  -c "\dt" \
  -c 'SELECT "Id", "Code", "Name", "TaxCode", "Status" FROM customers;' \
  -c 'SELECT "Id", "ContractNo", "CustomerId", "StartDate", "EndDate", "TotalValue", "Status" FROM contracts;' \
  -c 'SELECT "Id", "Name", "CustomerId", "ContractId", "EffectiveDate" FROM price_lists;' \
  -c 'SELECT "Id", "PriceListId", "ServiceCode", "ServiceName", "Unit", "UnitPrice" FROM price_items;'
```

## 6. Cấu trúc dự án

```text
.
├── QTKD.sln
├── compose.yaml
├── .env.example
├── docker/
│   └── init-db.sql
├── src/
│   └── QTKD.Api/
│       ├── Controllers/     # Tiếp nhận HTTP request và trả response
│       ├── Services/        # Xử lý nghiệp vụ
│       ├── Domain/          # Entities và Enums thuần C#
│       ├── DTOs/            # Dữ liệu vào/ra của API
│       ├── Data/            # QtkdDbContext, Fluent Configurations và Seed
│       └── Migrations/      # EF Core Migrations
└── docs/
    ├── database-design.md   # Sơ đồ thành phần và ERD cơ sở dữ liệu
    ├── evidence/            # Ảnh chụp kiểm chứng (Swagger, curl, PostgreSQL)
    │   ├── 01-swagger-ui-endpoints.png
    │   ├── 02-api-read-endpoints-curl.png
    │   └── 03-postgresql-schema-and-seed.png
    └── requirements/        # Tài liệu đề bài và yêu cầu nộp bài
```
