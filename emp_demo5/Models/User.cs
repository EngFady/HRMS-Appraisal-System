// Models/User.cs
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace emp_demo5.Models
{

    public class User
    {
        public int Id { get; set; }

        [Required]
        [Display(Name = "HR Code")]
        public int HRCode { get; set; }

        [Required]
        public string PasswordHash { get; set; }

        public DateTime CreatedDate { get; set; }
        public DateTime LastPasswordChangeDate { get; set; }

        [Display(Name = "Must Change Password")]
        public bool MustChangePassword { get; set; } = true;

        [Display(Name = "Is Active")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "Is Admin")]
        public bool IsAdmin { get; set; } = false;

        // Navigation property to Employee
        [ForeignKey("HRCode")]
        public virtual Employee Employee { get; set; }



       
        /// <summary>
        /// A collection of controller permissions assigned to this user.
        /// This creates the relationship to the UserPermissions table.
        /// </summary>
        public virtual ICollection<UserPermission> Permissions { get; set; }

        // Value converters for Oracle compatibility
        public static ValueConverter<bool, int> BoolToIntConverter = new ValueConverter<bool, int>(
            v => v ? 1 : 0,
            v => v == 1
        );
    }

    /// <summary>
    /// This ViewModel is used for the Create User page.
    /// </summary>
    public class UserViewModel
    {
        [Required]
        [Display(Name = "HR Code")]
        [Range(1, int.MaxValue, ErrorMessage = "Please enter a valid HR Code")]
        public int HRCode { get; set; }

        [Display(Name = "Is Admin")]
        public bool IsAdmin { get; set; }

        [Required]
        [StringLength(100, ErrorMessage = "The {0} must be at least {2} characters long.", MinimumLength = 8)]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Confirm password")]
        [Compare("Password", ErrorMessage = "The password and confirmation password do not match.")]
        public string ConfirmPassword { get; set; }

        /// <summary>
        /// Holds the list of controller names selected by the admin in the create user form.
        /// </summary>
        [Display(Name = "Accessible Controllers")]
        public List<string> SelectedControllers { get; set; } = new List<string>();

        /// <summary>
        /// Provides the list of all available controllers to be displayed as checkboxes in the view.
        /// </summary>
        public IEnumerable<SelectListItem> AllControllers { get; set; } = new List<SelectListItem>();
    }

    /// <summary>
    /// This ViewModel is used for the Edit User page.
    /// </summary>
    public class EditUserViewModel
    {
        public int Id { get; set; }

        [Display(Name = "HR Code")]
        public int HRCode { get; set; } // Read-only in the view

        [Display(Name = "Is Admin")]
        public bool IsAdmin { get; set; }

        [Display(Name = "Accessible Controllers")]
        public List<string> SelectedControllers { get; set; } = new List<string>();

        public IEnumerable<SelectListItem> AllControllers { get; set; } = new List<SelectListItem>();
    }


    /// <summary>
    /// This ViewModel is used for the login page.
    /// </summary>
    public class LoginViewModel
    {
        [Required]
        [Display(Name = "HR Code")]
        public int HRCode { get; set; }

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; }
    }

    /// <summary>
    /// This ViewModel is used for the change password page.
    /// </summary>
    public class ChangePasswordViewModel
    {
        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "Current Password")]
        public string CurrentPassword { get; set; }

        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "New Password")]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters long")]
        public string NewPassword { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Confirm New Password")]
        [Compare("NewPassword", ErrorMessage = "The new password and confirmation password do not match.")]
        public string ConfirmPassword { get; set; }
    }
}
