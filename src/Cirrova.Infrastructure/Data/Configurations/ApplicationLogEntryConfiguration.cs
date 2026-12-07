using Cirrova.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

/// <summary>
/// Application and audit log. The key includes <c>Timestamp</c> so the table can become a
/// TimescaleDB hypertable partitioned on it (see <see cref="TimeSeries.TimescaleInitializer"/>).
/// </summary>
public class ApplicationLogEntryConfiguration : IEntityTypeConfiguration<ApplicationLogEntry>
{
    public const string TableName = "ApplicationLogs";

    public void Configure(EntityTypeBuilder<ApplicationLogEntry> builder)
    {
        builder.ToTable(TableName);

        builder.HasKey(l => new { l.Id, l.Timestamp });
        builder.Property(l => l.Id).UseIdentityByDefaultColumn();

        builder.Property(l => l.Level).IsRequired().HasMaxLength(20);
        builder.Property(l => l.MessageTemplate).IsRequired();
        builder.Property(l => l.RenderedMessage).IsRequired();
        builder.Property(l => l.EventType).HasMaxLength(100);
        builder.Property(l => l.IpAddress).HasMaxLength(45);
        builder.Property(l => l.UserAgent).HasMaxLength(1000);
        builder.Property(l => l.Properties).HasColumnType("jsonb");

        builder.HasIndex(l => l.Timestamp);
        builder.HasIndex(l => new { l.OrganisationId, l.Timestamp });
    }
}
