using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace emp_demo5.Models
{
    public class PiriorAppresial
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        [Required]
        public int HrCode { get; set; }
        [ForeignKey("HrCode")]
        public virtual Employee? Employee { get; set; }

        // --- MODIFIED PROPERTIES ---
        // Changed from float to float? to allow null values
        public float? FirstYear { get; set; }
        public float? SecondYear { get; set; }
        public float? ThirdYear { get; set; }
        public float? FourthYear { get; set; }
        public float? FifthYear { get; set; }

    }
}