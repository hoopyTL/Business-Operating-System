using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Api.Domain.Entities;

namespace QTKD.Api.Data.Configurations;

public class PriceListConfiguration : IEntityTypeConfiguration<PriceList>
{
    public void Configure(EntityTypeBuilder<PriceList> builder)
    {
        builder.ToTable("price_lists");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.HasIndex(p => new { p.CustomerId, p.EffectiveDate });

        builder.HasOne(p => p.Customer)
            .WithMany(c => c.PriceLists)
            .HasForeignKey(p => p.CustomerId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(p => p.Contract)
            .WithMany(c => c.PriceLists)
            .HasForeignKey(p => p.ContractId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
