using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace emp_demo5.Models
{
 
    public class AdherenceScore
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        [Required]
        public int EmployeeHrCode { get; set; }
        [ForeignKey("EmployeeHrCode")]
        public virtual Employee? Employee { get; set; }

        [Required]
        public int Score { get; set; }

        [StringLength(2000)] // Set a max length for the comment
        public string? Comment { get; set; }
        // The year this score is for (e.g., 2025)
    }
}