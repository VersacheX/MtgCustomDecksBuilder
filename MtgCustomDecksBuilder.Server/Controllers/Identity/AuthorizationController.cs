using BObj.Models.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MtgDeckBuilderServices;

namespace MtgCustomDecksBuilder.Server.Controllers.Identity
{
    [Route("[controller]/[action]")]
    public class AuthorizationController : Controller
    {
        private readonly IMtgApiAuthorizationService _authService;

        public AuthorizationController(IMtgApiAuthorizationService authService)
        {
            _authService = authService;
        }

        [AllowAnonymous]
        [HttpPost]
        public async Task<IActionResult> Authenticate([FromBody] UserCredential model)
        {
            if (model == null)
                return BadRequest();

            var result = await _authService.AuthenticateAndSignInAsync(HttpContext, model.Username, model.Password);
            if (result == null)
                return Unauthorized();

            return Ok(result);
        }

        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await _authService.LogoutAsync(HttpContext);
            return RedirectToAction("login");
        }
    }
}
