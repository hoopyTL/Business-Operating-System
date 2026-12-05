# Quy tắc Nghiệp vụ, US03 và Bảng Đối chiếu Mã nguồn — QTKD API

## 1. Đặc tả US03 — Gửi hợp đồng trình duyệt

- **Vai trò:** Nhân viên Kinh doanh.
- **Mục tiêu:** Gửi hợp đồng đã chuẩn bị đầy đủ thông tin và hồ sơ đính kèm sang trạng thái chờ phê duyệt (`PendingApproval`), đảm bảo mọi điều kiện nghiệp vụ được kiểm tra chặt chẽ trước khi lưu.
- **Endpoint:** `POST /api/contracts/{id}/submit`.

### Vòng đời trạng thái hợp đồng

```mermaid
stateDiagram-v2
    [*] --> Draft : POST /api/contracts
    Draft --> PendingApproval : POST /api/contracts/{id}/submit (CTR-02 pass)
    RevisionRequested --> PendingApproval : POST /api/contracts/{id}/submit (CTR-02 pass)
    PendingApproval --> Approved : Approval phase (ngoài phạm vi hiện tại)
    PendingApproval --> RevisionRequested : Approval phase (ngoài phạm vi hiện tại)
    PendingApproval --> Rejected : Approval phase (ngoài phạm vi hiện tại)
    Draft --> Cancelled : Hủy nháp (tương lai)
    RevisionRequested --> Cancelled : Hủy hợp đồng (tương lai)
```

### Điều kiện tiên quyết, kết quả và các trường hợp từ chối

| Hạng mục | Quy định chi tiết |
| :--- | :--- |
| **Trạng thái nguồn hợp lệ** | `Draft` hoặc `RevisionRequested` (cho phép gửi lại sau khi chỉnh sửa theo yêu cầu điều chỉnh). |
| **Trạng thái đích sau khi gửi** | Duy nhất `PendingApproval` (cập nhật `SubmittedAt = UTC now`, `SubmissionKey`, `UpdatedAt`). Không bao giờ chuyển thẳng sang `Approved`. |
| **Điều kiện phải thỏa (`CTR-02`)** | (1) `Customer` tồn tại và `Status == Active`; (2) `StartDate < EndDate`; (3) `TotalValue > 0`; (4) `ServiceTerms` khác rỗng; (5) Có ít nhất 1 `ContractAttachment` có `FileName` và `FileUrl` hợp lệ. |
| **Trường hợp phải từ chối** | - Không tìm thấy hợp đồng -> `404 Not Found`.<br>- Hợp đồng đã ở `PendingApproval` nhưng không gửi hoặc gửi khác `Idempotency-Key`/`submissionKey` -> `409 Conflict` (`CONTRACT_ALREADY_SUBMITTED`), dữ liệu giữ nguyên.<br>- Hợp đồng đang ở `Approved`, `Rejected`, `Cancelled` -> `409 Conflict` (`INVALID_CONTRACT_STATUS_TRANSITION`).<br>- Thiếu bất kỳ điều kiện `CTR-02` nào -> `422 Unprocessable Entity` (`CTR_02_SUBMIT_REQUIREMENTS_NOT_MET`), trả đủ danh sách mục thiếu và giữ nguyên bản ghi trong PostgreSQL.<br>- Khóa `SubmissionKey` đã được sử dụng cho một hợp đồng khác -> `409 Conflict` (`SUBMISSION_KEY_ALREADY_USED`). |

---

## 2. Quy tắc nghiệp vụ cốt lõi (`CTR-01`, `CTR-02`, `CTR-03`)

| Mã quy tắc | Ý nghĩa nghiệp vụ | Cách hệ thống cưỡng chế | Cách kiểm tra |
| :--- | :--- | :--- | :--- |
| **CTR-01** | Chỉ cho phép chỉnh sửa hợp đồng ở trạng thái `Draft` hoặc `RevisionRequested`. | `ContractRules.ValidateCanEdit(status)` được gọi trước khi xử lý `PUT /api/contracts/{id}`, `POST /api/contracts/{id}/attachments` và `DELETE /api/contracts/{id}/attachments/{attachmentId}`. | Gửi `PUT` hoặc thêm/xóa tệp trên hợp đồng ở `PendingApproval` -> trả `422` (`CTR_01_CONTRACT_NOT_EDITABLE`), dữ liệu trong DB không đổi. |
| **CTR-02** | Chỉ cho phép trình duyệt khi `Customer`, ngày hiệu lực và nội dung/tệp bắt buộc đều hợp lệ. | `ContractRules.ValidateForSubmit(contract)` đánh giá độc lập toàn bộ 5 điều kiện và trả đầy đủ danh sách vi phạm trước khi thay đổi trạng thái. | Gửi `POST /submit` khi thiếu `ServiceTerms`, thiếu `Attachments`, `TotalValue <= 0`, hoặc `Customer` bị `Suspended` -> trả `422` (`CTR_02_SUBMIT_REQUIREMENTS_NOT_MET`), trạng thái vẫn là `Draft`. |
| **CTR-03** | Không được chuyển thẳng hợp đồng từ `Draft` sang `Approved`. | `ContractRules.ValidateStatusTransition(current, target)` chặn tuyệt đối `Draft -> Approved`; `PUT /api/contracts/{id}` chặn đổi trạng thái trực tiếp; `POST /submit` chỉ chuyển sang `PendingApproval`. | Gửi `PUT` kèm `"status": "Approved"` trên hợp đồng `Draft` -> trả `422` (`CTR_03_DIRECT_APPROVAL_FORBIDDEN`); gửi `POST /submit` hợp lệ -> chỉ chuyển sang `PendingApproval`. |

