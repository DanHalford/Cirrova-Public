using Cirrova.Core.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cirrova.Infrastructure.Data.Configurations;

public class UserFavouriteConfiguration : IEntityTypeConfiguration<UserFavourite>
{
    public void Configure(EntityTypeBuilder<UserFavourite> builder)
    {
        builder.ToTable("UserFavourites");

        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id)
               .ValueGeneratedOnAdd();

        builder.Property(f => f.Type)
               .IsRequired();

        builder.Property(f => f.ItemKey)
               .IsRequired()
               .HasMaxLength(1000);

        builder.Property(f => f.DisplayName)
               .HasMaxLength(500);

        builder.Property(f => f.CreatedAt)
               .HasColumnType("datetime2");

        builder.HasOne(f => f.User)
               .WithMany(u => u.Favourites)
               .HasForeignKey(f => f.UserId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(f => f.UserId);
        builder.HasIndex(f => new { f.UserId, f.Type, f.ItemKey }).IsUnique();
    }
}
