namespace QTKD.Api.DTOs.Contracts;

// Dữ liệu đầu vào khi bổ sung tệp đính kèm cho hợp đồng
public sealed record AddContractAttachmentRequest(string FileName, string FileUrl);
