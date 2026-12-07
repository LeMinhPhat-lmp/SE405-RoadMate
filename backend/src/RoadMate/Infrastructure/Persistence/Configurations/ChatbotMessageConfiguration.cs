using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Chatbot;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public class ChatbotMessageConfiguration : IEntityTypeConfiguration<ChatbotMessage>
{
  public void Configure(EntityTypeBuilder<ChatbotMessage> entityBuilder)
  {
    entityBuilder.HasOne<ChatbotSession>()
      .WithMany()
      .HasForeignKey(message => message.SessionId)
      .OnDelete(DeleteBehavior.Cascade);
    entityBuilder.Property(message => message.Content).HasMaxLength(ChatbotMessage.MaxStoredContentLength).IsRequired();
    entityBuilder.Property(message => message.Model).HasMaxLength(ChatbotMessage.MaxModelNameLength);
    entityBuilder.HasIndex(message => new { message.SessionId, message.SentAt, message.Id });
  }
}
