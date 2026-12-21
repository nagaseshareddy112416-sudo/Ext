using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Reproduce.Infrastructure.Persistence;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ReproduceDbContext>
{
    public ReproduceDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ReproduceDbContext>();
        var connStr = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                      ?? "Host=localhost;Port=5432;Database=reproduce_dev;Username=postgres;Password=postgres";
        optionsBuilder.UseNpgsql(connStr);
        return new ReproduceDbContext(optionsBuilder.Options);
    }
}
