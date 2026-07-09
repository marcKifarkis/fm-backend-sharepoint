using DmsSharePointApi.DTOs;
using DmsSharePointApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace DmsSharePointApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class LoginController : ControllerBase
    {
        private readonly LoginService _loginService;
        private readonly ILogger<LoginController> _logger;

        public LoginController(LoginService loginService, ILogger<LoginController> logger)
        {
            _loginService = loginService;
            _logger = logger;
        }

        [HttpPost("microsoft")]
        public async Task<ActionResult<ApiResponse<LoginResponse>>> LoginWithMicrosoft([FromBody] MicrosoftLoginRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.IdToken))
            {
                _logger.LogWarning("Microsoft login rejected: missing id token.");
                return BadRequest(ApiResponse<LoginResponse>.Fail("Microsoft id token is required."));
            }

            try
            {
                _logger.LogInformation("Microsoft login request received. Token length: {TokenLength}", request.IdToken.Length);
                var user = await _loginService.LoginWithMicrosoftAsync(request.IdToken);
                _logger.LogInformation(
                    "Microsoft login succeeded for user {UserId}, email {Email}, oid {Oid}, role {Role}.",
                    user.Id,
                    user.Email,
                    user.Oid,
                    user.Role);
                return Ok(ApiResponse<LoginResponse>.Ok(user, "Login successful."));
            }
            catch (SecurityTokenException ex)
            {
                _logger.LogWarning(ex, "Microsoft login rejected while validating token.");
                return Unauthorized(ApiResponse<LoginResponse>.Fail(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Microsoft login failed.");
                return BadRequest(ApiResponse<LoginResponse>.Fail(ex.Message));
            }
        }
    }
}
