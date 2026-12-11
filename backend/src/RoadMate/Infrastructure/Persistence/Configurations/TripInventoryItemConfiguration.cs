using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Inventory;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class TripInventoryItemConfiguration : IEntityTypeConfiguration<TripInventoryItem>
{
  public void Configure(EntityTypeBuilder<TripInventoryItem> entityBuilder)
  {
    entityBuilder.UseXmin();

    entityBuilder.HasOne(inventoryItem => inventoryItem.Trip)
      .WithMany()
      .HasForeignKey(inventoryItem => inventoryItem.TripId)
      .OnDelete(DeleteBehavior.Cascade);

    entityBuilder.HasOne(inventoryItem => inventoryItem.Group)
      .WithMany()
      .HasForeignKey(inventoryItem => inventoryItem.GroupId)
      .OnDelete(DeleteBehavior.Cascade);

    entityBuilder.HasOne(inventoryItem => inventoryItem.OwnerUser)
      .WithMany()
      .HasForeignKey(inventoryItem => inventoryItem.OwnerUserId)
      .OnDelete(DeleteBehavior.Restrict);

    entityBuilder.HasOne(inventoryItem => inventoryItem.AssignedToUser)
      .WithMany()
      .HasForeignKey(inventoryItem => inventoryItem.AssignedToUserId)
      .OnDelete(DeleteBehavior.SetNull);

    entityBuilder.Property(inventoryItem => inventoryItem.Name).HasMaxLength(TripInventoryItem.MaxNameLength).IsRequired();
    entityBuilder.Property(inventoryItem => inventoryItem.Quantity).HasDefaultValue(1);
    entityBuilder.Property(inventoryItem => inventoryItem.Unit).HasMaxLength(TripInventoryItem.MaxUnitLength);
    entityBuilder.Property(inventoryItem => inventoryItem.Notes).HasMaxLength(TripInventoryItem.MaxNotesLength);
    entityBuilder.Property(inventoryItem => inventoryItem.SortOrder).HasDefaultValue(0);
    entityBuilder.Property(inventoryItem => inventoryItem.SuggestionRuleKey).HasMaxLength(TripInventoryItem.MaxSuggestionRuleKeyLength);

    entityBuilder.HasIndex(inventoryItem => new { inventoryItem.TripId, inventoryItem.SortOrder })
      .HasFilter("\"TripId\" IS NOT NULL");

    entityBuilder.HasIndex(inventoryItem => new { inventoryItem.GroupId, inventoryItem.Category, inventoryItem.Status })
      .HasFilter("\"GroupId\" IS NOT NULL");

    entityBuilder.HasIndex(inventoryItem => new { inventoryItem.TripId, inventoryItem.SuggestionRuleKey })
      .IsUnique()
      .HasFilter("\"TripId\" IS NOT NULL AND \"SuggestionRuleKey\" IS NOT NULL AND \"DeletedAt\" IS NULL");

    entityBuilder.HasIndex(inventoryItem => new { inventoryItem.GroupId, inventoryItem.SuggestionRuleKey })
      .IsUnique()
      .HasFilter("\"GroupId\" IS NOT NULL AND \"SuggestionRuleKey\" IS NOT NULL AND \"DeletedAt\" IS NULL");
  }
}
