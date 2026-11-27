using Microsoft.EntityFrameworkCore;
using QTKD.Api.Domain.Entities;
using QTKD.Api.Domain.Enums;

namespace QTKD.Api.Data.Seed;

public static class QtkdDbSeeder
{
    public static async Task SeedAsync(QtkdDbContext context, CancellationToken cancellationToken = default)
    {
        if (await context.Customers.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = DateTime.UtcNow;

        var minhPhat = new Customer
        {
            Code = "KH-2026-001",
            Name = "Công ty Minh Phát",
            TaxCode = "0312345678",
            Address = "120 Nguyễn Thị Định, TP. Thủ Đức, TP.HCM",
            Representative = "Nguyễn Minh Phát",
            ContactInfo = "contact@minhphat.vn | 028-3899-1234",
            Status = CustomerStatus.Active,
            CreatedAt = now
        };

        var bienDong = new Customer
        {
            Code = "KH-2026-002",
            Name = "Công ty TNHH Vận Tải Biển Đông",
            TaxCode = "0318765432",
            Address = "45 Lê Thánh Tông, Quận Ngô Quyền, Hải Phòng",
            Representative = "Trần Quốc Bảo",
            ContactInfo = "ops@biendonglogistics.vn | 0225-3765-432",
            Status = CustomerStatus.Active,
            CreatedAt = now
        };

        context.Customers.AddRange(minhPhat, bienDong);
        await context.SaveChangesAsync(cancellationToken);

        var contract = new Contract
        {
            ContractNo = "HD-2026-018",
            CustomerId = minhPhat.Id,
            StartDate = new DateOnly(2026, 5, 1),
            EndDate = new DateOnly(2027, 4, 30),
            TotalValue = 1_200_000_000m,
            PaymentTerms = "Thanh toán trong vòng 30 ngày kể từ ngày xuất hóa đơn VAT.",
            ServiceTerms = "Cung cấp dịch vụ bốc xếp container và lưu kho bãi tại cảng Cát Lái.",
            Status = ContractStatus.Draft,
            CreatedAt = now,
            Attachments =
            [
                new ContractAttachment
                {
                    FileName = "HD-2026-018-draft.pdf",
                    FileUrl = "/storage/contracts/HD-2026-018-draft.pdf",
                    UploadedAt = now
                }
            ]
        };

        context.Contracts.Add(contract);
        await context.SaveChangesAsync(cancellationToken);

        var priceList = new PriceList
        {
            Name = "Bảng giá dịch vụ Logistics 2026 - Minh Phát",
            CustomerId = minhPhat.Id,
            ContractId = contract.Id,
            EffectiveDate = new DateOnly(2026, 5, 1),
            EndDate = new DateOnly(2027, 4, 30),
            CreatedAt = now,
            Items =
            [
                new PriceItem
                {
                    ServiceCode = "CONT-20FT",
                    ServiceName = "Bốc xếp container 20ft",
                    Unit = "Container",
                    UnitPrice = 1_500_000m
                },
                new PriceItem
                {
                    ServiceCode = "WAREHOUSE-DAY",
                    ServiceName = "Lưu kho bãi tiêu chuẩn",
                    Unit = "Ngày",
                    UnitPrice = 350_000m
                }
            ]
        };

        context.PriceLists.Add(priceList);
        await context.SaveChangesAsync(cancellationToken);
    }
}
