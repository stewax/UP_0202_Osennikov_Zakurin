using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TeacherHiring.Api.Models
{
    [Table("vacancies")]
    public class Vacancy
    {
        [Key]
        [Column("vacancy_id")]
        public ulong VacancyId { get; set; }

        [Required]
        [MaxLength(255)]
        [Column("title")]
        public string Title { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        [Column("subject_area")]
        public string SubjectArea { get; set; } = string.Empty;

        [Column("description")]
        public string? Description { get; set; }

        [Column("requirements")]
        public string? Requirements { get; set; }

        [MaxLength(50)]
        [Column("employment_type")]
        public string? EmploymentType { get; set; }

        [Column("salary_from", TypeName = "decimal(12,2)")]
        public decimal? SalaryFrom { get; set; }

        [Required]
        [Column("status")]
        public string Status { get; set; } = "Черновик";

        [Column("created_at")]
        public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;

        [Column("updated_at")]
        public DateTime? UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
