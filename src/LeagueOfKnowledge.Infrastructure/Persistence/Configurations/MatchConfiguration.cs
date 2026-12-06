using LeagueOfKnowledge.Infrastructure.Persistence.Records;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeagueOfKnowledge.Infrastructure.Persistence.Configurations;

internal sealed class MatchConfiguration : IEntityTypeConfiguration<MatchRecord>
{
    public void Configure(EntityTypeBuilder<MatchRecord> builder)
    {
        builder.ToTable("matches");
        builder.HasKey(m => m.MatchId);
        builder.Property(m => m.MatchId).HasMaxLength(32);
        builder.HasMany(m => m.Participants).WithOne().HasForeignKey(p => p.MatchId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(m => m.StartedAt);
        builder.HasIndex(m => m.Queue);
    }
}

internal sealed class ParticipantConfiguration : IEntityTypeConfiguration<ParticipantRecord>
{
    public void Configure(EntityTypeBuilder<ParticipantRecord> builder)
    {
        builder.ToTable("participants");
        builder.HasKey(p => new { p.MatchId, p.ParticipantId });
        builder.Property(p => p.MatchId).HasMaxLength(32);
        builder.Property(p => p.PuuidHash).HasMaxLength(64).IsFixedLength();
        builder.Property(p => p.Role).HasMaxLength(8);
        builder.Property(p => p.TimeCCingOthers).HasColumnName("time_ccing_others");
        builder.HasIndex(p => p.MatchId);
        builder.HasIndex(p => p.PuuidHash);
    }
}

internal sealed class RawMatchPayloadConfiguration : IEntityTypeConfiguration<RawMatchPayload>
{
    public void Configure(EntityTypeBuilder<RawMatchPayload> builder)
    {
        builder.ToTable("raw_match_payloads");
        builder.HasKey(r => r.MatchId);
        builder.Property(r => r.MatchId).HasMaxLength(32);
        builder.Property(r => r.MatchJson).HasColumnType("jsonb");
        builder.Property(r => r.TimelineJson).HasColumnType("jsonb");

        // 1:1 unidireccional por match_id, sin navegación en ninguno de los dos lados (ADR-008):
        // ninguna consulta analítica puede traer el jsonb por accidente.
        builder.HasOne<MatchRecord>().WithOne().HasForeignKey<RawMatchPayload>(r => r.MatchId).OnDelete(DeleteBehavior.Cascade);
    }
}
