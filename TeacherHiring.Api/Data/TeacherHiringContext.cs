using Microsoft.EntityFrameworkCore;
using TeacherHiring.Api.Models;

namespace TeacherHiring.Api.Data
{
    public class TeacherHiringContext : DbContext
    {
        public TeacherHiringContext(DbContextOptions<TeacherHiringContext> options)
            : base(options)
        {
        }

        public DbSet<Role> Roles { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Vacancy> Vacancies { get; set; }
        public DbSet<Resume> Resumes { get; set; }
        public DbSet<Application> Applications { get; set; }
        public DbSet<Test> Tests { get; set; }
        public DbSet<TestAttempt> TestAttempts { get; set; }
        public DbSet<Interview> Interviews { get; set; }
        public DbSet<ResumeAnalysis> ResumeAnalyses { get; set; }
        public DbSet<Employee> Employees { get; set; }

        public async Task CancelUpcomingInterviews(ulong applicationId)
        {
            var upcoming = await Interviews.Where(i => i.ApplicationId == applicationId &&
                i.Status == "Запланировано" && i.ScheduledAt > DateTime.UtcNow).ToListAsync();
            foreach (var interview in upcoming) interview.Status = "Отменено";
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Employee>().HasIndex(e => e.PersonnelNumber).IsUnique();
            modelBuilder.Entity<TestAttempt>().HasIndex(a => new { a.TestId, a.ApplicationId }).IsUnique();
            modelBuilder.Entity<TestAttempt>().Property(a => a.CompletedAt).IsConcurrencyToken();
            modelBuilder.Entity<Application>().Property(a => a.Status).IsConcurrencyToken();
            modelBuilder.Entity<Interview>().Property(i => i.Status).IsConcurrencyToken();

            modelBuilder.Entity<Application>()
                .HasIndex(a => new { a.VacancyId, a.CandidateId })
                .IsUnique();

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Login)
                .IsUnique();

            modelBuilder.Entity<Role>()
                .HasIndex(r => r.RoleName)
                .IsUnique();

            modelBuilder.Entity<Employee>()
                .HasOne(e => e.User)
                .WithOne(u => u.Employee)
                .HasForeignKey<Employee>(e => e.UserId);
        }
    }
}
