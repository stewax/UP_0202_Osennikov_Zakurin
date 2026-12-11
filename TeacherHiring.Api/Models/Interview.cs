using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TeacherHiring.Api.Models
{
    [Table("interviews")]
    public class Interview
    {
        [Key]
        [Column("interview_id")]
        public ulong InterviewId { get; set; }

        [Column("application_id")]
        public ulong ApplicationId { get; set; }

        [Column("organizer_id")]
        public ulong OrganizerId { get; set; }

        [Column("scheduled_at")]
        public DateTime ScheduledAt { get; set; }

        [MaxLength(255)]
        [Column("location")]
        public string? Location { get; set; }

        [Column("meeting_url")]
        public string? MeetingUrl { get; set; }

        [Required]
        [Column("status")]
        public string Status { get; set; } = "Запланировано";

        [Column("feedback")]
        public string? Feedback { get; set; }

        [Column("created_at")]
        public DateTime? CreatedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey("ApplicationId")]
        public Application? Application { get; set; }

        [ForeignKey("OrganizerId")]
        public User? Organizer { get; set; }
    }
}
