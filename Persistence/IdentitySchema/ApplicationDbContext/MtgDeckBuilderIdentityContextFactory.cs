using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.IO;


namespace MtgCustomDecksBuilder.Server.Schema.ApplicationDbContext
{
    public class MtgDeckBuilderIdentityContextFactory : IDesignTimeDbContextFactory<MtgDeckBuilderIdentityContext>
    {
        public MtgDeckBuilderIdentityContext CreateDbContext(string[] args)
        {
            //var config = new ConfigurationBuilder()
            //    .SetBasePath(Directory.GetCurrentDirectory())
            //    .AddJsonFile("appsettings.Development.json", optional: true)
            //    .AddJsonFile("appsettings.json", optional: false)
            //    .Build();

            var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__MtgDeckBuilderIdentity");
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("Set ConnectionStrings__MtgDeckBuilderIdentity before running EF tooling.");

            var optionsBuilder = new DbContextOptionsBuilder<MtgDeckBuilderIdentityContext>();
            optionsBuilder.UseSqlServer(connectionString);

            return new MtgDeckBuilderIdentityContext(optionsBuilder.Options);
        }
    }
}
