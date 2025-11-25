// Models/SettingsViewModel.cs
using System;
using System.ComponentModel.DataAnnotations;

namespace emp_demo5.Models
{
    public class SettingsViewModel
    {
        [Display(Name = "Appraisal Process Deadline")]
        [DataType(DataType.DateTime)]
        public DateTime AppraisalDeadline { get; set; } = DateTime.Now.AddMonths(1);
    }
}