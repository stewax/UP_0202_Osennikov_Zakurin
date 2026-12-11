using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TeacherHiring.Api.Models
{
    [Table("test_attempts")]
    public class TestAttempt
    {
        [Key]
        [Column("attempt_id")]
        public ulong AttemptId { get; set; }

        [Column("test_id")]
        public ulong TestId { get; set; }

        [Column("application_id")]
        public ulong ApplicationId { get; set; }

        [Column("answers", TypeName = "json")]
        public string? Answers { get; set; }

        [Column("score", TypeName = "decimal(5,2)")]
        public decimal? Score { get; set; }

        [Column("started_at")]
        public DateTime? StartedAt { get; set; } = DateTime.UtcNow;

        [Column("completed_at")]
        public DateTime? CompletedAt { get; set; }

        [Required]
        [Column("result_status")]
        public string ResultStatus { get; set; } = "В процессе";

        [ForeignKey("TestId")]
        public Test? Test { get; set; }

        [ForeignKey("ApplicationId")]
        public Application? Application { get; set; }
    }
}
