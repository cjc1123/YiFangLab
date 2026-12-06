namespace YiFangLab.Models;

public class AuditLogEntry
{
    public int Id { get; set; }

    public int? ActorId { get; set; }

    public required string Action { get; set; }

    public required string TargetType { get; set; }

    public int? TargetId { get; set; }

    public required string Detail { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
