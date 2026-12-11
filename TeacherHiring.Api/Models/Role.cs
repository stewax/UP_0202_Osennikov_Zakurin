using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TeacherHiring.Api.Models
{
    [Table("roles")]
    public class Role
    {
        [Key]
        [Column("role_id")]
        public ulong RoleId { get; set; }

        [Required]
        [MaxLength(30)]
        [Column("role_name")]
        public string RoleName { get; set; } = string.Empty;

        public ICollection<User> Users { get; set; } = new List<User>();
    }
}
