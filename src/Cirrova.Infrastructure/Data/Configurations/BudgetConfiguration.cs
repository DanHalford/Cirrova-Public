using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> builder)
    {
        builder.ToTable("Budgets");

        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedOnAdd();

        builder.Property(b => b.TenancyId);

        builder.Property(b => b.TenancyName)
               .HasMaxLength(200);

        builder.Property(b => b.OrganisationId);

        // JSON arrays for subscription and resource-group targets
        builder.Property(b => b.SubscriptionTargetsJson);

        builder.Property(b => b.ResourceGroupTargetsJson);

        // Tag collection fields — citext so they match ResourceTags case-insensitively.
        builder.Property(b => b.TagKey)
               .HasMaxLength(256)
               .HasColumnType(ResourceTagConfiguration.CaseInsensitiveText);

        builder.Property(b => b.TagValue)
               .HasMaxLength(256)
               .HasColumnType(ResourceTagConfiguration.CaseInsensitiveText);

        builder.Property(b => b.Scope)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.Property(b => b.Period)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.Property(b => b.Amount)
               .HasColumnType("decimal(18,4)");

        builder.Property(b => b.Currency)
               .IsRequired()
               .HasMaxLength(10);

        builder.Property(b => b.Name)
               .HasMaxLength(260);

        builder.Property(b => b.CreatedAt)
               .IsRequired();


        builder.Property(b => b.AlertThresholdsJson)
               .HasMaxLength(200);

        builder.Property(b => b.AlertRecipientUserIdsJson)
               .HasMaxLength(4000);

        builder.Property(b => b.LastAlertedPeriodStart)
               .HasColumnType("date");

        builder.HasIndex(b => b.TenancyId);
        builder.HasIndex(b => b.OrganisationId);
        builder.HasIndex(b => new { b.TenancyId, b.Scope });
        builder.HasIndex(b => b.CreatedByUserId);
    }
}
