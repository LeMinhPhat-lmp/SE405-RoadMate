using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Social;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public sealed class TripCommentConfiguration : IEntityTypeConfiguration<TripComment>
{
  public void Configure(EntityTypeBuilder<TripComment> entityBuilder)
  {
    entityBuilder.UseXmin();

    entityBuilder.HasOne(comment => comment.Trip)
      .WithMany()
      .HasForeignKey(comment => comment.TripId)
      .IsRequired(false)
      .OnDelete(DeleteBehavior.Cascade);

    entityBuilder.HasOne(comment => comment.Author)
      .WithMany()
      .HasForeignKey(comment => comment.AuthorId)
      .IsRequired(false)
      .OnDelete(DeleteBehavior.Restrict);

    entityBuilder.HasOne(comment => comment.ParentComment)
      .WithMany()
      .HasForeignKey(comment => comment.ParentCommentId)
      .OnDelete(DeleteBehavior.SetNull);

    entityBuilder.Property(comment => comment.Content)
      .HasMaxLength(TripComment.MaxContentLength)
      .IsRequired();

    entityBuilder.HasIndex(comment => new { comment.TripId, comment.CreatedAt, comment.Id });
    entityBuilder.HasIndex(comment => new { comment.TripId, comment.ParentCommentId, comment.CreatedAt, comment.Id });
  }
}
