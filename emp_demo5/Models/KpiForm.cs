using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace emp_demo5.Models
{
    public class KpiForm
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [StringLength(200)]
        [Display(Name = "Form Name")]
        public string? FormName { get; set; }

        
        [Display(Name = "Employee HR Code")]
        public int? EmployeeHrCode { get; set; }

        [StringLength(100)]
        [Display(Name = "Department Name")]
        public string? DepartmentName { get; set; }

        [StringLength(100)]
        [Display(Name = "Title")]
        public string? Title { get; set; }

        [StringLength(100)]
        [Display(Name = "Section")]
        public string? Section { get; set; } = "KPI";

        [StringLength(1000)]
        [Display(Name = "KPI Text")]
        public string? KpiText { get; set; }

        [Required]
        [Display(Name = "KPI ID")]
        public int KpiId { get; set; }

        [StringLength(50)]
        [Display(Name = "Tag")]
        public string? Tag { get; set; }

        [Display(Name = "Evaluation HR Code")]
        public int? EvaluationHrCode { get; set; }

        // KPI Score Band Fields
        [Display(Name = "Min UnAcceptable")]
        public int? MinUnAcceptable { get; set; }
        [Display(Name = "Max UnAcceptable")]
        public int? MaxUnAcceptable { get; set; }

        [Display(Name = "Min Acceptable")]
        public int? MinAcceptable { get; set; }
        [Display(Name = "Max Acceptable")]
        public int? MaxAcceptable { get; set; }

        [Display(Name = "Min Good")]
        public int? MinGood { get; set; }
        [Display(Name = "Max Good")]
        public int? MaxGood { get; set; }

        [Display(Name = "Min V.Good")]
        public int? MinVGood { get; set; }
        [Display(Name = "Max V.Good")]
        public int? MaxVGood { get; set; }

        [Display(Name = "Min OutStanding")]
        public int? MinOutStanding { get; set; }
        [Display(Name = "Max OutStanding")]
        public int? MaxOutStanding { get; set; }

        [Required]
        [Display(Name = "KPI Form Identifier")]
        public int? KpiFormIdentifier { get; set; } // Renamed for clarity

        // --- Navigation Properties ---
        [ForeignKey("EmployeeHrCode")]
        public virtual Employee? Employee { get; set; }

        [ForeignKey("KpiId")]
        public virtual Kpi? Kpi { get; set; }

        [ForeignKey("EvaluationHrCode")]
        public virtual Employee? Evaluator { get; set; }
    }
}
