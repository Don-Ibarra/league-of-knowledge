using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Infrastructure.Persistence.Records;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeagueOfKnowledge.Infrastructure.Persistence.Configurations;

internal sealed class ChampionConfiguration : IEntityTypeConfiguration<ChampionRecord>
{
    public void Configure(EntityTypeBuilder<ChampionRecord> builder)
    {
        builder.ToTable("champions");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Key).HasMaxLength(32);
        builder.Property(c => c.Name).HasMaxLength(64);
        builder.Property(c => c.ImageUrl).HasMaxLength(256);
        builder.Property(c => c.Version).HasMaxLength(32);
    }
}

internal sealed class ChampionClassOverrideConfiguration : IEntityTypeConfiguration<ChampionClassOverrideRecord>
{
    private const string HybridSupportReason = "Híbrido: en soporte cumple el rol de soporte aunque su primer tag diga otra cosa.";

    public void Configure(EntityTypeBuilder<ChampionClassOverrideRecord> builder)
    {
        builder.ToTable("champion_class_overrides");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).UseIdentityByDefaultColumn();
        builder.Property(o => o.Role).HasMaxLength(8);
        builder.Property(o => o.Class).HasMaxLength(16);
        builder.Property(o => o.Reason).HasMaxLength(200);

        // Sin FK a champions: los overrides existen antes de la primera sincronización con Data Dragon.
        // NULLS NOT DISTINCT: tampoco puede haber dos overrides generales (sin rol) para el mismo campeón.
        builder.HasIndex(o => new { o.ChampionId, o.Role }).IsUnique().AreNullsDistinct(false);

        // Ids de Data Dragon (campo key): Lux 99, Morgana 25, Seraphine 147, Zyra 143, Brand 63, Pantheon 80.
        // Los ids negativos dejan libre la identidad para los overrides que se carguen después.
        builder.HasData(new[] { (99, -1), (25, -2), (147, -3), (143, -4), (63, -5), (80, -6) }
            .Select(c => new ChampionClassOverrideRecord
            {
                Id = c.Item2,
                ChampionId = c.Item1,
                Role = nameof(Role.Support),
                Class = nameof(ChampionClass.Support),
                Reason = HybridSupportReason,
            }));
    }
}
