# Báo cáo Kiểm thử Tự động và Nhật ký Sửa lỗi — QTKD API

## 1. Tổng quan bộ kiểm thử (xUnit)

Bộ kiểm thử tự động được tổ chức thành 2 project xUnit tách biệt trong thư mục `tests/`, tham chiếu trực tiếp `src/QTKD.Api`:

| Project | Phạm vi kiểm thử | Phụ thuộc hạ tầng | Số lượng test | Kết quả | Minh chứng TRX |
| :--- | :--- | :--- | :---: | :---: | :--- |
| `tests/QTKD.UnitTests` | Quy tắc nghiệp vụ thuần Domain trong `ContractRules` (`CTR-01`, `CTR-02`, `CTR-03`, `CanSubmitFromStatus`, `ValidateEffectiveDateRange`) | Không cần DB/HTTP | 48 | 48/48 Pass (~32 ms) | `docs/evidence/unit-tests.trx` |
| `tests/QTKD.IntegrationTests` | Kiểm thử API đầy đủ (`Customers`, `Contracts`, `US03 Submit`, `Pricing`) qua `WebApplicationFactory<Program>` | PostgreSQL 16 riêng (`qtkd_test`) | 19 | 19/19 Pass (~1 s) | `docs/evidence/integration-tests.trx` |
| **Tổng cộng** | **Toàn bộ giải pháp `QTKD.sln`** | — | **67** | **67/67 Pass (0 Failed, 0 Skipped)** | 2 tệp TRX không ghi đè nhau |

### Cơ chế cách ly cơ sở dữ liệu kiểm thử (`qtkd_test`)

- `QtkdWebApplicationFactory` chạy ứng dụng với môi trường `Testing` nên `Program.cs` bỏ qua `QtkdDbSeeder.SeedAsync` (không nạp dữ liệu phát triển vào DB test).
- Kết nối luôn trỏ tới database riêng `qtkd_test` (ưu tiên `QTKD_TEST_CONNECTION_STRING`, kế tiếp `ConnectionStrings:TestConnection`, sau đó chuyển đổi `Database=qtkd_test` từ cấu hình cục bộ).
- Safety guard `EnsureSafeTestDatabase` kiểm tra bắt buộc tên database kết thúc bằng `_test` trước khi áp dụng migration hoặc chạy `TRUNCATE`, đảm bảo dữ liệu phát triển trong `qtkd_dev` hoàn toàn không bị tác động.
- Trước mỗi integration test, `IntegrationTestBase.InitializeAsync` thực thi `TRUNCATE TABLE price_items, price_lists, contract_attachments, contracts, customers RESTART IDENTITY CASCADE` trên `qtkd_test` để mỗi test độc lập và lặp lại ổn định.

---

## 2. Bảng tổng hợp kết quả kiểm thử tối thiểu (`TC01–TC08`)

Toàn bộ 8 test case bắt buộc đều được **tự động hóa 100%** (không có test nào phải chạy thủ công). Mọi integration test đều kiểm tra đủ **3 lớp**: HTTP Status Code, nội dung JSON (`ApiResponse`/`ApiErrorResponse`) và trạng thái bản ghi thực tế đọc trực tiếp từ PostgreSQL `qtkd_test`.

