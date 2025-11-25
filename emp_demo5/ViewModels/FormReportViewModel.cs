using emp_demo5.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace emp_demo5.ViewModels
{
    public class FormReportViewModel
    {
        public int? SelectedManagerId { get; set; }
        public IList<SelectListItem> Managers { get; set; }

        public int? SelectedEmployeeId { get; set; }
        public IList<SelectListItem> Employees { get; set; }

        public string? SelectedDepartment { get; set; }
        public IList<SelectListItem> Departments { get; set; }

        public string? SelectedUnit { get; set; }
        public IList<SelectListItem> Units { get; set; }

        public EmployeeInfo? EmployeeDetails { get; set; }
        // ------------ adding the data for البايو داتا -------------
        public BioData? BioData { get; set; }

        // الابريزالس السابقة 
        public PiriorAppresial? PriorAppraisal { get; set; }
        public List<EvaluationItemViewModel> EvaluationItems { get; set; }

        public Guid? SubmissionIdentifier { get; set; }

        public bool IsSubmitted { get; set; }
        public bool IsConfirmed { get; set; }

        public bool IsUserAdmin { get; set; }

        // --- NEW PROPERTIES ---
        // These will control the enabled/disabled state of the dropdowns on the view.
        public bool ShouldDisableDepartmentDropdown { get; set; }
        public bool ShouldDisableUnitDropdown { get; set; }

        public bool IsDepartmentManager { get; set; }
        public bool ShowOnlyUnitManagers { get; set; }

        public bool ShowOnlyDepartmentManagers { get; set; }


        public int CanShowUnitManagerButton { get; set; } // Changed from bool to int

        public int CanShowDeptManagerButton { get; set; } // <-- ADD THIS NEW PROPERTY

        public int CanShowDeptMgr { get; set; }



        // --- END NEW PROPERTIES ---

        // -------------- المتغيرات الجدييدة انا زهقت --------------
        [Display(Name = "Recommand for Promotion")]
        public int RecommendToPromote { get; set; } // 1 for Yes, 0 for No


        [Display(Name = "Promotion Justification")]
        [StringLength(4000)]
        public string? PromotionJustification { get; set; }
        [Display(Name = "What plans have you and the employee developed to build on present strengths?")]
        [StringLength(4000)]
        public string? PlansAchieved { get; set; }

        [Display(Name = "What plans have you and the employee established to work on areas requiring improvement?")]
        [StringLength(4000)]
        public string? PlansImprovement { get; set; }


        [Display(Name = "Recommondations Needed !?")]
        public string? Recommomendations { get; set; }

        //برشلونة خسر 4 من اشبيليه هههههههه
        //[Display(Name = "Other Recommendations")]
        //[StringLength(4000)]


        public SalaryAdjustmentOption SalaryAdjustment { get; set; }

        public string? OtherRecommendations { get; set; }


        public int CurrentApproverHrCode { get; set; }

        /// <summary>
        /// The full name of the manager currently assigned to this evaluation.
        /// </summary>
        public string? CurrentApproverName { get; set; }

        /// <summary>
        /// The current status of the workflow (e.g., 1 for InProgress, 2 for Completed).
        /// </summary>
        public int WorkflowStatus { get; set; }

        /// <summary>
        /// A flag to indicate if the current approver is the first person in the chain.
        /// This is used to hide the "Rollback" button.
        /// </summary>
        public bool IsFirstApprover { get; set; }

        /// <summary>
        /// Controls whether the "Adherence to Company Rules" section is displayed.
        /// 1 = true (show), 0 = false (hide).
        /// This will be set to 0 if the employee.Level is "Managerial".
        /// </summary>
        public int ShowAdherenceSection { get; set; } = 1; // Default to 1 (true)

        // --- ADD THIS NEW PROPERTY ---
        /// <summary>
        /// Controls whether the "KPIs Score" row is displayed in the summary.
        /// 1 = true (show), 0 = false (hide).
        /// This will be set to 0 if the employee.Level is "Managerial".
        /// </summary>
        public int ShowKpiScoreSection { get; set; } = 1; // Default to 1 (true)
        // --- END NEW PROPERTY ---



        public FormReportViewModel()
        {
            Managers = new List<SelectListItem>();
            Employees = new List<SelectListItem>();
            EvaluationItems = new List<EvaluationItemViewModel>();
            Departments = new List<SelectListItem>();
            Units = new List<SelectListItem>();
        }


        public bool HasPriorAppraisal => PriorAppraisal != null;
        public float? PriorAppraisalFifthYear => PriorAppraisal?.FifthYear;

        // Helper method for server-side promotion validation
        public bool CanRecommendPromotion(string currentGrade)
        {
            if (currentGrade == "Outstanding")
                return true;

            if (currentGrade == "V. Good" && HasPriorAppraisal && PriorAppraisalFifthYear >= 80)
                return true;

            return false;
        }
    }

    public class EmployeeInfo
    {
        public int EmployeeCode { get; set; }
        public string Name { get; set; }
        public DateTime? StartingDate { get; set; }
        public string Sector { get; set; }
        public string Department { get; set; }
        public string Unit { get; set; }
        public string Title { get; set; }
        public string Level { get; set; }
        public string DirectManager { get; set; }
        public string DepartmentManager { get; set; }
    }


    public class EvaluationItemViewModel
    {
        public int Id { get; set; }
        public int RecordId { get; set; } // Can be Form.Id or KpiForm.Id
        public virtual string ItemType { get; set; } // "Competency" or "KPI"
    }

    public class CompetencyItemViewModel : EvaluationItemViewModel
    {
        public string Competency { get; set; }
        public string QuestionText { get; set; }
        public int MaxScore { get; set; }
        public string? Comment { get; set; }
        public int? Rating { get; set; }
        public override string ItemType { get; set; } = "Competency";
    }

    public class KpiItemViewModel : EvaluationItemViewModel
    {
        public string KpiText { get; set; }
        public int? ActualScore { get; set; }
        public string? Comment { get; set; }
        public int? MinUnAcceptable { get; set; }
        public int? MaxUnAcceptable { get; set; }
        public int? MinAcceptable { get; set; }
        public int? MaxAcceptable { get; set; }
        public int? MinGood { get; set; }
        public int? MaxGood { get; set; }
        public int? MinVGood { get; set; }
        public int? MaxVGood { get; set; }
        public int? MinOutStanding { get; set; }
        public int? MaxOutStanding { get; set; }
        public override string ItemType { get; set; } = "KPI";
    }
}
