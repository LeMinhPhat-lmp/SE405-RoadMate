using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Chatbot;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class ChatbotSessionConfiguration : IEntityTypeConfiguration<ChatbotSession>
{
  public void Configure(EntityTypeBuilder<ChatbotSession> entityBuilder)
  {
    entityBuilder.UseXmin();
    entityBuilder.HasOne<User>().WithMany().HasForeignKey(session => session.UserId);
    entityBuilder.HasOne<Trip>().WithMany().HasForeignKey(session => session.TripId).OnDelete(DeleteBehavior.SetNull);
    entityBuilder.Property(session => session.Title).HasMaxLength(ChatbotSession.MaxTitleLength).IsRequired();
    entityBuilder.HasIndex(session => new { session.UserId, session.LastMessageAt, session.Id });
  }
}
