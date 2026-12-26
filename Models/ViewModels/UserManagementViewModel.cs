namespace UserManagementApp.Models.ViewModels;

public class UserManagementViewModel
{
    public List<UserRowViewModel> Users { get; set; } = [];
    public string? Search { get; set; }
    public int CurrentUserId { get; set; }
}

public class UserRowViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public UserStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime? LastActivityAt { get; set; }
}
