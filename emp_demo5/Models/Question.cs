// Models/Question.cs
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace emp_demo5.Models
{
    public class Question
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        [Display(Name = "Section")]
        public string Section { get; set; } = "Competency";


        [StringLength(100)]
        [Display(Name = "Competency")]
        public string Competency { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        [Display(Name = "Level")]
        public string Level { get; set; } = string.Empty;

        [Required]
        [StringLength(1000)]
        [Display(Name = "Definition")]
        public string Definition { get; set; } = string.Empty;


        [StringLength(50)]
        [Display(Name = "Tag")]
        public string? Tag { get; set; }

        [Required]
        [StringLength(200)]
        [Display(Name = "Title")]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        [Display(Name = "Department")]
        public string Department { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Definition ID")]
        public int DefinitionId { get; set; }
    }
}