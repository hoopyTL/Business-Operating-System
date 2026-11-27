using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Api.Domain.Entities;

namespace QTKD.Api.Data.Configurations;

public class PriceItemConfiguration : IEntityTypeConfiguration<PriceItem>
{
    public void Configure(EntityTypeBuilder<PriceItem> builder)
    {
        builder.ToTable("price_items");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.ServiceCode)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(i => i.ServiceName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(i => i.Unit)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(i => i.UnitPrice)
            .HasPrecision(18, 2);

        builder.HasIndex(i => new { i.PriceListId, i.ServiceCode })
            .IsUnique();

        builder.HasOne(i => i.PriceList)
            .WithMany(p => p.Items)
            .HasForeignKey(i => i.PriceListId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
