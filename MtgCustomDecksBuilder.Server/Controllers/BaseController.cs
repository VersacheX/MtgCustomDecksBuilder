using Microsoft.AspNetCore.Mvc;

namespace MtgCustomDecksBuilder.Server.Controllers
{
    public class BaseController : Controller
    {
        public BaseController()
        {
        }

        protected int GetUserId()
        {
            string userId = User.Claims.FirstOrDefault(x => x.Type == "UserPK")?.Value;

            int userPk = 0;
            int.TryParse(userId, out userPk);
            return userPk;
        }
    }
}
