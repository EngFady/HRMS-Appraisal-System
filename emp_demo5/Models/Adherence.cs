using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace emp_demo5.Models
{
    /// <summary>
    /// Defines the global Adherence question and its scoring bands.
    /// This table should ideally contain only one record.
    /// </summary>
    public class Adherence
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        [StringLength(50)]
        [Display(Name = "Section")]
        public string Section { get; set; } = "Adherence";

        [Required]
        [StringLength(1000)]
        [Display(Name = "Question Text")]
        public string QuestionText { get; set; }

        // --- Audit Information ---
        

        

        // --- Score Bands ---

        [Required]
        [Display(Name = "Min UnAcceptable")]
        public int MinUnAcceptable { get; set; }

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
    }
}

