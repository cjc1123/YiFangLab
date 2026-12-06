using Microsoft.EntityFrameworkCore;
using YiFangLab.Models;

namespace YiFangLab.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();

    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    public DbSet<Dataset> Datasets => Set<Dataset>();

    public DbSet<DataSource> DataSources => Set<DataSource>();

    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();

    public DbSet<Experiment> Experiments => Set<Experiment>();

    public DbSet<ExperimentRecord> ExperimentRecords => Set<ExperimentRecord>();

    public DbSet<RecordPoint> RecordPoints => Set<RecordPoint>();

    public DbSet<ExperimentNote> ExperimentNotes => Set<ExperimentNote>();

    public DbSet<ExperimentComment> ExperimentComments => Set<ExperimentComment>();

    public DbSet<ExperimentBookmark> ExperimentBookmarks => Set<ExperimentBookmark>();

    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();

    public DbSet<FeedbackEntry> FeedbackEntries => Set<FeedbackEntry>();

    public DbSet<AuditLogEntry> AuditLogEntries => Set<AuditLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>(user =>
        {
            user.Property(u => u.Account).HasMaxLength(50);
            user.Property(u => u.PasswordHash).HasMaxLength(200);
            user.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
            user.Property(u => u.Status).HasConversion<string>().HasMaxLength(20);
            user.HasIndex(u => u.Account).IsUnique();
        });

        modelBuilder.Entity<UserProfile>(profile =>
        {
            profile.HasKey(p => p.UserId);
            profile.Property(p => p.DisplayName).HasMaxLength(30);
            profile.Property(p => p.College).HasMaxLength(60);
            profile.Property(p => p.Major).HasMaxLength(60);
            profile.Property(p => p.Grade).HasMaxLength(20);
            profile.Property(p => p.Bio).HasMaxLength(500);
            profile.Property(p => p.AvatarContentType).HasMaxLength(100);
            profile.HasOne(p => p.User).WithOne(u => u.Profile)
                .HasForeignKey<UserProfile>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Dataset>(dataset =>
        {
            dataset.Property(d => d.Name).HasMaxLength(80);
            dataset.Property(d => d.Version).HasMaxLength(20);
            dataset.Property(d => d.FilePath).HasMaxLength(400);
            dataset.Property(d => d.FieldDescription).HasMaxLength(1000);
            dataset.Property(d => d.Category).HasConversion<string>().HasMaxLength(20);
            dataset.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
            dataset.HasIndex(d => new { d.Name, d.Version }).IsUnique();
            // Deleting an author keeps the dataset; it only loses the attribution.
            dataset.HasOne<AppUser>().WithMany()
                .HasForeignKey(d => d.CreatedById)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<DataSource>(source =>
        {
            source.Property(s => s.Name).HasMaxLength(100);
            source.Property(s => s.Url).HasMaxLength(300);
            source.Property(s => s.Note).HasMaxLength(500);
            source.HasOne(s => s.Dataset).WithMany(d => d.Sources)
                .HasForeignKey(s => s.DatasetId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ImportBatch>(batch =>
        {
            batch.Property(b => b.OriginalFileName).HasMaxLength(260);
            batch.Property(b => b.StoredPath).HasMaxLength(400);
            batch.Property(b => b.FailureReason).HasMaxLength(500);
            batch.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);
            batch.HasOne(b => b.Dataset).WithMany(d => d.ImportBatches)
                .HasForeignKey(b => b.DatasetId)
                .OnDelete(DeleteBehavior.Cascade);
            batch.HasOne<AppUser>().WithMany()
                .HasForeignKey(b => b.UploadedById)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Experiment>(experiment =>
        {
            experiment.Property(e => e.Title).HasMaxLength(80);
            experiment.Property(e => e.Summary).HasMaxLength(500);
            experiment.Property(e => e.PromptPath).HasMaxLength(300);
            experiment.Property(e => e.Type).HasConversion<string>().HasMaxLength(30);
            experiment.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
            experiment.HasIndex(e => e.SortOrder);
            experiment.HasOne(e => e.Dataset).WithMany()
                .HasForeignKey(e => e.DatasetId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ExperimentRecord>(record =>
        {
            record.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
            record.HasOne<Experiment>().WithMany()
                .HasForeignKey(r => r.ExperimentId)
                .OnDelete(DeleteBehavior.Cascade);
            record.HasOne<AppUser>().WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            record.HasIndex(r => new { r.UserId, r.ExperimentId, r.CreatedAt });
        });

        modelBuilder.Entity<RecordPoint>(point =>
        {
            point.Property(p => p.Split).HasConversion<string>().HasMaxLength(20);
            point.HasOne<ExperimentRecord>().WithMany()
                .HasForeignKey(p => p.RecordId)
                .OnDelete(DeleteBehavior.Cascade);
            point.HasIndex(p => new { p.RecordId, p.Sequence }).IsUnique();
        });

        modelBuilder.Entity<ExperimentNote>(note =>
        {
            note.Property(n => n.Title).HasMaxLength(100);
            note.Property(n => n.Summary).HasMaxLength(300);
            note.Property(n => n.Visibility).HasConversion<string>().HasMaxLength(20);
            note.Property(n => n.Status).HasConversion<string>().HasMaxLength(20);
            note.HasOne<Experiment>().WithMany()
                .HasForeignKey(n => n.ExperimentId)
                .OnDelete(DeleteBehavior.Cascade);
            note.HasOne<AppUser>().WithMany()
                .HasForeignKey(n => n.AuthorId)
                .OnDelete(DeleteBehavior.Cascade);
            note.HasIndex(n => new { n.ExperimentId, n.UpdatedAt });
        });

        modelBuilder.Entity<ExperimentComment>(comment =>
        {
            comment.Property(c => c.Body).HasMaxLength(2000);
            comment.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
            // Replies point at a parent comment; restricting that delete keeps the thread intact.
            comment.HasOne(c => c.Parent).WithMany(c => c.Replies)
                .HasForeignKey(c => c.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
            comment.HasOne<Experiment>().WithMany()
                .HasForeignKey(c => c.ExperimentId)
                .OnDelete(DeleteBehavior.Cascade);
            comment.HasOne<AppUser>().WithMany()
                .HasForeignKey(c => c.AuthorId)
                .OnDelete(DeleteBehavior.Cascade);
            comment.HasIndex(c => new { c.ExperimentId, c.CreatedAt });
        });

        modelBuilder.Entity<ExperimentBookmark>(bookmark =>
        {
            bookmark.HasKey(b => new { b.ExperimentId, b.UserId });
            bookmark.HasOne<Experiment>().WithMany()
                .HasForeignKey(b => b.ExperimentId)
                .OnDelete(DeleteBehavior.Cascade);
            bookmark.HasOne<AppUser>().WithMany()
                .HasForeignKey(b => b.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<QuizAttempt>(attempt =>
        {
            attempt.Property(a => a.AnswersJson).HasMaxLength(2000);
            attempt.HasOne<AppUser>().WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            attempt.HasIndex(a => new { a.UserId, a.CreatedAt });
        });

        modelBuilder.Entity<FeedbackEntry>(feedback =>
        {
            feedback.Property(f => f.Category).HasMaxLength(50);
            feedback.Property(f => f.Body).HasMaxLength(2000);
            feedback.Property(f => f.Contact).HasMaxLength(100);
            feedback.Property(f => f.Status).HasConversion<string>().HasMaxLength(20);
            // Feedback should outlive the account that submitted it.
            feedback.HasOne<AppUser>().WithMany()
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.SetNull);
            feedback.HasIndex(f => new { f.Status, f.CreatedAt });
        });

        modelBuilder.Entity<AuditLogEntry>(audit =>
        {
            audit.Property(a => a.Action).HasMaxLength(50);
            audit.Property(a => a.TargetType).HasMaxLength(50);
            audit.Property(a => a.Detail).HasMaxLength(2000);
            // Audit history is kept even if the operator account is removed.
            audit.HasOne<AppUser>().WithMany()
                .HasForeignKey(a => a.ActorId)
                .OnDelete(DeleteBehavior.SetNull);
            audit.HasIndex(a => a.CreatedAt);
        });
    }
}