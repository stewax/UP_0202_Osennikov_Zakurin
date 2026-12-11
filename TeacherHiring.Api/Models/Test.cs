using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TeacherHiring.Api.Models
{
    [Table("tests")]
    public class Test
    {
        [Key]
        [Column("test_id")]
        public ulong TestId { get; set; }

        [Column("vacancy_id")]
        public ulong? VacancyId { get; set; }

        [Column("created_by")]
        public ulong CreatedBy { get; set; }

        [Required]
        [MaxLength(255)]
        [Column("test_title")]
        public string TestTitle { get; set; } = string.Empty;

        [Column("description")]
        public string? Description { get; set; }

        [Column("questions", TypeName = "json")]
        public string? Questions { get; set; }

        [Column("time_limit_min")]
        public int? TimeLimitMin { get; set; }

        [Column("passing_score", TypeName = "decimal(5,2)")]
        public decimal? PassingScore { get; set; }

        [Column("created_at")]
        public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey("VacancyId")]
        public Vacancy? Vacancy { get; set; }

        [ForeignKey("CreatedBy")]
        public User? Creator { get; set; }
    }
}
