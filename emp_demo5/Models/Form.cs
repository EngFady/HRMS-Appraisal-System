using emp_demo5.Models;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace emp_demo5.Models
{
    // Add an index to the new FormIdentifier for fast lookups.
    [Index(nameof(FormIdentifier))]
    public class Form
    {
        public Form()
        {
            FormName = string.Empty;
            DepartmentName = string.Empty;
            UnitName = string.Empty;
            Title = string.Empty;
            Level = string.Empty;
            Section = string.Empty;
            Competency = string.Empty;
            Tag = string.Empty;
        }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [StringLength(200)]
        [Display(Name = "Form Name")]
        public string? FormName { get; set; }

        /// <summary>
        /// Represents the Employee's HR Code.
        /// This property is now optional for form creation.
        /// - If a value is provided, the form is created specifically for this employee.
        /// - If this is NULL or empty, the system will find all employees matching the Department, Title, and Level
        ///   criteria from the import file and create forms for each of them.
        /// </summary>
        [Display(Name = "Employee HR Code")]
        public int? EmployeeHrCode { get; set; }

        // The following properties are used for "Conditional Grouping".
        // They are used to filter both the employees (if EmployeeHrCode is null)
        // and the questions from the question bank.
        [StringLength(100)]
        [Display(Name = "Department Name")]
        public string? DepartmentName { get; set; }

        [StringLength(100)]
        [Display(Name = "Unit Name")]
        public string? UnitName { get; set; }

        [StringLength(100)]
        [Display(Name = "Title")]
        public string? Title { get; set; }

        [StringLength(50)]
        [Display(Name = "Level")]
        public string? Level { get; set; }

        [StringLength(100)]
        [Display(Name = "Section")]
        public string? Section { get; set; }

        [StringLength(100)]
        [Display(Name = "Competency")]
        public string? Competency { get; set; }

        /// <summary>
        /// Used to select all questions associated with a specific tag.
        /// </summary>
        [StringLength(50)]
        [Display(Name = "Tag")]
        public string? Tag { get; set; }

        /// <summary>
        /// Used to select a single, specific question by its unique DefinitionId.
        /// </summary>
        [Display(Name = "Definition ID")]
        public int? DefinitionId { get; set; }

        [Display(Name = "Evaluation HR Code")]
        public int? EvaluationHrCode { get; set; }

        [Required]
        [Display(Name = "Score")]
        public int Score { get; set; }

        // Navigation Properties
        [ForeignKey("EmployeeHrCode")]
        public virtual Employee? Employee { get; set; }

        [ForeignKey("DefinitionId")]
        public virtual Question? Question { get; set; }

        [ForeignKey("EvaluationHrCode")]
        public virtual Employee? Evaluator { get; set; }

        /// <summary>
        /// A unique identifier to group related form entries together.
        /// For example, all questions assigned to an employee in a single evaluation period
        /// will share the same FormIdentifier.
        /// </summary>
        [Required]
        [Display(Name = "Form Identifier")]
        public int? FormIdentifier { get; set; }
    }
}