### Quy tắc kiểm tra bổ sung cho Customer và Pricing

- **Customer:** `Code` và `Name` bắt buộc, kiểm tra độ dài tối đa, chống trùng `Code` không phân biệt hoa thường (`409`). Mọi tham chiếu từ `Contract` hoặc `PriceList` chỉ chấp nhận khách hàng tồn tại (`404`) và đang `Active` (`422`).
- **Contract (khi tạo/sửa `Draft`):** Chặn ngay `EndDate <= StartDate` (`422`), `TotalValue < 0` (`400`), trùng `ContractNo` (`409`). Cho phép lưu `Draft` chưa có `ServiceTerms`, `TotalValue == 0` hoặc chưa có `Attachments` để nhân viên hoàn thiện dần trước khi bấm gửi trình duyệt.
- **Pricing:** `PriceList.Name` bắt buộc, `EndDate >= EffectiveDate` (nếu có), kiểm tra nhất quán `Contract.CustomerId == PriceList.CustomerId` khi truyền cả hai; `PriceItem` bắt buộc gắn vào `PriceList` tồn tại (`404`), `UnitPrice > 0` (`422`) và không trùng `(PriceListId, ServiceCode)` (`409`).

---

## 3. Giả định cho `CTR-02` và phần cần xác nhận nghiệp vụ

Do đặc tả Phase 1 chưa chốt chi tiết danh mục hồ sơ và trường nội dung bắt buộc cụ thể cho từng loại hợp đồng logistics, bản triển khai hiện tại áp dụng bộ **giả định demo** minh bạch sau đây (không tự xem là quy định chính thức cuối cùng):

### Giả định đang áp dụng trong bản demo

1. `TotalValue > 0`: Hợp đồng phải xác định giá trị hợp đồng dương trước khi trình duyệt.
2. `ServiceTerms` khác rỗng/whitespace: Phải có nội dung điều khoản dịch vụ trước khi trình duyệt.
3. Ít nhất 1 `ContractAttachment` hợp lệ (`FileName` và `FileUrl` khác rỗng): Đại diện cho bản thảo hợp đồng hoặc phụ lục bắt buộc đính kèm.

### Phần cần xác nhận với nghiệp vụ trước khi đưa vào vận hành chính thức

- Danh sách chính xác các loại tài liệu bắt buộc theo từng nhóm dịch vụ (ví dụ: bản dự thảo hợp đồng, phụ lục bảng giá đã ký nháy, giấy phép kinh doanh của khách hàng).
- Quy định về định dạng tệp cho phép (PDF/DOCX), giới hạn dung lượng và hệ thống lưu trữ tệp (Object Storage thay vì lưu metadata đường dẫn).
- Có bắt buộc hợp đồng phải liên kết tối thiểu 1 `PriceList` có ít nhất 1 `PriceItem` trước khi trình duyệt hay không.
- Có bắt buộc `PaymentTerms` khác rỗng hay cho phép dùng điều khoản thanh toán mặc định của doanh nghiệp.

---

## 4. Mô phỏng gửi trình duyệt, chống submit lặp và giới hạn hiện tại

### Cách mô phỏng quy trình trình duyệt trong phiên bản hiện tại

- Khi `POST /api/contracts/{id}/submit` kiểm tra đạt toàn bộ điều kiện `CTR-02` và `CTR-03`, hệ thống thực hiện cập nhật trực tiếp bản ghi trong bảng `contracts`:
  - `Status`: `Draft` (hoặc `RevisionRequested`) -> `PendingApproval`
  - `SubmittedAt`: thời điểm UTC gửi trình duyệt
  - `SubmissionKey`: khóa idempotency do client cung cấp (nếu có)
- Phản hồi trả về kèm trường `approvalSimulationNote` thông báo rõ đây là bước mô phỏng chuyển trạng thái chờ duyệt.

### Cơ chế chống submit lặp (Double-Submit Prevention)

Hệ thống kết hợp khóa `Idempotency-Key` (header) / `submissionKey` (body) với ràng buộc filtered unique index trên cột `contracts.SubmissionKey`:

