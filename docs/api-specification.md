# Đặc tả API — Hệ thống Quản trị Kinh doanh (QTKD)

Base URL cục bộ (môi trường Development): `http://localhost:5014`  
Swagger UI: `http://localhost:5014/swagger`  
Content-Type: `application/json`

---

## 1. Quy ước phản hồi chuẩn

Mọi endpoint trong hệ thống đều sử dụng chung một cấu trúc phản hồi thành công (`ApiResponse<T>`) và một cấu trúc phản hồi lỗi (`ApiErrorResponse`), kể cả lỗi binding/validation của ASP.NET Core và lỗi ràng buộc cơ sở dữ liệu.

### Phản hồi thành công (`200 OK` / `201 Created`)

```json
{
  "success": true,
  "message": "Contract submitted for approval successfully.",
  "data": {},
  "traceId": "0HNQIDOMQ9TO3:00000001"
}
```

### Phản hồi lỗi (`400` / `404` / `409` / `422` / `500`)

```json
{
  "success": false,
  "error": {
    "code": "CTR_02_SUBMIT_REQUIREMENTS_NOT_MET",
    "message": "Contract does not satisfy submission requirements (CTR-02).",
    "details": [
      {
        "field": "serviceTerms",
        "message": "ServiceTerms is required before submission (CTR-02)."
      }
    ]
  },
  "traceId": "0HNQIDOMQ9TO0:00000001"
}
```

### Bảng mã HTTP và mã lỗi chuẩn

| HTTP Status | Ý nghĩa | Các mã `error.code` tiêu biểu |
| :--- | :--- | :--- |
| `200 OK` | Đọc, cập nhật, xóa hoặc trình duyệt thành công (gồm cả idempotent replay) | — |
| `201 Created` | Tạo mới tài nguyên thành công (kèm header `Location` cho tài nguyên chính) | — |
| `400 Bad Request` | Dữ liệu đầu vào thiếu, sai định dạng, vượt độ dài, enum không hợp lệ hoặc lệch khóa `Idempotency-Key` với `submissionKey` | `VALIDATION_ERROR` |
| `404 Not Found` | Không tìm thấy tài nguyên theo `id` | `CUSTOMER_NOT_FOUND`, `CONTRACT_NOT_FOUND`, `CONTRACT_ATTACHMENT_NOT_FOUND`, `PRICE_LIST_NOT_FOUND` |
| `409 Conflict` | Trùng khóa duy nhất hoặc xung đột trạng thái trình duyệt | `CUSTOMER_CODE_ALREADY_EXISTS`, `CONTRACT_NO_ALREADY_EXISTS`, `CONTRACT_ALREADY_SUBMITTED`, `SUBMISSION_KEY_ALREADY_USED`, `INVALID_CONTRACT_STATUS_TRANSITION`, `PRICE_ITEM_SERVICE_CODE_EXISTS`, `RESOURCE_CONFLICT` |
| `422 Unprocessable Entity` | Vi phạm quy tắc nghiệp vụ (dữ liệu hợp cú pháp nhưng không thỏa điều kiện nghiệp vụ) | `CTR_01_CONTRACT_NOT_EDITABLE`, `CTR_02_SUBMIT_REQUIREMENTS_NOT_MET`, `CTR_03_DIRECT_APPROVAL_FORBIDDEN`, `CONTRACT_STATUS_CHANGE_NOT_ALLOWED_ON_UPDATE`, `CUSTOMER_NOT_ACTIVE`, `INVALID_EFFECTIVE_DATE_RANGE`, `INVALID_UNIT_PRICE`, `PRICE_LIST_CUSTOMER_CONTRACT_MISMATCH` |
| `500 Internal Server Error` | Lỗi hệ thống không mong đợi (không lộ stack trace) | `INTERNAL_SERVER_ERROR`, `DATABASE_ERROR` |

---

## 2. Danh sách tổng quan Endpoints

