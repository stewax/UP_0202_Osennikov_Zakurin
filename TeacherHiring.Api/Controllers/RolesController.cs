using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Data;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Организация")]
    public class RolesController : ControllerBase
    {
        private readonly TeacherHiringContext _context;

        public RolesController(TeacherHiringContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Role>>> GetRoles()
        {
            return await _context.Roles.ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Role>> GetRole(ulong id)
        {
            var role = await _context.Roles.FindAsync(id);
            if (role == null) return NotFound();
            return role;
        }

        private static bool Reserved(string name) =>
            name is "Организация" or "Кандидат" or "Сотрудник";

        [HttpPost]
        public async Task<ActionResult<Role>> PostRole(Role role)
        {
            if (Reserved(role.RoleName)) return Conflict();
            role.Users.Clear();
            _context.Roles.Add(role);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetRole), new { id = role.RoleId }, role);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> PutRole(ulong id, Role role)
        {
            if (id != role.RoleId) return BadRequest();
            var current = await _context.Roles.FindAsync(id);
            if (current == null) return NotFound();
            if (Reserved(current.RoleName) || Reserved(role.RoleName)) return Conflict();
            current.RoleName = role.RoleName;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteRole(ulong id)
        {
            var role = await _context.Roles.FindAsync(id);
            if (role == null) return NotFound();
            if (Reserved(role.RoleName)) return Conflict();
            _context.Roles.Remove(role);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}
