using emp_demo5.Models;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace emp_demo5.Models
{

    [Index(nameof(FormIdentifier))]
    public class FormAssignment
    {
        [Key]
        public int Id { get; set; }


        [Required]
        [Display(Name = "Form Identifier")]
        public int FormIdentifier { get; set; }


        [Required]
        [Display(Name = "Employee HR Code")]
        public int EmployeeHrCode { get; set; }


        [Display(Name = "Evaluator HR Code")]
        public int? EvaluationHrCode { get; set; }


        [Display(Name = "Question")]
        public int? QuestionId { get; set; }


        [Display(Name = "KPI")]
        public int? KpiId { get; set; }

  
        [Display(Name = "Max Score")]
        public int? MaxScore { get; set; }


        [ForeignKey("EmployeeHrCode")]
        public virtual Employee? Employee { get; set; }

        [ForeignKey("EvaluationHrCode")]
        public virtual Employee? Evaluator { get; set; }

        [ForeignKey("QuestionId")]
        public virtual Question? Question { get; set; }

        [ForeignKey("KpiId")]
        public virtual Kpi? Kpi { get; set; }
    }
}