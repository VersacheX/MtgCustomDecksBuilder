using Microsoft.Extensions.Configuration;
using BObj.Models.Identity;
using Persistence.Schema;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;


namespace MtgDeckBuilderServices
{
    public class MtgApiAuthorizationService : IMtgApiAuthorizationService
    {
        private readonly MtgCustomDecksBuilderContext _context;
        private readonly IConfiguration _configuration;
        private readonly IJwtTokenManager _jwt;

        public MtgApiAuthorizationService(MtgCustomDecksBuilderContext context, IConfiguration configuration, IJwtTokenManager jwtManager)
        {
            _context = context;
            _configuration = configuration;
            _jwt = jwtManager;
        }

        public async Task<UserCredential?> AuthenticateAsync(string username, string password)
        {
            var user = _context.Users.FirstOrDefault(x => x.Username == username);
            if (user == null || !VerifyPassword(password, user.Password))
                return null;

            return new UserCredential
            {
                Username = user.Username,
                UserPK = user.UserPk
            };
        }

        private  bool VerifyPassword(string inputPassword, string storedHash)
        {
            var salt = _configuration["PasswordHashing:Salt"];
            var inputHash = ComputeSha256Hash(inputPassword, salt);
            return inputHash == storedHash;
        }

        private string ComputeSha256Hash(string input, string salt)
        {
            using var sha256 = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(input + salt);
            var hashBytes = sha256.ComputeHash(bytes);
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
        }

        public void SetAuthCookie(HttpContext context, string token)
        {
            var options = new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddDays(7),
                HttpOnly = true,
                IsEssential = true,
                Domain = context.Request.Host.Host,
                SameSite = SameSiteMode.Strict,
                Secure = true
            };
#if DEBUG
            options.Secure = false;
#endif
            try
            {
                context.Response.Cookies.Append("mtgdb_auth_cookie", token, options);
            }
            catch (Exception ex)
            {

            }
        }

        public async Task<UserCredential?> AuthenticateAndSignInAsync(HttpContext context, string username, string password)
        {
            var userCredential = await AuthenticateAsync(username, password);
            if (userCredential == null)
                return null;

            var token = CreateToken(context, userCredential);

            SetAuthCookie(context, token);

            userCredential.TokenExpiration = DateTime.UtcNow.AddDays(7).ToString();
            userCredential.AuthData = token;
            return userCredential;
        }

        public Task LogoutAsync(HttpContext context)
        {
            context.Response.Cookies.Delete("mtgdb_auth_cookie");
            // Optionally deactivate token here
            return Task.CompletedTask;
        }

        public string CreateToken(HttpContext context, UserCredential user)
        {
            return _jwt.CreateToken(user);
        }
    }
}