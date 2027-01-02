using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ProgramX.Model;

namespace ProgramX.Data;

public sealed class ProgramXDbContext : IdentityDbContext<Account, IdentityRole<Guid>, Guid>, IDataProtectionKeyContext
{
    public ProgramXDbContext(DbContextOptions<ProgramXDbContext> options) : base(options) { }

    public DbSet<ServiceCatalogEntry> ServiceCatalogEntries => Set<ServiceCatalogEntry>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<OsmAuthorizationState> OsmAuthorizationStates => Set<OsmAuthorizationState>();
    public DbSet<OsmCredential> OsmCredentials => Set<OsmCredential>();
    public DbSet<PageVisit> PageVisits => Set<PageVisit>();
    public DbSet<OsmCacheGeneration> OsmCacheGenerations => Set<OsmCacheGeneration>();
    public DbSet<OsmCacheEntry> OsmCacheEntries => Set<OsmCacheEntry>();
    public DbSet<ScoutScore> ScoutScores => Set<ScoutScore>();
    public DbSet<ScoutMessage> ScoutMessages => Set<ScoutMessage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<OsmCacheGeneration>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.HasAlternateKey(x => x.Token);
            entity.HasData(new OsmCacheGeneration { Id = 1, Token = new Guid("2f84199f-7d25-4334-a84d-2ac0c9622e01") });
        });
        builder.Entity<OsmCacheEntry>(entity =>
        {
            entity.HasKey(x => x.Key);
            entity.Property(x => x.Key).HasMaxLength(64).IsUnicode(false);
            entity.HasIndex(x => x.StoredAt);
            entity.HasOne<OsmCacheGeneration>().WithMany().HasForeignKey(x => x.Generation)
                .HasPrincipalKey(x => x.Token).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ScoutMessage>(entity =>
        {
            entity.ToTable("ScoutMessages", table =>
                table.HasCheckConstraint("CK_ScoutMessages_DeleteAudit",
                    "([IsDeleted] = 0 AND [DeletedAt] IS NULL AND [DeletedByUserId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAt] IS NOT NULL AND [DeletedByUserId] IS NOT NULL)"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.Heading).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Body).HasMaxLength(10000).IsRequired();
            entity.Property(x => x.Author).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => new { x.IsDeleted, x.PostedAt });
            entity.HasIndex(x => new { x.IsDeleted, x.ExpiresAt });
        });

        builder.Entity<ScoutScore>(entity =>
        {
            entity.ToTable("ScoutScores", table =>
            {
                table.HasCheckConstraint("CK_ScoutScores_ScoreValue", "[ScoreValue] IN (-1, 1)");
                table.HasCheckConstraint("CK_ScoutScores_DeleteAudit",
                    "([IsDeleted] = 0 AND [DeletedAt] IS NULL AND [DeletedByUserId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAt] IS NOT NULL AND [DeletedByUserId] IS NOT NULL)");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.MemberId).HasMaxLength(32).IsRequired();
            entity.Property(x => x.PatrolId).HasMaxLength(32).IsRequired();
            entity.Property(x => x.PatrolName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.ReasonId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ReasonName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Details).HasMaxLength(2000);
            entity.Property(x => x.TermId).HasMaxLength(32);
            entity.Property(x => x.TermName).HasMaxLength(128);
            entity.HasIndex(x => new { x.TermId, x.IsDeleted, x.Displayed, x.ScoreDate });
            entity.HasIndex(x => new { x.IsDeleted, x.ScoreDate });
            entity.HasIndex(x => x.EnteredByUserId);
        });

        builder.Entity<PageVisit>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.IpFingerprint).HasMaxLength(64);
            entity.Property(x => x.Username).HasMaxLength(256);
            entity.Property(x => x.ReferrerOrigin).HasMaxLength(2048);
            entity.Property(x => x.Source).HasMaxLength(100);
            entity.Property(x => x.SourceType).HasMaxLength(100);
            entity.HasIndex(x => x.RecordedAt);
            entity.HasIndex(x => new { x.IsAnonymised, x.RecordedAt });
        });

        builder.Entity<OsmAuthorizationState>(entity =>
        {
            entity.HasKey(x => x.StateHash);
            entity.Property(x => x.StateHash).HasMaxLength(64);
        });
        builder.Entity<OsmCredential>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.ProtectedTokens).IsRequired();
        });
        builder.Entity<Account>(entity =>
        {
            entity.ToTable("AspNetUsers", table =>
                table.HasCheckConstraint("CK_AspNetUsers_Status", "[Status] IN ('Active', 'Suspended')"));
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => x.NormalizedEmail).IsUnique().HasDatabaseName("EmailIndex");
        });

        builder.Entity<IdentityRole<Guid>>().ToTable("AspNetRoles", table =>
            table.HasCheckConstraint("CK_AspNetRoles_Name", "[Name] IS NULL OR [Name] IN ('admin', 'normal', 'scouts', 'scouting')"));

        builder.Entity<ServiceCatalogEntry>(entity =>
        {
            entity.ToTable("ServiceCatalogEntries", table =>
            {
                table.HasCheckConstraint("CK_ServiceCatalogEntries_Audience", "[Audience] IN ('All', 'Normal', 'Administrators')");
                table.HasCheckConstraint("CK_ServiceCatalogEntries_Status", "[Status] IN ('Available', 'Restricted')");
                table.HasCheckConstraint("CK_ServiceCatalogEntries_DisplayOrder", "[DisplayOrder] >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(128).IsRequired();
            entity.Property(x => x.FriendlyName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.IconUrl).HasMaxLength(2048).IsRequired();
            entity.Property(x => x.PrimaryThemeColor).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Audience).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => x.Name).IsUnique();
            entity.HasIndex(x => x.DisplayOrder);
        });
    }
}
