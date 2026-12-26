using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MtgCustomDecksBuilder.Server.Schema.ApplicationDbContext
{
    public class MtgDeckBuilderIdentityContext : IdentityDbContext<MyUser>
    {
        public MtgDeckBuilderIdentityContext(DbContextOptions<MtgDeckBuilderIdentityContext> options)
            : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<IdentityUserLogin<string>>(entity =>
            {
                entity.Property(x => x.LoginProvider).HasMaxLength(128);
                entity.Property(x => x.ProviderKey).HasMaxLength(128);
            });

            builder.Entity<IdentityUserToken<string>>(entity =>
            {
                entity.Property(x => x.LoginProvider).HasMaxLength(128);
                entity.Property(x => x.Name).HasMaxLength(128);
            });
        }
    }

    public class MyUser : IdentityUser { }
}
