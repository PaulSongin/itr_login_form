using System.ComponentModel.DataAnnotations;

namespace UserManagementApp.Models.ViewModels;

public class RegisterViewModel
{
    [Required(ErrorMessage = "Name is required.")]
    [StringLength(150, ErrorMessage = "Name must be at most 150 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-mail is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid e-mail address.")]
    [StringLength(255, ErrorMessage = "E-mail must be at most 255 characters.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [MinLength(1, ErrorMessage = "Password cannot be empty.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}
