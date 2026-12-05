namespace QTKD.Api.DTOs.Contracts;

// Body tùy chọn khi gửi trình duyệt hợp đồng (có thể truyền khóa qua header Idempotency-Key)
public sealed record SubmitContractRequest(string? SubmissionKey = null);
