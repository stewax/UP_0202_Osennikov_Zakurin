using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TeacherHiring.Api.Models
{
    [Table("resumes")]
    public class Resume
    {
        [Key]
        [Column("resume_id")]
        public ulong ResumeId { get; set; }

        [Column("candidate_id")]
        public ulong CandidateId { get; set; }

        [MaxLength(255)]
        [Column("resume_title")]
        public string? ResumeTitle { get; set; }

        [Column("file_path")]
        public string? FilePath { get; set; }

        [Column("extracted_text")]
        public string? ExtractedText { get; set; }

        [Column("education")]
        public string? Education { get; set; }

        [Column("work_experience")]
        public string? WorkExperience { get; set; }

        [Column("skills", TypeName = "json")]
        public string? Skills { get; set; }

        [Column("created_at")]
        public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey("CandidateId")]
        public User? Candidate { get; set; }
    }
}
