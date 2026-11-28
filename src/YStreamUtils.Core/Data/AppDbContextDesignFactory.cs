using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace YStreamUtils.Core.Data;

public class AppDbContextDesignFactory: IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseSqlite("Data Source=design_time.db");

        var config = new ConfigurationBuilder().Build();
        return new AppDbContext(optionsBuilder.Options);
    }
}