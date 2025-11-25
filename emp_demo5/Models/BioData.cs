using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace emp_demo5.Models
{

    public class BioData
    {

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        [Required]
        public int HrCode { get; set; }
        [ForeignKey("HrCode")]
        public virtual Employee? Employee { get; set; }
        public float WorkingFromHome { get; set; }
        public float WorkingFromOffice { get; set; }
        public float SickLeave { get; set; }
        public float AnnualCasualLeave { get; set; }
        public float Other { get; set; }
    }
}
