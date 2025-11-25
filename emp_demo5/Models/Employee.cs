using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace emp_demo5.Models
{
    public class Employee
    {

        public enum Company
        {
            AMC, // Alahly medical company
            SAM  // Sehhat ahl misr
        }
        public Employee()
        {
            // Initialize all non-nullable properties
            FullName = string.Empty;
            Email = string.Empty;
            Sector = string.Empty;
            Department = string.Empty;
            Unit = string.Empty;
            Title = string.Empty;
            Level = string.Empty;
        }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        public int HrCode { get; set; }

        [Required]
        [StringLength(200)]
        public string FullName { get; set; }

        [Required]
        [StringLength(200)]
        [EmailAddress]
        public string Email { get; set; }

        [Required]
        public DateTime StartingDate { get; set; } = DateTime.Now;

        [StringLength(100)]
        public string Sector { get; set; }

        public Company? CompanyName { get; set; }
        [StringLength(100)]
        public string Department { get; set; }

        [StringLength(100)]
        public string Unit { get; set; }

        [StringLength(100)]
        public string Title { get; set; }

        [StringLength(50)]
        public string Level { get; set; }

        public int? DepartmentManagerHrCode { get; set; }
        public int? UnitManagerHrCode { get; set; }
        public int? SubUnitManagerHrCode { get; set; }
        public int? TopLevelManagerHrCode { get; set; }

        public int? AdjustmentPromotionManagerHrCode { get; set; }



        [ForeignKey("DepartmentManagerHrCode")]
        public virtual Employee? DepartmentManager { get; set; }

        [ForeignKey("UnitManagerHrCode")]
        public virtual Employee? UnitManager { get; set; }

        [ForeignKey("SubUnitManagerHrCode")]
        public virtual Employee? SubUnitManager { get; set; }

        [ForeignKey("TopLevelManagerHrCode")]
        public virtual Employee? TopLevelManager { get; set; }

        [ForeignKey("AdjustmentPromotionManagerHrCode")]
        public virtual Employee? AdjustmentPromotionManager { get; set; }


        public int? SecondTopLevelManagerHrCode { get; set; }
        [ForeignKey("SecondTopLevelManagerHrCode")]
        public virtual Employee? SecondTopLevelManager { get; set; }

        public int? SecondAdjustmentPromotionManagerHrCode { get; set; }
        [ForeignKey("SecondAdjustmentPromotionManagerHrCode")]
        public virtual Employee? SecondAdjustmentPromotionManager { get; set; }
    }
}