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
    }

    public class MyUser : IdentityUser { }
}
