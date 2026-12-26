using BObj.Models.Identity;
using Microsoft.AspNetCore.Http;

namespace MtgDeckBuilderServices
{
    public interface IMtgApiAuthorizationService
    {
        Task<UserCredential?> AuthenticateAndSignInAsync(HttpContext context, string username, string password);
        Task LogoutAsync(HttpContext context);
    }
}