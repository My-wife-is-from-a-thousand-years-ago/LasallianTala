using System.ComponentModel.DataAnnotations;
using BenildeTrack.Models;

namespace BenildeTrack.ViewModels;

// The create/edit account form. The attributes below are the validation rules.
public class AccountFormViewModel
{
    // Empty when creating a new account.
    public string? Id { get; set; }

    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, StringLength(100)]
    public string FullName { get; set; } = "";

    [Required]
    public string Role { get; set; } = AppRoles.Student;

    // Only used for students.
    public int? CourseId { get; set; }

    // Required when creating. When editing, leave it empty to keep the current password.
    [DataType(DataType.Password)]
    public string? Password { get; set; }

    // Must match Password (both may be empty when editing). [Compare] checks it on the server and in the browser.
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "The passwords don't match.")]
    [Display(Name = "Confirm password")]
    public string? ConfirmPassword { get; set; }

    // Fills the course dropdown. Not part of the form.
    public List<Course> Courses { get; set; } = new();
}
