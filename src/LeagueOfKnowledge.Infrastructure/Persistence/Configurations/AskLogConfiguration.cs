using LeagueOfKnowledge.Application.Ask;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Infrastructure.Persistence.Records;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeagueOfKnowledge.Infrastructure.Persistence.Configurations;

internal sealed class AskLogConfiguration : IEntityTypeConfiguration<AskLogRecord>
{
    public void Configure(EntityTypeBuilder<AskLogRecord> builder)
    {
        builder.ToTable("ask_logs");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Question).HasMaxLength(AskQuestionValidator.MaxLength).IsRequired();
        builder.HasOne<TrackedAccount>().WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(l => new { l.AccountId, l.CreatedAt });
    }
}
