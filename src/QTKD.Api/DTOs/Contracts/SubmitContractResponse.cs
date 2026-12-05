namespace QTKD.Api.DTOs.Contracts;

// Kết quả trả về sau khi gửi hợp đồng trình duyệt (US03)
public sealed record SubmitContractResponse(
    int ContractId,
    string ContractNo,
    string PreviousStatus,
    string CurrentStatus,
    DateTime SubmittedAt,
    string? SubmissionKey,
    bool IsIdempotentReplay,
    string ApprovalSimulationNote
);
