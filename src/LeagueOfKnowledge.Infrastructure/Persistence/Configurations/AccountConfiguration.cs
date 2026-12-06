using LeagueOfKnowledge.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeagueOfKnowledge.Infrastructure.Persistence.Configurations;

internal sealed class AccountConfiguration : IEntityTypeConfiguration<TrackedAccount>
{
    public void Configure(EntityTypeBuilder<TrackedAccount> builder)
    {
        builder.ToTable("accounts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        // El PUUID de la cuenta analizada es el único que se guarda en claro (ADR-008).
        builder.Property(a => a.Puuid)
            .HasConversion(p => p.Value, value => new Puuid(value))
            .HasMaxLength(Puuid.Length)
            .IsRequired();
        builder.HasIndex(a => a.Puuid).IsUnique();

        builder.Property(a => a.RiotId)
            .HasConversion(r => r.ToString(), value => RiotId.Parse(value))
            .HasMaxLength(22)
            .IsRequired();
        builder.Property(a => a.Platform).HasConversion<string>().HasMaxLength(8);
        builder.Property(a => a.RegisteredAt);
        builder.Ignore(a => a.PuuidHash);

        builder.OwnsMany(a => a.RankSnapshots, rank =>
        {
            rank.ToTable("rank_snapshots");
            rank.WithOwner().HasForeignKey("AccountId");
            rank.Property<long>("Id").UseIdentityAlwaysColumn();
            rank.HasKey("Id");
            rank.Property(r => r.Queue).HasConversion<int>();
            rank.Property(r => r.Tier).HasConversion<string>().HasMaxLength(16);
            rank.Property(r => r.Division).HasConversion<string>().HasMaxLength(4);
            rank.Property(r => r.LeaguePoints);
            rank.Property(r => r.Wins);
            rank.Property(r => r.Losses);
            rank.Property(r => r.TakenAt);
            rank.HasIndex("AccountId", nameof(RankSnapshot.Queue), nameof(RankSnapshot.TakenAt));
        });
        builder.Navigation(a => a.RankSnapshots).HasField("_rankSnapshots").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
