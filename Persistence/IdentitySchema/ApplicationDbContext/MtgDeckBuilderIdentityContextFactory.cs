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

            var connectionString = "Data Source=DESKTOP-3K6IPDC;Initial Catalog=MtgDeckBuilderIdentityContext;Integrated Security=True;Trust Server Certificate=True";// config.GetConnectionString("MtgDeckBuilderIdentity");

            var optionsBuilder = new DbContextOptionsBuilder<MtgDeckBuilderIdentityContext>();
            optionsBuilder.UseSqlServer(connectionString);

            return new MtgDeckBuilderIdentityContext(optionsBuilder.Options);
        }
    }
}
