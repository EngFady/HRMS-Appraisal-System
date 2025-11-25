using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace emp_demo5.Models
{
    public class Kpi
    {

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        [StringLength(50)]
        [Display(Name = "Section")]
        public string Section { get; set; } = "KPI";

        [Required]
        [StringLength(1000)]
        [Display(Name = "KBIS")]
        public string Kbis { get; set; }


        [Required]
        [Display(Name = "Min UnAcceptable")]
        public int MinUnAcceptable { get; set; } = 0;

        [Required]
        [Display(Name = "Max UnAcceptable")]
        public int MaxUnAcceptable { get; set; }



        [Required]
        [Display(Name = "Min Acceptable")]
        public int MinAcceptable { get; set; }


        [Required]
        [Display(Name = "Max Acceptable")]
        public int MaxAcceptable { get; set; }



        [Required]
        [Display(Name = "Min Good")]
        public int MinGood { get; set; }

        [Required]
        [Display(Name = "Max Good")]
        public int MaxGood { get; set; }




        [Required]
        [Display(Name = "Min V.Good")]
        public int MinVGood { get; set; }

        [Required]
        [Display(Name = "Max V.Good")]
        public int MaxVGood { get; set; }




        [Required]
        [Display(Name = "Min OutStanding")]
        public int MinOutStanding { get; set; }

        [Required]
        [Display(Name = "Max OutStanding")]
        public int MaxOutStanding { get; set; }



        [Required]
        [StringLength(100)]
        [Display(Name = "Department")]
        public string Department { get; set; } = string.Empty;


        [Required]
        [StringLength(200)]
        [Display(Name = "Title")]
        public string Title { get; set; } = string.Empty;



        [StringLength(50)]
        [Display(Name = "Tag")]
        public string? Tag { get; set; }


        [Required]
        [Display(Name = "Kpi ID")]
        public int KpiId { get; set; }
    }
}