| Mã | Dữ liệu / Thao tác | Loại test | Test Method tương ứng | Kiểm chứng 3 lớp (HTTP / JSON / DB) | Kết quả | Ghi chú |
| :--- | :--- | :--- | :--- | :--- | :---: | :--- |
| **TC01** | Tạo `Customer` hợp lệ | Tự động (Integration) | `CustomersIntegrationTests.TC01_CreateCustomer_ValidRequest_PersistsAndReadsBackFromApiAndDatabase` | `201 Created` + `Location` + `GET /{id}` `200` + bản ghi trong bảng `customers` khớp đầy đủ (`Active`) | Pass | Tự động 100% |
| **TC02** | Tạo `Customer` thiếu thông tin bắt buộc | Tự động (Integration) | `CustomersIntegrationTests.TC02_CreateCustomer_MissingRequiredFields_Returns400AndDoesNotPersist` | `400 Bad Request` + `VALIDATION_ERROR` chi tiết `code`, `name` + `customers.Count == 0` | Pass | Tự động 100% |
| **TC03** | Sửa `Contract` ở `Draft` | Tự động (Integration + Unit) | `ContractsIntegrationTests.TC03_UpdateContract_InDraft_UpdatesDatabaseAndPreservesAttachments` | `200 OK` + JSON cập nhật + DB cập nhật đúng các trường, giữ `Draft` và nguyên `Attachments` | Pass | Tự động 100% |
| **TC04** | Sửa `Contract` ở `PendingApproval` | Tự động (Integration + Unit) | `ContractsIntegrationTests.TC04_UpdateContract_InPendingApproval_RejectedByCtr01AndDatabaseUnchanged`<br>`ContractsIntegrationTests.TC04_UpdateContract_InPendingApprovalWithStatusField_ReturnsCtr01InsteadOfGenericStatusError` | `422 Unprocessable Entity` (`CTR_01_CONTRACT_NOT_EDITABLE`) cho cả `PUT` hợp đồng, `PUT` kèm `status` và thêm tệp + DB giữ nguyên `TotalValue`, `ServiceTerms`, `UpdatedAt`, `Attachments` | Pass | Tự động 100%; có case hồi quy cho Lỗi 1 |
| **TC05** | Submit `Contract` thiếu điều kiện `CTR-02` | Tự động (Integration + Unit) | `ContractSubmissionIntegrationTests.TC05_SubmitContract_MissingCtr02Requirements_RejectedAndRemainsDraftInDatabase`<br>`ContractSubmissionIntegrationTests.TC05_SubmitContract_CustomerBecameSuspended_RejectedByCtr02AndRemainsDraft` | `422 Unprocessable Entity` (`CTR_02_SUBMIT_REQUIREMENTS_NOT_MET`) trả đủ danh sách trường thiếu + DB giữ `Status == Draft`, `SubmittedAt == null`, `SubmissionKey == null` | Pass | Tự động 100%; phủ cả case `Customer` chuyển `Suspended` |
| **TC06** | Submit `Contract` hợp lệ | Tự động (Integration + Unit) | `ContractSubmissionIntegrationTests.TC06_SubmitContract_ValidContract_TransitionsToPendingApprovalAndPersists` | `200 OK` (`Draft -> PendingApproval`, `isIdempotentReplay == false`) + `GET /{id}` `200` + DB lưu `PendingApproval`, `SubmittedAt != null`, `SubmissionKey` đúng | Pass | Tự động 100%; mô phỏng trọn chuỗi bổ sung rồi submit |
| **TC07** | Thử chuyển `Draft` thẳng sang `Approved` | Tự động (Integration + Unit) | `ContractsIntegrationTests.TC07_UpdateContract_DirectDraftToApproved_RejectedByCtr03AndRemainsDraft` | `422 Unprocessable Entity` (`CTR_03_DIRECT_APPROVAL_FORBIDDEN`) + DB giữ `Draft` và giữ nguyên giá trị cũ | Pass | Tự động 100% |
| **TC08** | Submit lặp một `Contract` | Tự động (Integration) | `ContractSubmissionIntegrationTests.TC08_SubmitContract_DuplicateSubmission_PreventsDuplicateProcessing`<br>`ContractSubmissionIntegrationTests.TC08_SubmitContract_ReuseSubmissionKeyOnDifferentContract_Returns409AndKeepsSecondDraft` | Trùng `Idempotency-Key` -> `200 OK` (`isIdempotentReplay == true`, DB giữ nguyên `SubmittedAt`); không key/khác key -> `409 Conflict` (`CONTRACT_ALREADY_SUBMITTED`); dùng lại key ở HĐ khác -> `409 Conflict` (`SUBMISSION_KEY_ALREADY_USED`, HĐ 2 vẫn `Draft`) | Pass | Tự động 100% |

### Các Integration Tests bổ sung ngoài `TC01–TC08`

