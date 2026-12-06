using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeagueOfKnowledge.Infrastructure.Persistence.Configurations;

internal sealed class SyncJobConfiguration : IEntityTypeConfiguration<SyncJob>
{
    public void Configure(EntityTypeBuilder<SyncJob> builder)
    {
        builder.ToTable("sync_jobs");
        builder.HasKey(j => j.Id);
        builder.Property(j => j.Id).ValueGeneratedNever();
        builder.Property(j => j.AccountId);
        builder.Property(j => j.Mode).HasConversion<string>().HasMaxLength(16);
        builder.Property(j => j.CreatedAt);
        builder.Property(j => j.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(j => j.FailedMatches).HasColumnName("failed");
        builder.Property(j => j.FailureReason).HasMaxLength(500);
        builder.Ignore(j => j.Remaining);
        builder.Ignore(j => j.IsActive);

        builder.HasOne<TrackedAccount>().WithMany().HasForeignKey(j => j.AccountId).OnDelete(DeleteBehavior.Cascade);

        // RF-02 CA6 / OWASP API6 también en la base: dos pedidos simultáneos no pueden dejar dos jobs activos.
        builder.HasIndex(j => j.AccountId)
            .IsUnique()
            .HasFilter("status IN ('Pending', 'Running')")
            .HasDatabaseName(DatabaseSetup.ActiveSyncJobIndex);
        builder.HasIndex(j => j.Status);
    }
}
