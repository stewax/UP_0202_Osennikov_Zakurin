using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TeacherHiring.Api.Models
{
    [Table("resume_analyses")]
    public class ResumeAnalysis
    {
        [Key]
        [Column("analysis_id")]
        public ulong AnalysisId { get; set; }

        [Column("resume_id")]
        public ulong ResumeId { get; set; }

        [Column("vacancy_id")]
        public ulong? VacancyId { get; set; }

        [Column("extracted_skills", TypeName = "json")]
        public string? ExtractedSkills { get; set; }

        [Column("education_summary")]
        public string? EducationSummary { get; set; }

        [Column("experience_summary")]
        public string? ExperienceSummary { get; set; }

        [Column("match_score", TypeName = "decimal(5,2)")]
        public decimal? MatchScore { get; set; }

        [Column("recommendations")]
        public string? Recommendations { get; set; }

        [Column("analyzed_at")]
        public DateTime? AnalyzedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey("ResumeId")]
        public Resume? Resume { get; set; }

        [ForeignKey("VacancyId")]
        public Vacancy? Vacancy { get; set; }
    }
}
