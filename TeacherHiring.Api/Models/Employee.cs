using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TeacherHiring.Api.Models
{
    [Table("employees")]
    public class Employee
    {
        [Key]
        [Column("employee_id")]
        public ulong EmployeeId { get; set; }

        [Column("user_id")]
        public ulong UserId { get; set; }

        [Column("application_id")]
        public ulong? ApplicationId { get; set; }

        [Required]
        [MaxLength(150)]
        [Column("position_name")]
        public string PositionName { get; set; } = string.Empty;

        [MaxLength(50)]
        [Column("personnel_number")]
        public string? PersonnelNumber { get; set; }

        [Required]
        [Column("employment_status")]
        public string EmploymentStatus { get; set; } = "Принят на работу";

        [Required]
        [Column("employment_type")]
        public string EmploymentType { get; set; } = "Полная занятость";

        [Column("hire_date", TypeName = "date")]
        public DateOnly HireDate { get; set; }

        [Column("contract_end_date", TypeName = "date")]
        public DateOnly? ContractEndDate { get; set; }

        [Column("dismissal_date", TypeName = "date")]
        public DateOnly? DismissalDate { get; set; }

        [Column("salary", TypeName = "decimal(12,2)")]
        public decimal? Salary { get; set; }

        [Column("notes")]
        public string? Notes { get; set; }

        [Column("created_at")]
        public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;

        [Column("updated_at")]
        public DateTime? UpdatedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey("UserId")]
        public User? User { get; set; }

        [ForeignKey("ApplicationId")]
        public Application? Application { get; set; }
    }
}
