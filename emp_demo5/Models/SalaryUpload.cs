using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace emp_demo5.Models
{
    public class SalaryUpload
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        public int HrCode { get; set; }

        [Required]
        [Column(TypeName = "decimal(18, 2)")] 
        public decimal Salary { get; set; }

        [Column(TypeName = "decimal(18, 2)")]
        public decimal? Allowance { get; set; }

        [Required]
        public DateTime UploadDate { get; set; } = DateTime.Now;


        [ForeignKey("HrCode")]
        public virtual Employee? Employee { get; set; }
    }
}
