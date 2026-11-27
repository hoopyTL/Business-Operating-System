using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Api.Domain.Entities;

namespace QTKD.Api.Data.Configurations;

public class ContractConfiguration : IEntityTypeConfiguration<Contract>
{
    public void Configure(EntityTypeBuilder<Contract> builder)
    {
        builder.ToTable("contracts");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ContractNo)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(c => c.TotalValue)
            .HasPrecision(18, 2);

        builder.Property(c => c.PaymentTerms)
            .HasMaxLength(1000);

        builder.Property(c => c.ServiceTerms)
            .HasMaxLength(2000);

        builder.Property(c => c.Status)
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(c => c.SubmissionKey)
            .HasMaxLength(100);

        builder.HasIndex(c => c.ContractNo)
            .IsUnique();

        builder.HasIndex(c => c.CustomerId);
        builder.HasIndex(c => c.Status);

        builder.HasIndex(c => c.SubmissionKey)
            .IsUnique()
            .HasFilter("\"SubmissionKey\" IS NOT NULL");

        builder.HasOne(c => c.Customer)
            .WithMany(cu => cu.Contracts)
            .HasForeignKey(c => c.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
