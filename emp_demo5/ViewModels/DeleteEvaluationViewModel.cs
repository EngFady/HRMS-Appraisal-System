using System.ComponentModel.DataAnnotations;

namespace emp_demo5.ViewModels
{
    public class DeleteEvaluationViewModel
    {
        [Display(Name = "Employee HR Codes")]
        [Required(ErrorMessage = "Please enter at least one employee HR code.")]
        public string EmployeeHrCodes { get; set; }
    }
}