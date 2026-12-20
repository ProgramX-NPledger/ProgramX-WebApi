using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ProgramX.Model;

namespace ProgramX.Data;

public sealed class ProgramXDbContext : IdentityDbContext<Account, IdentityRole<Guid>, Guid>
{
    public ProgramXDbContext(DbContextOptions<ProgramXDbContext> options) : base(options) { }

    public DbSet<ServiceCatalogEntry> ServiceCatalogEntries => Set<ServiceCatalogEntry>();
    public DbSet<OsmCredential> OsmCredentials => Set<OsmCredential>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Account>(entity =>
        {
            entity.ToTable("AspNetUsers", table =>
                table.HasCheckConstraint("CK_AspNetUsers_Status", "[Status] IN ('Active', 'Suspended')"));
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => x.NormalizedEmail).IsUnique().HasDatabaseName("EmailIndex");
        });

        builder.Entity<IdentityRole<Guid>>().ToTable("AspNetRoles", table =>
            table.HasCheckConstraint("CK_AspNetRoles_Name", "[Name] IS NULL OR [Name] IN ('admin', 'normal')"));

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

        builder.Entity<OsmCredential>(entity =>
        {
            entity.ToTable("OsmCredentials");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.ClientSecretProtected).HasMaxLength(4000);
            entity.Property(x => x.AccessTokenProtected).HasMaxLength(4000);
            entity.Property(x => x.RefreshTokenProtected).HasMaxLength(4000);
            entity.Property(x => x.Version).IsConcurrencyToken();
        });
    }
}