1. **Gửi lặp hợp lệ do lỗi mạng / client retry cùng khóa:** Khi hợp đồng đã ở `PendingApproval` và client gửi lại đúng `SubmissionKey` đã ghi nhận, API trả `200 OK` kèm `isIdempotentReplay: true` và giữ nguyên `SubmittedAt`, **không thực hiện lệnh ghi DB nào** và không tạo xử lý trùng.
2. **Gửi lặp không có khóa hoặc dùng khóa khác:** Khi hợp đồng đã ở `PendingApproval`, API từ chối bằng `409 Conflict` (`CONTRACT_ALREADY_SUBMITTED`), giữ nguyên toàn bộ dữ liệu.
3. **Trùng khóa giữa 2 hợp đồng khác nhau:** Nếu `SubmissionKey` đã thuộc hợp đồng khác, API trả `409 Conflict` (`SUBMISSION_KEY_ALREADY_USED`). Ngoài kiểm tra ở Service, PostgreSQL unique index và `GlobalExceptionMiddleware` đóng vai trò lớp bảo vệ cuối cùng khi có request đồng thời.

### Giới hạn phạm vi phiên bản hiện tại

- Chưa xây dựng quy trình phê duyệt nhiều cấp (`Approval` — chuyển `PendingApproval` sang `Approved`, `RevisionRequested` hoặc `Rejected`).
- Chưa có phân quyền người dùng/xác thực (Authentication & Authorization).
- Chưa có lưu trữ tệp nhị phân thực tế (hiện lưu metadata `FileName`, `FileUrl`), ký số điện tử, thanh toán (`Payment`) và giao diện web.

---

## 5. Bảng đối chiếu US03 và `CTR-01..03` với mã nguồn

| Yêu cầu / Quy tắc | Tầng xử lý | File | Class / Method |
| :--- | :--- | :--- | :--- |
| **US03 — Endpoint trình duyệt** | API Controller | `src/QTKD.Api/Controllers/ContractsController.cs` | `ContractsController.Submit` (`POST /api/contracts/{id}/submit`) |
| **US03 — Điều phối trình duyệt & chống submit lặp** | Application Service | `src/QTKD.Api/Services/ContractService.cs` | `ContractService.SubmitAsync`, `ContractService.ResolveSubmissionKey` |
| **CTR-01 — Quy tắc quyền chỉnh sửa** | Domain Rules | `src/QTKD.Api/Domain/Rules/ContractRules.cs` | `ContractRules.CanEdit`, `ContractRules.ValidateCanEdit` |
| **CTR-01 — Cưỡng chế trên sửa hợp đồng & tệp đính kèm** | Application Service | `src/QTKD.Api/Services/ContractService.cs` | `ContractService.UpdateAsync`, `ContractService.AddAttachmentAsync`, `ContractService.DeleteAttachmentAsync` |
| **CTR-02 — Kiểm tra đủ 5 điều kiện trình duyệt** | Domain Rules | `src/QTKD.Api/Domain/Rules/ContractRules.cs` | `ContractRules.ValidateForSubmit` |
| **CTR-02 — Chặn lưu và giữ nguyên DB khi thiếu điều kiện** | Application Service | `src/QTKD.Api/Services/ContractService.cs` | `ContractService.SubmitAsync` |
| **CTR-03 — Cấm chuyển `Draft` thẳng sang `Approved`** | Domain Rules | `src/QTKD.Api/Domain/Rules/ContractRules.cs` | `ContractRules.ValidateStatusTransition` |
| **CTR-03 — Chặn đổi trạng thái tắt qua `PUT` & chỉ chuyển sang `PendingApproval`** | Application Service | `src/QTKD.Api/Services/ContractService.cs` | `ContractService.UpdateAsync`, `ContractService.SubmitAsync` |
| **Chặn `EndDate <= StartDate` ngay khi tạo/sửa `Draft`** | Domain Rules & Service | `src/QTKD.Api/Domain/Rules/ContractRules.cs`, `src/QTKD.Api/Services/ContractService.cs` | `ContractRules.ValidateEffectiveDateRange`, `ContractService.CreateAsync`, `ContractService.UpdateAsync` |
| **Chuẩn hóa phản hồi thành công & lỗi tập trung** | Common & Middleware | `src/QTKD.Api/Common/ApiResponse.cs`, `src/QTKD.Api/Exceptions/AppException.cs`, `src/QTKD.Api/Middleware/GlobalExceptionMiddleware.cs`, `src/QTKD.Api/Program.cs` | `ApiResponse.Ok`, `ApiErrorResponse.Create`, `GlobalExceptionMiddleware.InvokeAsync`, `InvalidModelStateResponseFactory` |
| **Kiểm tra Customer bắt buộc & duy nhất** | Application Service | `src/QTKD.Api/Services/CustomerService.cs` | `CustomerService.CreateAsync`, `CustomerService.UpdateAsync`, `CustomerService.GetByIdAsync` |
| **Kiểm tra Pricing (`UnitPrice > 0`, FK, trùng `ServiceCode`)** | Application Service | `src/QTKD.Api/Services/PricingService.cs` | `PricingService.CreatePriceListAsync`, `PricingService.GetItemsAsync`, `PricingService.AddItemAsync` |
