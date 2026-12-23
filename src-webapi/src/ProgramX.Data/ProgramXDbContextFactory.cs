using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ProgramX.Data;

public sealed class ProgramXDbContextFactory : IDesignTimeDbContextFactory<ProgramXDbContext>
{
    public ProgramXDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? @"Server=(localdb)\MSSQLLocalDB;Database=ProgramX;Trusted_Connection=True";
        var options = new DbContextOptionsBuilder<ProgramXDbContext>()
            .UseSqlServer(connectionString, sqlOptions =>
                sqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 5,
                    maxRetryDelay: TimeSpan.FromSeconds(30),
                    errorNumbersToAdd: null))
            .Options;

        return new ProgramXDbContext(options);
    }
}
