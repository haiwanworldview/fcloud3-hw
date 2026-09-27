using FCloud3.DbContexts.DbSpecific;
using Microsoft.EntityFrameworkCore.Design;

namespace FCloud3.DbContexts
{
    public class FCloudSqlServerContextFactory : IDesignTimeDbContextFactory<FCloudSqlServerContext>
    {
        public FCloudSqlServerContext CreateDbContext(string[] args)
        {
            var options = new FCloudContextOptions
            {
                Type = "sqlserver",
                ConnStr = "Server=localhost;Database=fcloud3;Uid=sa;Pwd=123456;MultipleActiveResultSets=true;Encrypt=True;TrustServerCertificate=True;",
                SqlServer = new FCloudContextOptions.SqlServerOptions { CompatibilityLevel = 160 }
            };
            return new FCloudSqlServerContext(options);
        }
    }
}