| Phân hệ | Method | Endpoint | Mô tả |
| :--- | :--- | :--- | :--- |
| Customer | `GET` | `/api/customers` | Danh sách khách hàng (hỗ trợ `?status=Active\|Suspended`) |
| Customer | `GET` | `/api/customers/{id}` | Chi tiết một khách hàng |
| Customer | `POST` | `/api/customers` | Tạo mới khách hàng (mặc định `Active`) |
| Customer | `PUT` | `/api/customers/{id}` | Cập nhật thông tin và trạng thái khách hàng |
| Contract | `GET` | `/api/contracts` | Danh sách hợp đồng (hỗ trợ `?customerId=&status=`) |
| Contract | `GET` | `/api/contracts/{id}` | Chi tiết hợp đồng kèm khách hàng và danh sách tệp đính kèm |
| Contract | `POST` | `/api/contracts` | Tạo hợp đồng mới ở trạng thái `Draft` |
| Contract | `PUT` | `/api/contracts/{id}` | Cập nhật hợp đồng (cưỡng chế `CTR-01`, `CTR-03`) |
| Contract | `POST` | `/api/contracts/{id}/attachments` | Bổ sung tệp đính kèm cho hợp đồng (cưỡng chế `CTR-01`) |
| Contract | `DELETE` | `/api/contracts/{id}/attachments/{attachmentId}` | Xóa tệp đính kèm khỏi hợp đồng (cưỡng chế `CTR-01`) |
| Contract (US03) | `POST` | `/api/contracts/{id}/submit` | Gửi hợp đồng trình duyệt (`CTR-02`, `CTR-03`, chống submit lặp) |
| Pricing | `GET` | `/api/pricelists` | Danh sách bảng giá (hỗ trợ `?customerId=&contractId=`) |
| Pricing | `GET` | `/api/pricelists/{id}` | Chi tiết bảng giá kèm danh sách `PriceItem` |
| Pricing | `POST` | `/api/pricelists` | Tạo bảng giá mới |
| Pricing | `GET` | `/api/pricelists/{id}/items` | Danh sách hạng mục đơn giá thuộc bảng giá |
| Pricing | `POST` | `/api/pricelists/{id}/items` | Thêm hạng mục đơn giá mới vào bảng giá |

---

## 3. Chi tiết Endpoints và Request/Response mẫu

### 3.1. Customer

#### `POST /api/customers`

Tạo khách hàng mới. Kiểm tra `code` (<= 50), `name` (<= 200) bắt buộc và `code` duy nhất (không phân biệt hoa thường).

Request mẫu:

```json
{
  "code": "KH-2026-003",
  "name": "Công ty Cổ phần Logistics Phương Nam",
  "taxCode": "0315556677",
  "address": "88 Võ Văn Kiệt, Quận 1, TP.HCM",
  "representative": "Lê Hoàng Nam",
  "contactInfo": "sales@phuongnamlogistics.vn | 028-3822-9988"
}
```

Response thành công (`201 Created`):

```json
{
  "success": true,
  "message": "Customer created successfully.",
  "data": {
    "id": 3,
    "code": "KH-2026-003",
    "name": "Công ty Cổ phần Logistics Phương Nam",
    "taxCode": "0315556677",
    "address": "88 Võ Văn Kiệt, Quận 1, TP.HCM",
    "representative": "Lê Hoàng Nam",
    "contactInfo": "sales@phuongnamlogistics.vn | 028-3822-9988",
    "status": "Active",
    "createdAt": "2026-12-05T01:30:00Z",
    "updatedAt": null
  },
  "traceId": "0HNQID000001:00000001"
}
```

Response lỗi thiếu trường bắt buộc (`400 Bad Request`):

```json
{
  "success": false,
  "error": {
    "code": "VALIDATION_ERROR",
    "message": "Customer data is invalid.",
    "details": [
      {
        "field": "name",
        "message": "Customer name is required."
      }
    ]
  },
  "traceId": "0HNQID000002:00000001"
}
```

#### `PUT /api/customers/{id}`

Cập nhật thông tin khách hàng. Trường `status` tùy chọn (`Active` hoặc `Suspended`).

Request mẫu:

```json
{
  "code": "KH-2026-003",
  "name": "Công ty Cổ phần Logistics Phương Nam",
  "taxCode": "0315556677",
  "address": "88 Võ Văn Kiệt, Quận 1, TP.HCM",
  "representative": "Lê Hoàng Nam",
  "contactInfo": "sales@phuongnamlogistics.vn | 028-3822-9988",
  "status": "Suspended"
}
```

---

### 3.2. Contract và Attachments

#### `POST /api/contracts`

Tạo hợp đồng mới, luôn khởi tạo ở trạng thái `Draft`. Chặn ngay nếu `customerId` không tồn tại (`404`), khách hàng đang `Suspended` (`422`), `endDate <= startDate` (`422`), `totalValue < 0` (`400`) hoặc trùng `contractNo` (`409`). Cho phép lưu `Draft` khi `serviceTerms` rỗng, `totalValue == 0` hoặc chưa có `attachments` để bổ sung trước khi trình duyệt.

Request mẫu (tạo bản nháp thiếu điều kiện trình duyệt):

```json
{
  "contractNo": "HD-2026-019",
  "customerId": 3,
  "startDate": "2026-06-01",
  "endDate": "2027-05-31",
  "totalValue": 0,
  "paymentTerms": "Thanh toán trong 30 ngày kể từ ngày xuất hóa đơn VAT.",
  "serviceTerms": null,
  "attachments": []
}
```

Response thành công (`201 Created`):

