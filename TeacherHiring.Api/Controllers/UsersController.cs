using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Организация")]
    public class UsersController : ControllerBase
    {
        private readonly TeacherHiringContext _context;

        public UsersController(TeacherHiringContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<User>>> GetUsers([FromQuery] ulong? roleId)
        {
            var query = _context.Users.Include(u => u.Role).AsQueryable();
            if (roleId.HasValue)
                query = query.Where(u => u.RoleId == roleId.Value);
            return await query.ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<User>> GetUser(ulong id)
        {
            var user = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == id);
            if (user == null) return NotFound();
            return user;
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> PutUser(ulong id, User user)
        {
            if (id != user.UserId) return BadRequest();
            var existing = await _context.Users.FindAsync(id);
            if (existing == null) return NotFound();
            if (user.RoleId != existing.RoleId || user.Login != existing.Login || user.Email != existing.Email)
                return BadRequest(new { message = "Изменение данных входа через этот метод запрещено." });
            existing.FirstName = user.FirstName.Trim();
            existing.LastName = user.LastName.Trim();
            existing.MiddleName = user.MiddleName?.Trim();
            existing.Phone = user.Phone?.Trim();
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUser(ulong id)
        {
            var user = await _context.Users.Include(u => u.Role).SingleOrDefaultAsync(u => u.UserId == id);
            if (user == null) return NotFound();
            if (user.Role?.RoleName == "Организация") return Conflict(new { message = "Нельзя удалить профиль организации." });
            _context.Users.Remove(user);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}
