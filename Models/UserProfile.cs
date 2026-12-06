namespace YiFangLab.Models;

public class UserProfile
{
    public int UserId { get; set; }

    public required string DisplayName { get; set; }

    public string? College { get; set; }

    public string? Major { get; set; }

    public string? Grade { get; set; }

    public string? Bio { get; set; }

    public byte[]? AvatarData { get; set; }

    public string? AvatarContentType { get; set; }

    public DateTime? AvatarUpdatedAt { get; set; }

    public AppUser? User { get; set; }
}