- `CustomersIntegrationTests.CreateCustomer_DuplicateCodeCaseInsensitive_Returns409AndKeepsSingleRow` — Pass.
- `CustomersIntegrationTests.UpdateCustomer_ChangeStatusToSuspended_PersistsStatusInDatabase` — Pass.
- `ContractsIntegrationTests.CreateContract_MissingStartDate_Returns400ValidationErrorAndDoesNotPersist` — Pass (hồi quy Lỗi 2a).
- `ContractsIntegrationTests.CreateContract_NullElementInAttachmentsArray_Returns400InsteadOf500` — Pass (hồi quy Lỗi 2b).
- `PricingIntegrationTests.CreatePriceListAndAddItems_ValidRequests_PersistsAndReadsBackFromDatabase` — Pass.
- `PricingIntegrationTests.AddPriceItem_NonPositiveUnitPrice_Returns422AndDoesNotPersist` — Pass.
- `PricingIntegrationTests.AddPriceItem_NonExistentPriceList_Returns404` — Pass.
- `PricingIntegrationTests.CreatePriceList_MissingEffectiveDate_Returns400ValidationErrorAndDoesNotPersist` — Pass (hồi quy Lỗi 2a).

---

## 3. Phân bố Unit Tests cho `CTR-01`, `CTR-02`, `CTR-03`

| Lớp Unit Test | Quy tắc kiểm thử | Trường hợp đúng (Pass) | Trường hợp sai (Fail / Guard) | Tổng |
| :--- | :--- | :---: | :---: | :---: |
| `ContractRulesCtr01Tests` | `CTR-01` (`CanEdit`, `ValidateCanEdit`) | 2 (`Draft`, `RevisionRequested`) | 4 (`PendingApproval`, `Approved`, `Rejected`, `Cancelled`) | 6 |
| `ContractRulesCtr02Tests` | `CTR-02` (`ValidateForSubmit`) | 2 (`Draft`, `RevisionRequested` đủ 5 điều kiện) | 16 (thiếu/sai từng điều kiện trong 5 điều kiện, attachment rỗng, thiếu tổng hợp nhiều điều kiện, `null` contract) | 18 |
| `ContractRulesCtr03Tests` | `CTR-03` (`ValidateStatusTransition`), `CanSubmitFromStatus`, `ValidateEffectiveDateRange` | 11 (8 chuyển trạng thái hợp lệ, 2 trạng thái được submit, 1 khoảng ngày hợp lệ) | 13 (`Draft -> Approved` vi phạm `CTR-03`, 6 chuyển trạng thái trái phép, 4 trạng thái không được submit, 2 khoảng ngày sai) | 24 |
| **Tổng Unit Tests** | — | **15** | **33** | **48** |

---

## 4. Nhật ký lỗi đã phát hiện và sửa

Trong quá trình rà soát mã nguồn và viết bộ integration test, hệ thống phát hiện **2 lỗi thực tế** (được tái hiện thất bại bằng test tự động trước khi áp dụng bản vá, sau đó xác minh pass toàn bộ):

### Lỗi 1 — Sai thứ tự kiểm tra `CTR-01` và chuyển trạng thái trong `ContractService.UpdateAsync`

- **Cách tái hiện:**
  1. Tạo hợp đồng hợp lệ và gọi `POST /api/contracts/{id}/submit` để chuyển sang `PendingApproval`.
  2. Gửi `PUT /api/contracts/{id}` kèm `"status": "Approved"` trong request body.
- **Kết quả trước khi sửa (thất bại trên test):** API trả `422` nhưng với mã `CONTRACT_STATUS_CHANGE_NOT_ALLOWED_ON_UPDATE` và thông báo gợi ý gọi `/submit` (sai ngữ cảnh vì hợp đồng đã ở `PendingApproval`), thay vì `CTR_01_CONTRACT_NOT_EDITABLE`.
- **Nguyên nhân:** Trong `src/QTKD.Api/Services/ContractService.cs` (`UpdateAsync`), đoạn kiểm tra `request.Status` được đặt trước lệnh gọi `ContractRules.ValidateCanEdit(contract.Status)`.
- **Cách sửa:** Đưa guard `CTR-01` (`ContractRules.ValidateCanEdit`) lên chạy trước bước kiểm tra `request.Status`. Khi hợp đồng đang ở `PendingApproval`/`Approved`/`Rejected`/`Cancelled`, mọi yêu cầu `PUT` bị chặn ngay bằng `CTR_01_CONTRACT_NOT_EDITABLE`; khi ở `Draft`, vẫn giữ nguyên hành vi chặn `Draft -> Approved` bằng `CTR_03_DIRECT_APPROVAL_FORBIDDEN`.
- **Test hồi quy:** `ContractsIntegrationTests.TC04_UpdateContract_InPendingApprovalWithStatusField_ReturnsCtr01InsteadOfGenericStatusError`.
- **Commit sửa lỗi:** `6d1ef64` (`fix(contracts): enforce CTR-01 before status check and validate default dates and null attachments`).