```json
{
  "success": true,
  "message": "Contract created successfully.",
  "data": {
    "id": 2,
    "contractNo": "HD-2026-019",
    "customerId": 3,
    "customerCode": "KH-2026-003",
    "customerName": "Công ty Cổ phần Logistics Phương Nam",
    "startDate": "2026-06-01",
    "endDate": "2027-05-31",
    "totalValue": 0,
    "paymentTerms": "Thanh toán trong 30 ngày kể từ ngày xuất hóa đơn VAT.",
    "serviceTerms": null,
    "status": "Draft",
    "submittedAt": null,
    "submissionKey": null,
    "createdAt": "2026-12-05T01:31:00Z",
    "updatedAt": null,
    "attachments": []
  },
  "traceId": "0HNQID000003:00000001"
}
```

#### `PUT /api/contracts/{id}`

Cập nhật hợp đồng mà không xóa danh sách tệp đính kèm hiện có.
- Cưỡng chế `CTR-01`: chỉ cho sửa khi trạng thái là `Draft` hoặc `RevisionRequested`.
- Cưỡng chế `CTR-03`: nếu gửi kèm `"status": "Approved"` khi hợp đồng đang `Draft`, hệ thống từ chối bằng `422` (`CTR_03_DIRECT_APPROVAL_FORBIDDEN`).

Request mẫu bổ sung thông tin trước khi trình duyệt:

```json
{
  "contractNo": "HD-2026-019",
  "customerId": 3,
  "startDate": "2026-06-01",
  "endDate": "2027-05-31",
  "totalValue": 850000000,
  "paymentTerms": "Thanh toán trong 30 ngày kể từ ngày xuất hóa đơn VAT.",
  "serviceTerms": "Dịch vụ vận chuyển container đường bộ và lưu bãi tại TP.HCM."
}
```

Response lỗi khi thử sửa hợp đồng đã ở `PendingApproval` (`422 Unprocessable Entity`, `CTR-01`):

```json
{
  "success": false,
  "error": {
    "code": "CTR_01_CONTRACT_NOT_EDITABLE",
    "message": "Contract in status 'PendingApproval' cannot be modified (CTR-01). Only Draft or RevisionRequested contracts are editable.",
    "details": [
      {
        "field": "status",
        "message": "Contract in status 'PendingApproval' cannot be modified (CTR-01). Only Draft or RevisionRequested contracts are editable."
      }
    ]
  },
  "traceId": "0HNQID000004:00000001"
}
```

Response lỗi khi thử chuyển thẳng `Draft` sang `Approved` (`422 Unprocessable Entity`, `CTR-03`):

```json
{
  "success": false,
  "error": {
    "code": "CTR_03_DIRECT_APPROVAL_FORBIDDEN",
    "message": "Cannot transition contract directly from Draft to Approved (CTR-03). Submit the contract to PendingApproval first.",
    "details": [
      {
        "field": "status",
        "message": "Cannot transition contract directly from Draft to Approved (CTR-03). Submit the contract to PendingApproval first."
      }
    ]
  },
  "traceId": "0HNQID000005:00000001"
}
```

#### `POST /api/contracts/{id}/attachments` và `DELETE /api/contracts/{id}/attachments/{attachmentId}`

Thêm hoặc xóa metadata tệp đính kèm thuộc hợp đồng. Cả hai thao tác đều kiểm tra `CTR-01` (`Draft` hoặc `RevisionRequested`).

Request mẫu (`POST /api/contracts/{id}/attachments`):

```json
{
  "fileName": "HD-2026-019-draft.pdf",
  "fileUrl": "/storage/contracts/HD-2026-019-draft.pdf"
}
```

Response thành công (`201 Created`):

```json
{
  "success": true,
  "message": "Contract attachment added successfully.",
  "data": {
    "id": 2,
    "fileName": "HD-2026-019-draft.pdf",
    "fileUrl": "/storage/contracts/HD-2026-019-draft.pdf",
    "uploadedAt": "2026-12-05T01:32:00Z"
  },
  "traceId": "0HNQID000006:00000001"
}
```

---

### 3.3. US03 — Gửi hợp đồng trình duyệt (`POST /api/contracts/{id}/submit`)

Hỗ trợ gửi khóa chống lặp tùy chọn qua header `Idempotency-Key` (ưu tiên) hoặc body JSON `{ "submissionKey": "..." }`. Có thể gọi không cần body.

#### Trường hợp 1: Thiếu điều kiện `CTR-02` (`422 Unprocessable Entity`, giữ nguyên `Draft`)

