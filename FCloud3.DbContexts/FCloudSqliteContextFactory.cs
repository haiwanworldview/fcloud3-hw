using FCloud3.DbContexts.DbSpecific;
using Microsoft.EntityFrameworkCore.Design;

namespace FCloud3.DbContexts
{
    public class FCloudSqliteContextFactory : IDesignTimeDbContextFactory<FCloudSqliteContext>
    {
        public FCloudSqliteContext CreateDbContext(string[] args)
        {
            var options = new FCloudContextOptions
            {
                Type = "sqlite",
                ConnStr = "Data Source=Data/SqliteFiles/fcloud3.db"
            };
            return new FCloudSqliteContext(options);
        }
    }
}
