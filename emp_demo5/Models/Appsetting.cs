// Models/AppSetting.cs
using System.ComponentModel.DataAnnotations;

namespace emp_demo5.Models
{
    public class AppSetting
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Key { get; set; }

        public string Value { get; set; }
    }
}