```json
{
  "success": false,
  "error": {
    "code": "CTR_02_SUBMIT_REQUIREMENTS_NOT_MET",
    "message": "Contract does not satisfy submission requirements (CTR-02).",
    "details": [
      {
        "field": "totalValue",
        "message": "TotalValue must be greater than 0 before submission (CTR-02)."
      },
      {
        "field": "serviceTerms",
        "message": "ServiceTerms is required before submission (CTR-02)."
      },
      {
        "field": "attachments",
        "message": "At least one valid contract attachment is required before submission (CTR-02)."
      }
    ]
  },
  "traceId": "0HNQID000007:00000001"
}
```

#### Trường hợp 2: Đủ điều kiện (`200 OK`, chuyển `Draft` -> `PendingApproval`)

Header: `Idempotency-Key: sub-hd-2026-019-v1`

```json
{
  "success": true,
  "message": "Contract submitted for approval successfully.",
  "data": {
    "contractId": 2,
    "contractNo": "HD-2026-019",
    "previousStatus": "Draft",
    "currentStatus": "PendingApproval",
    "submittedAt": "2026-12-05T01:33:00Z",
    "submissionKey": "sub-hd-2026-019-v1",
    "isIdempotentReplay": false,
    "approvalSimulationNote": "Approval workflow is simulated in the current phase: the contract is validated and transitioned to PendingApproval without creating multi-level approval tasks."
  },
  "traceId": "0HNQID000008:00000001"
}
```

#### Trường hợp 3: Gửi lặp lần 2 cùng `Idempotency-Key` (`200 OK`, idempotent replay, không ghi DB)

```json
{
  "success": true,
  "message": "Contract was already submitted with the same submission key (idempotent replay).",
  "data": {
    "contractId": 2,
    "contractNo": "HD-2026-019",
    "previousStatus": "PendingApproval",
    "currentStatus": "PendingApproval",
    "submittedAt": "2026-12-05T01:33:00Z",
    "submissionKey": "sub-hd-2026-019-v1",
    "isIdempotentReplay": true,
    "approvalSimulationNote": "Approval workflow is simulated in the current phase: the contract is validated and transitioned to PendingApproval without creating multi-level approval tasks."
  },
  "traceId": "0HNQID000009:00000001"
}
```

#### Trường hợp 4: Gửi lặp lần 2 không có khóa hoặc khác khóa (`409 Conflict`, không đổi dữ liệu)

```json
{
  "success": false,
  "error": {
    "code": "CONTRACT_ALREADY_SUBMITTED",
    "message": "Contract 'HD-2026-019' has already been submitted for approval.",
    "details": [
      {
        "field": "status",
        "message": "Contract is already in PendingApproval status."
      }
    ]
  },
  "traceId": "0HNQID000010:00000001"
}
```

---

### 3.4. Pricing (`PriceList` và `PriceItem`)

#### `POST /api/pricelists`

Tạo bảng giá mới. Kiểm tra `name` bắt buộc, `endDate >= effectiveDate` (nếu có), `customerId` tồn tại & `Active` (nếu có), `contractId` tồn tại và thuộc đúng `customerId` (nếu cùng truyền).

Request mẫu:

```json
{
  "name": "Bảng giá dịch vụ Logistics 2026 - Phương Nam",
  "customerId": 3,
  "contractId": 2,
  "effectiveDate": "2026-06-01",
  "endDate": "2027-05-31"
}
```

Response thành công (`201 Created`):

```json
{
  "success": true,
  "message": "Price list created successfully.",
  "data": {
    "id": 2,
    "name": "Bảng giá dịch vụ Logistics 2026 - Phương Nam",
    "customerId": 3,
    "customerName": "Công ty Cổ phần Logistics Phương Nam",
    "contractId": 2,
    "contractNo": "HD-2026-019",
    "effectiveDate": "2026-06-01",
    "endDate": "2027-05-31",
    "createdAt": "2026-12-05T01:35:00Z",
    "items": []
  },
  "traceId": "0HNQID000011:00000001"
}
```

#### `POST /api/pricelists/{id}/items`

Thêm hạng mục đơn giá vào bảng giá. Kiểm tra `PriceList` tồn tại (`404`), `serviceCode`/`serviceName`/`unit` bắt buộc (`400`), `unitPrice > 0` (`422`), và không trùng `serviceCode` trong cùng bảng giá (`409`).

Request mẫu:

```json
{
  "serviceCode": "CONT-40FT",
  "serviceName": "Bốc xếp container 40ft",
  "unit": "Container",
  "unitPrice": 2400000
}
```

Response lỗi đơn giá không hợp lệ (`422 Unprocessable Entity`):

```json
{
  "success": false,
  "error": {
    "code": "INVALID_UNIT_PRICE",
    "message": "UnitPrice must be greater than 0.",
    "details": [
      {
        "field": "unitPrice",
        "message": "UnitPrice must be greater than 0."
      }
    ]
  },
  "traceId": "0HNQID000012:00000001"
}
```
