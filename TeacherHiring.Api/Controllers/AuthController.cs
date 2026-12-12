using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly TeacherHiringContext _db;
    private readonly IConfiguration _configuration;

    public AuthController(TeacherHiringContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    public record RegisterRequest(
        string Email, string Password, string FirstName,
        string LastName, string? MiddleName, string? Phone);

    public record LoginRequest(string Login, string Password);

    public record AuthResponse(
        string Token, DateTime ExpiresAt, ulong UserId,
        string Login, string Role, bool MustChangePassword, string FullName, string? OrganizationName);

    [Authorize(Roles = "Организация")]
    [HttpPost("/api/users")]
    public Task<IActionResult> CreateCandidate(RegisterRequest request) =>
        RegisterCandidate(request);

    [HttpPost("candidate/register")]
    public Task<IActionResult> RegisterCandidate(RegisterRequest request) =>
        Register(request, "Кандидат");

    // Первичная настройка единственной учётной записи организации.
    [HttpPost("organization/register")]
    public Task<IActionResult> InitializeOrganization(RegisterRequest request) =>
        Register(request, "Организация");

    private static bool ValidPassword(string password) =>
        !string.IsNullOrWhiteSpace(password) && password.Length >= 8 && Encoding.UTF8.GetByteCount(password) <= 72;

    private async Task<IActionResult> Register(RegisterRequest request, string roleName)
    {
        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName)
            || request.FirstName.Trim().Length > 100 || request.LastName.Trim().Length > 100 ||
            request.MiddleName?.Trim().Length > 100 || request.Phone?.Trim().Length > 30)
            return BadRequest(new { message = "Проверьте имя, фамилию и контактные данные." });
        if (!ValidPassword(request.Password))
            return BadRequest(new { message = "Пароль должен содержать минимум 8 символов и занимать до 72 байт UTF-8." });

        var email = request.Email.Trim().ToLowerInvariant();
        if (email.Length > 100 || email.Any(char.IsWhiteSpace) || !new EmailAddressAttribute().IsValid(email))
            return BadRequest(new { message = "Проверьте адрес электронной почты." });

        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var role = roleName == "Организация"
            ? (await _db.Roles.FromSqlInterpolated($"SELECT * FROM roles WHERE role_name = {roleName} FOR UPDATE").ToListAsync()).Single()
            : await _db.Roles.SingleAsync(r => r.RoleName == roleName);
        if (roleName == "Организация" && await _db.Users.AnyAsync(u => u.RoleId == role.RoleId))
            return Conflict(new { message = "Организация уже зарегистрирована. Войдите в существующий профиль." });
        if (await _db.Users.AnyAsync(x => x.Email == email || x.Login == email))
            return Conflict(new { message = "Пользователь с такой почтой уже существует." });

        var user = new User
        {
            RoleId = role.RoleId, Email = email, Login = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            FirstName = request.FirstName.Trim(), LastName = request.LastName.Trim(),
            MiddleName = request.MiddleName?.Trim(), Phone = request.Phone?.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return IssueToken(user, roleName);
    }

    [HttpPost("candidate/login")]
    public Task<IActionResult> CandidateLogin(LoginRequest request) =>
        LoginByRole(request, "Кандидат");

    [HttpPost("organization/login")]
    public Task<IActionResult> OrganizationLogin(LoginRequest request) =>
        LoginByRole(request, "Организация");

    [HttpPost("employee/login")]
    public Task<IActionResult> EmployeeLogin(LoginRequest request) =>
        LoginByRole(request, "Сотрудник");


    public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!ulong.TryParse(idText, out var userId)) return Unauthorized();
        if (!ValidPassword(request.NewPassword) || request.NewPassword == request.CurrentPassword)
            return BadRequest(new { message = "Выберите другой пароль от 8 символов, до 72 байт UTF-8." });
        var user = await _db.Users.FindAsync(userId);
        if (user == null || !BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
            return Unauthorized(new { message = "Текущий пароль указан неверно." });
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.MustChangePassword = false;
        await _db.SaveChangesAsync();
        return Ok(new { message = "Пароль успешно изменён." });
    }

    private async Task<IActionResult> LoginByRole(LoginRequest request, string expectedRole)
    {
        var login = request.Login.Trim();
        if (login.Length == 0 || string.IsNullOrEmpty(request.Password))
            return BadRequest(new { message = "Заполните логин и пароль." });
        var user = await _db.Users.Include(x => x.Role).Include(x => x.Employee)
            .Where(x => x.Role!.RoleName == expectedRole)
            .FirstOrDefaultAsync(x => x.Login == login || (expectedRole != "Сотрудник" && x.Email == login));

        if (user == null || user.Role?.RoleName != expectedRole || user.Employee?.EmploymentStatus == "Уволен" ||
            !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return Unauthorized(new { message = "Неверный логин или пароль." });

        return IssueToken(user, expectedRole);
    }

    private IActionResult IssueToken(User user, string expectedRole)
    {
        var expires = DateTime.UtcNow.AddMinutes(
            _configuration.GetValue<int>("Jwt:ExpiresMinutes", 60));

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new Claim(ClaimTypes.Name, user.Login),
            new Claim(ClaimTypes.Role, expectedRole)
        };

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            _configuration["Jwt:Issuer"],
            _configuration["Jwt:Audience"],
            claims,
            expires: expires,
            signingCredentials: credentials);

        return Ok(new AuthResponse(
            new JwtSecurityTokenHandler().WriteToken(token),
            expires, user.UserId, user.Login, expectedRole,
            user.MustChangePassword, $"{user.FirstName} {user.LastName}".Trim(),
            expectedRole == "Организация" ? _configuration["OrganizationName"] : null));
    }
}
