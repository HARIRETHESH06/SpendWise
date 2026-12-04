using System.Security.Claims;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ProfileController(AppDbContext db, ITokenService tokens) : ControllerBase
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<ProfileDto>> Get(CancellationToken ct)
    {
        var userId = UserId;
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return NotFound();

        return new ProfileDto
        {
            Name = user.Name,
            Email = user.Email,
            CreatedAt = user.CreatedAt,
            MonthlyBudget = user.MonthlyBudget
        };
    }

    /// <summary>
    /// Change your name and, optionally, your password.
    /// Returns a fresh token because the user's name is stored inside the JWT.
    /// </summary>
    [HttpPut]
    public async Task<ActionResult<AuthResponse>> Update(UpdateProfileRequest req, CancellationToken ct)
    {
        var userId = UserId;
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return NotFound();

        user.Name = req.Name.Trim();

        if (!string.IsNullOrEmpty(req.NewPassword))
        {
            // A wrong current password is a 400, not a 401: the Angular interceptor logs the user out on any 401.
            if (string.IsNullOrEmpty(req.CurrentPassword) ||
                !BCrypt.Net.BCrypt.Verify(req.CurrentPassword, user.PasswordHash))
            {
                return BadRequest(new ProblemDetails { Title = "Your current password is incorrect." });
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword);
        }

        await db.SaveChangesAsync(ct);

        return new AuthResponse { Token = tokens.CreateToken(user), Name = user.Name, Email = user.Email };
    }
}