### Lỗi 2 — Không chặn `DateOnly` mặc định (`0001-01-01`) khi thiếu trường ngày và lỗi `500` khi mảng `attachments` chứa phần tử `null`

- **Cách tái hiện:**
  - *Tình huống 2a:* Gọi `POST /api/contracts` bỏ trống `startDate` nhưng truyền `endDate: "2027-05-31"`, hoặc gọi `POST /api/pricelists` bỏ trống `effectiveDate`. Trước khi sửa, API trả `201 Created` và lưu ngày `0001-01-01` vào PostgreSQL.
  - *Tình huống 2b:* Gọi `POST /api/contracts` với `"attachments": [null]`. Trước khi sửa, API trả `500 InternalServerError` do `NullReferenceException` khi truy cập `item.FileName`.
- **Nguyên nhân:** `DateOnly` là value type nên khi bỏ trống trong JSON được giải mã thành `default(DateOnly)` (`0001-01-01`) và vượt qua kiểm tra `StartDate < EndDate`; đồng thời vòng lặp duyệt `request.Attachments` trong `ContractService.CreateAsync` chưa kiểm tra phần tử `item is null`.
- **Cách sửa:**
  - Bổ sung kiểm tra `startDate == default` và `endDate == default` trong `ContractService.CollectContractFieldErrors`, và `request.EffectiveDate == default` trong `PricingService.CreatePriceListAsync` để trả `400 VALIDATION_ERROR`.
  - Bổ sung kiểm tra `if (item is null)` trong vòng lặp `request.Attachments` của `ContractService.CreateAsync` để trả `400 VALIDATION_ERROR` thay vì `500`.
- **Test hồi quy:**
  - `ContractsIntegrationTests.CreateContract_MissingStartDate_Returns400ValidationErrorAndDoesNotPersist`
  - `ContractsIntegrationTests.CreateContract_NullElementInAttachmentsArray_Returns400InsteadOf500`
  - `PricingIntegrationTests.CreatePriceList_MissingEffectiveDate_Returns400ValidationErrorAndDoesNotPersist`
- **Commit sửa lỗi:** `6d1ef64` (`fix(contracts): enforce CTR-01 before status check and validate default dates and null attachments`).

---

## 5. Lỗi còn tồn tại và giới hạn phạm vi hiện tại

- **Lỗi chức năng còn tồn tại:** Không ghi nhận lỗi còn tồn tại nào trong phạm vi các API `Customer`, `Contract`, `ContractAttachment`, `US03 Submit` và `Pricing` sau khi vá 2 lỗi trên và chạy hồi quy toàn bộ 67 test case cùng luồng demo.
- **Giới hạn phạm vi Phase 2 (theo thiết kế đã thống nhất):**
  - Chưa triển khai quy trình phê duyệt nhiều cấp (`Approval`: chuyển từ `PendingApproval` sang `Approved`/`RevisionRequested`/`Rejected`).
  - Chưa triển khai xác thực/phân quyền (`Authentication`/`Authorization`), lưu trữ tệp nhị phân thực tế, ký số điện tử, thanh toán (`Payment`) và giao diện web.
  - Môi trường cục bộ nếu có container/dịch vụ khác đang dùng cổng `5432` cần khởi động Docker Compose với `POSTGRES_PORT` khác (ví dụ `5433`) và truyền tương ứng trong chuỗi kết nối.
