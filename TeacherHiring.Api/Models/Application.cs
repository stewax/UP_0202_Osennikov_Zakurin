using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TeacherHiring.Api.Models
{
    [Table("applications")]
    public class Application
    {
        [Key]
        [Column("application_id")]
        public ulong ApplicationId { get; set; }

        [Column("vacancy_id")]
        public ulong VacancyId { get; set; }

        [Column("candidate_id")]
        public ulong CandidateId { get; set; }

        [Column("resume_id")]
        public ulong? ResumeId { get; set; }

        [Required]
        [Column("status")]
        public string Status { get; set; } = "Отправлен";

        [Column("cover_letter")]
        public string? CoverLetter { get; set; }

        [Column("ai_score", TypeName = "decimal(5,2)")]
        public decimal? AiScore { get; set; }

        [Column("applied_at")]
        public DateTime? AppliedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey("VacancyId")]
        public Vacancy? Vacancy { get; set; }

        [ForeignKey("CandidateId")]
        public User? Candidate { get; set; }

        [ForeignKey("ResumeId")]
        public Resume? Resume { get; set; }
    }
}
