using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ProgramX.Model;

namespace ProgramX.Data;

public sealed class ProgramXDbContext : IdentityDbContext<Account, IdentityRole<Guid>, Guid>
{
    public ProgramXDbContext(DbContextOptions<ProgramXDbContext> options) : base(options) { }

    public DbSet<ServiceCatalogEntry> ServiceCatalogEntries => Set<ServiceCatalogEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Account>(entity =>
        {
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
        });

        builder.Entity<ServiceCatalogEntry>(entity =>
        {
            entity.ToTable("ServiceCatalogEntries");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(128).IsRequired();
            entity.Property(x => x.FriendlyName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.IconUrl).HasMaxLength(2048).IsRequired();
            entity.Property(x => x.PrimaryThemeColor).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Audience).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
        });
    }
}
